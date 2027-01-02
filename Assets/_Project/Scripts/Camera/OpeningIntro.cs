using System;
using System.Collections;
using Bomb.Player;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// 最初のステージに入ったときに流す導入。スーツが起動し、任務が短く出てから、監視カメラの映像 (<see cref="SurveillanceIntro"/>) につながる。
/// シーンには置かず、<see cref="CameraDirector"/> が始まりに <see cref="TryCreate"/> で作る。
/// 同じステージをやり直したときは流さない。ボタンでいつでも飛ばせる。
/// </summary>
[DisallowMultipleComponent]
public class OpeningIntro : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>監視カメラの映像 (3000) より優先する。</summary>
    private const int LIVE_CAMERA_PRIORITY = 3100;

    /// <summary>1 フレームで進める時間の上限 (秒)。読み込み直後の重いフレームで、演出が飛ばないようにする。</summary>
    private const float MAX_STEP_SECONDS = 0.05f;

    /// <summary>始まってすぐは飛ばせない時間 (秒)。ステージを選んだときのボタンで飛ばないようにする。</summary>
    private const float SKIP_LOCK_SECONDS = 0.3f;

    private const float BOOT_LINE_VOLUME = 0.5f;
    private const float EXPLOSION_VOLUME = 0.6f;

    /// <summary>1 つ前に開いていたシーン。やり直しかどうかを見分けるのに使う。</summary>
    private static string _previousSceneName;

    private OpeningIntroData _data;
    private SurveillanceIntro _nextIntro;
    private OpeningIntroView _view;
    private OpeningSuitView _suitView;
    private OpeningWallBurst _wallBurst;
    private CinemachineCamera _camera;
    private PlayerInputReceiver _inputReceiver;
    private bool _isTimeStopped;
    private bool _isPlaying;
    private bool _isSkipped;
    private float _playingSeconds;

    // ==========================================
    // Unity Messages
    // ==========================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _previousSceneName = null;
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    private void Update()
    {
        if (!_isPlaying)
        {
            return;
        }

        _playingSeconds += GetStep();

        if (_playingSeconds > SKIP_LOCK_SECONDS && WasSkipPressed())
        {
            _isSkipped = true;
        }
    }

    private void OnDisable()
    {
        // 途中でタイトルなどへ移っても、止めた時間や操作を次に持ち越さない
        RestoreGame();
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// 導入の準備をして、画面を黒で隠す。最初のフレームが描かれる前 (Start) に呼ぶ。
    /// 流すステージではないとき、やり直したときは、何もせず null を返す。
    /// </summary>
    /// <param name="data">調整値。</param>
    /// <param name="nextIntro">導入のあとに流す、監視カメラの映像。</param>
    public static OpeningIntro TryCreate(OpeningIntroData data, SurveillanceIntro nextIntro)
    {
        string sceneName = SceneManager.GetActiveScene().name;

        if (data == null || nextIntro == null || !data.IsEnabled
            || data.SceneName != sceneName || _previousSceneName == sceneName)
        {
            return null;
        }

        OpeningIntro opening = new GameObject(nameof(OpeningIntro)).AddComponent<OpeningIntro>();
        opening._data = data;
        opening._nextIntro = nextIntro;
        opening._view = OpeningIntroView.Create(data, opening.transform);
        opening._suitView = OpeningSuitView.Create(data.SuitMaterial, opening.transform);
        opening._view.SetSuitTexture(opening._suitView != null ? opening._suitView.Texture : null);
        return opening;
    }

    /// <summary>導入を始める。終わると監視カメラの映像を始めて、自分は消える。</summary>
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

        StopGame();
        _nextIntro.NoiseView.SetSortingOrder(SurveillanceNoiseView.SORTING_ORDER);
        _nextIntro.NoiseView.Amount = 0f;
        _isPlaying = true;
        _view.ShowSkipGuide();

        yield return BootRoutine();

        foreach (OpeningShot shot in _data.Shots)
        {
            if (_isSkipped)
            {
                break;
            }

            yield return ShotRoutine(shot);
        }

        // ノイズで完全に隠れたフレームを描いてから、裏で監視カメラの映像に渡す
        _nextIntro.NoiseView.Amount = 1f;
        yield return null;

        _isPlaying = false;
        RestoreGame();
        _nextIntro.Play();
        Destroy(gameObject);
    }

    /// <summary>スーツの線が光り、電池が 100% になるまで。</summary>
    private IEnumerator BootRoutine()
    {
        int shownLineCount = 0;
        int lineCount = _data.BootLines.Count;
        float chargeStart = lineCount * _data.BootLineInterval;
        float chargeEnd = chargeStart + _data.ChargeSeconds;
        float bootEnd = Mathf.Max(chargeEnd, _data.SuitRevealSeconds);

        yield return Run(bootEnd, elapsed =>
        {
            int visibleLineCount = Mathf.Min(lineCount, Mathf.FloorToInt(elapsed / _data.BootLineInterval) + 1);

            if (visibleLineCount != shownLineCount)
            {
                shownLineCount = visibleLineCount;
                _view.ShowBootLines(shownLineCount);
                SEEvents.PlayOneShot(SEType.UISelect, BOOT_LINE_VOLUME);
            }

            if (_suitView != null)
            {
                _suitView.Reveal = elapsed / _data.SuitRevealSeconds;
            }

            if (elapsed >= chargeStart)
            {
                _view.SetCharge(Mathf.SmoothStep(0f, 1f, (elapsed - chargeStart) / _data.ChargeSeconds));
            }
        });

        if (_isSkipped)
        {
            yield break;
        }

        _view.ShowBootLines(lineCount);
        _view.SetCharge(1f);
        SEEvents.PlayOneShot(SEType.UIConfirm);

        yield return Run(_data.BatteryMessageSeconds, elapsed =>
            _view.SetBatteryMessage(Mathf.FloorToInt(elapsed / _data.CharacterInterval), elapsed));
    }

    /// <summary>ノイズで切り替えて 1 つの場所を映し、文字を出す。</summary>
    private IEnumerator ShotRoutine(OpeningShot shot)
    {
        SEEvents.PlayOneShot(SEType.NoiseIn);
        yield return Run(_data.CutSeconds * 0.5f, elapsed => _nextIntro.NoiseView.Amount = elapsed / (_data.CutSeconds * 0.5f));

        if (_isSkipped)
        {
            yield break;
        }

        // 画面が隠れている間に、次の場所へ切り替える
        _nextIntro.NoiseView.Amount = 1f;
        ClearWallBurst();
        ReleaseSuitView();
        PlaceCamera(shot);
        _view.ShowMission(shot.Label, shot.Message);
        yield return null;

        bool isBurst = false;
        Vector3 cameraPosition = shot.StartPosition;

        yield return Run(shot.Seconds, elapsed =>
        {
            _nextIntro.NoiseView.Amount = 1f - Mathf.Clamp01(elapsed / (_data.CutSeconds * 0.5f));
            _view.SetMissionProgress(elapsed, _data.CharacterInterval);

            if (shot.HasWallBurst && !isBurst && elapsed >= shot.BurstDelay)
            {
                isBurst = true;
                _wallBurst = OpeningWallBurst.Create(shot, cameraPosition, _data.ExplosionPrefab, transform);
                SEEvents.PlayOneShot(SEType.Explosion, EXPLOSION_VOLUME);
            }

            cameraPosition = Vector3.Lerp(shot.StartPosition, shot.EndPosition, Mathf.SmoothStep(0f, 1f, elapsed / shot.Seconds));
            Vector3 shake = _wallBurst != null ? _wallBurst.CameraShake : Vector3.zero;
            _camera.transform.SetPositionAndRotation(cameraPosition + shake, Quaternion.LookRotation(shot.LookPosition - cameraPosition));
        });
    }

    /// <summary>決めた秒数だけ、毎フレーム onStep に経過時間を渡す。飛ばされたらすぐ終わる。</summary>
    private IEnumerator Run(float seconds, Action<float> onStep)
    {
        for (float elapsed = 0f; elapsed < seconds && !_isSkipped; elapsed += GetStep())
        {
            onStep(elapsed);
            yield return null;
        }
    }

    private void PlaceCamera(OpeningShot shot)
    {
        if (_camera == null)
        {
            _camera = new GameObject("OpeningCinemachineCamera").AddComponent<CinemachineCamera>();
            _camera.transform.SetParent(transform, false);
            _camera.Priority.Value = LIVE_CAMERA_PRIORITY;
            _camera.OutputChannel = _nextIntro.ScreenChannels;
        }

        _camera.Lens.FieldOfView = shot.FieldOfView;
        _camera.transform.SetPositionAndRotation(shot.StartPosition, Quaternion.LookRotation(shot.LookPosition - shot.StartPosition));
    }

    private void StopGame()
    {
        _isTimeStopped = true;
        Time.timeScale = 0f;
        _inputReceiver = FindAnyObjectByType<PlayerInputReceiver>();

        // 飛ばすボタンはジャンプと同じなので、始まった瞬間に跳ばないよう、操作を受け取らせない
        if (_inputReceiver != null)
        {
            _inputReceiver.enabled = false;
        }
    }

    private void RestoreGame()
    {
        ClearWallBurst();

        if (!_isTimeStopped)
        {
            return;
        }

        _isTimeStopped = false;
        Time.timeScale = 1f;

        if (_inputReceiver != null)
        {
            _inputReceiver.enabled = true;
        }
    }

    private void ClearWallBurst()
    {
        if (_wallBurst == null)
        {
            return;
        }

        _wallBurst.Clear();
        _wallBurst = null;
    }

    private void ReleaseSuitView()
    {
        if (_suitView == null)
        {
            return;
        }

        _view.SetSuitTexture(null);
        Destroy(_suitView.gameObject);
        _suitView = null;
    }

    private static bool WasSkipPressed()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;

        return (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
            || (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame));
    }

    private static float GetStep()
    {
        return Mathf.Min(Time.unscaledDeltaTime, MAX_STEP_SECONDS);
    }

    private static void HandleSceneUnloaded(Scene scene)
    {
        _previousSceneName = scene.name;
    }
}
