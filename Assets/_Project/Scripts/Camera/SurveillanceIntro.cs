using System.Collections;
using System.Collections.Generic;
using Bomb.Battle;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// ステージの始まりに、監視カメラをのぞき見しているように、メインターゲットの部屋だけを映す演出。
/// ノイズの中から部屋が現れ、首を振って映し、ノイズで埋まった裏でいつものカメラに切り替える。
/// シーンには置かず、<see cref="CameraDirector"/> が始まりに <see cref="TryCreate"/> で作る。
/// </summary>
[DisallowMultipleComponent]
public class SurveillanceIntro : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const int LIVE_CAMERA_PRIORITY = 3000;

    /// <summary>1 フレームで進める時間の上限 (秒)。読み込み直後の重いフレームで、演出が飛ばないようにする。</summary>
    private const float MAX_STEP_SECONDS = 0.05f;

    /// <summary>タイトルのフェードより奥に置くときの重なり順。フェードの幕は 0 にある。</summary>
    private const int BEHIND_FADE_SORTING_ORDER = -1;

    private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();

    /// <summary>画面全体を映しているカメラ。小窓用のカメラも全画面に描かれることがあるので、1 台とは限らない。</summary>
    private readonly List<CinemachineBrain> _brains = new List<CinemachineBrain>();

    /// <summary>_brains の同じ番号の、もともとの切り替わり方。</summary>
    private readonly List<CinemachineBlendDefinition> _previousBlends = new List<CinemachineBlendDefinition>();

    private SurveillanceCameraData _data;
    private SurveillanceStageView _stageView;
    private SurveillanceNoiseView _noiseView;
    private CinemachineCamera _camera;
    private Quaternion _centerRotation;
    private bool _isTimeStopped;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>画面を隠しているノイズ。この映像の前に流す導入が、切り替わりに使う。</summary>
    public SurveillanceNoiseView NoiseView => _noiseView;

    /// <summary>画面全体を映しているカメラの、Cinemachine のチャンネル。</summary>
    public OutputChannels ScreenChannels => _camera.OutputChannel;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnDisable()
    {
        // 途中で Retry やタイトルへ移っても、止めた時間や隠した画面を次に持ち越さない
        SetTimeStopped(false);
        RestoreView();

        if (_noiseView != null)
        {
            Destroy(_noiseView.gameObject);
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// 演出の準備をして、画面をノイズで埋める。最初のフレームが描かれる前 (Start) に呼ぶ。
    /// このシーンのカメラの位置が登録されていないときは、何もせず null を返す。
    /// </summary>
    /// <param name="fadeCanvas">タイトルから続くフェードの幕。無ければ null。</param>
    public static SurveillanceIntro TryCreate(SurveillanceCameraData data, Canvas fadeCanvas)
    {
        if (data == null || !data.TryGetStageView(SceneManager.GetActiveScene().name, out SurveillanceStageView stageView))
        {
            return null;
        }

        MainTarget mainTarget = FindMainTarget();
        List<CinemachineBrain> brains = FindScreenBrains();

        if (mainTarget == null || brains.Count == 0)
        {
            Debug.LogWarning($"[{nameof(SurveillanceIntro)}] メインターゲットか画面のカメラが無いので、最初の映像を今まで通りにする。");
            return null;
        }

        SurveillanceNoiseView noiseView = SurveillanceNoiseView.Create(data, brains.ConvertAll(brain => brain.GetComponent<Camera>()).ToArray());

        if (noiseView == null)
        {
            return null;
        }

        SurveillanceIntro intro = new GameObject(nameof(SurveillanceIntro)).AddComponent<SurveillanceIntro>();
        intro._data = data;
        intro._stageView = stageView;
        intro._noiseView = noiseView;
        intro._brains.AddRange(brains);
        intro.PlaceCamera(mainTarget.transform.position);
        intro.HideHud(fadeCanvas);

        if (fadeCanvas != null)
        {
            noiseView.SetSortingOrder(BEHIND_FADE_SORTING_ORDER);
        }

        return intro;
    }

    /// <summary>演出を始める。タイトルのフェードが明けてから呼ぶ。</summary>
    public void Play()
    {
        StartCoroutine(PlayRoutine());
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private IEnumerator PlayRoutine()
    {
        // ポーズ中なら、閉じて時間が動き出すのを待つ
        while (Time.timeScale <= 0f)
        {
            yield return null;
        }

        SetTimeStopped(true);
        _noiseView.SetSortingOrder(SurveillanceNoiseView.SORTING_ORDER);
        _noiseView.AddLabels(_stageView.CameraLabel);
        _noiseView.ViewStrength = 1f;
        SEEvents.PlayOneShot(SEType.NoiseIn);

        float appearEnd = _data.IntroHoldSeconds + _data.IntroAppearSeconds;
        float viewEnd = appearEnd + _data.IntroViewSeconds;
        float coverEnd = viewEnd + _data.IntroCoverSeconds;

        for (float elapsed = 0f; elapsed < coverEnd; elapsed += GetStep())
        {
            float appear = Mathf.SmoothStep(0f, 1f, (elapsed - _data.IntroHoldSeconds) / _data.IntroAppearSeconds);
            float cover = Mathf.SmoothStep(0f, 1f, (elapsed - viewEnd) / _data.IntroCoverSeconds);
            _noiseView.Amount = Mathf.Max(1f - appear, cover);
            Pan(elapsed / coverEnd);
            yield return null;
        }

        // ノイズで完全に隠れたフレームを描いてから、裏でいつものカメラに戻す
        _noiseView.Amount = 1f;
        yield return null;

        _noiseView.ViewStrength = 0f;
        SEEvents.PlayOneShot(SEType.NoiseOut);
        ShowNormalCamera();

        for (float elapsed = 0f; elapsed < _data.IntroSwitchSeconds; elapsed += GetStep())
        {
            yield return null;
        }

        RestoreView();

        for (float elapsed = 0f; elapsed < _data.IntroClearSeconds; elapsed += GetStep())
        {
            _noiseView.Amount = 1f - Mathf.SmoothStep(0f, 1f, elapsed / _data.IntroClearSeconds);
            yield return null;
        }

        SetTimeStopped(false);
        Destroy(gameObject);
    }

    private static float GetStep()
    {
        return Mathf.Min(Time.unscaledDeltaTime, MAX_STEP_SECONDS);
    }

    /// <summary>メインターゲットの部屋に監視カメラを置いて、最初のフレームからそこを映す。</summary>
    private void PlaceCamera(Vector3 targetPosition)
    {
        Vector3 position = targetPosition + _stageView.CameraOffset;
        _centerRotation = Quaternion.LookRotation(targetPosition + _stageView.LookOffset - position, Vector3.up);

        _camera = new GameObject("SurveillanceCinemachineCamera").AddComponent<CinemachineCamera>();
        _camera.transform.SetParent(transform, false);
        _camera.transform.position = position;
        _camera.Lens.FieldOfView = _stageView.FieldOfView;
        _camera.Priority.Value = LIVE_CAMERA_PRIORITY;

        // どのカメラが一番手前に描かれても部屋が映るように、全画面のカメラすべてに映す
        OutputChannels channels = 0;

        foreach (CinemachineBrain brain in _brains)
        {
            channels |= brain.ChannelMask;
            _previousBlends.Add(brain.DefaultBlend);
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        }

        _camera.OutputChannel = channels;
        Pan(0f);
    }

    /// <summary>首を振る。真ん中 (0.5) でメインターゲットを向く。</summary>
    private void Pan(float ratio)
    {
        float angle = Mathf.SmoothStep(-0.5f, 0.5f, ratio) * _stageView.PanDegrees;
        _camera.transform.rotation = Quaternion.AngleAxis(angle, Vector3.up) * _centerRotation;
    }

    private void ShowNormalCamera()
    {
        if (_camera != null)
        {
            _camera.gameObject.SetActive(false);
        }
    }

    /// <summary>ノイズより奥にある画面を隠す。表示だけを切るので、スクリプトは動いたままになる。</summary>
    private void HideHud(Canvas fadeCanvas)
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (canvas.isRootCanvas
                && canvas.enabled
                && canvas != fadeCanvas
                && canvas.sortingOrder < SurveillanceNoiseView.SORTING_ORDER)
            {
                canvas.enabled = false;
                _hiddenCanvases.Add(canvas);
            }
        }
    }

    /// <summary>隠した画面と、カメラの切り替わり方を元に戻す。</summary>
    private void RestoreView()
    {
        foreach (Canvas canvas in _hiddenCanvases)
        {
            if (canvas != null)
            {
                canvas.enabled = true;
            }
        }

        _hiddenCanvases.Clear();

        for (int i = 0; i < _previousBlends.Count; i++)
        {
            if (_brains[i] != null)
            {
                _brains[i].DefaultBlend = _previousBlends[i];
            }
        }

        _previousBlends.Clear();
    }

    private void SetTimeStopped(bool isStopped)
    {
        if (_isTimeStopped == isStopped)
        {
            return;
        }

        _isTimeStopped = isStopped;
        Time.timeScale = isStopped ? 0f : 1f;
    }

    /// <summary>画面全体を映しているカメラを探す。小窓用のカメラ (Render Texture に映すもの) は使わない。</summary>
    private static List<CinemachineBrain> FindScreenBrains()
    {
        var brains = new List<CinemachineBrain>();

        foreach (CinemachineBrain brain in FindObjectsByType<CinemachineBrain>(FindObjectsSortMode.None))
        {
            Camera output = brain.GetComponent<Camera>();

            if (output != null && output.targetTexture == null)
            {
                brains.Add(brain);
            }
        }

        return brains;
    }

    private static MainTarget FindMainTarget()
    {
        foreach (MainTarget target in FindObjectsByType<MainTarget>(FindObjectsSortMode.None))
        {
            if (target.MainBomb)
            {
                return target;
            }
        }

        return null;
    }
}
