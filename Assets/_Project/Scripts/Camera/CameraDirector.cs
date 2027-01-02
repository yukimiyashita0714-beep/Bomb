using Bomb.Core;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

public class CameraDirector : MonoBehaviour
{
    private enum Stage
    {
        MainScene,
        ShipScene,
        TutorialScene,
        HangarScene,
    }

    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private Animator _animator;

    [SerializeField] private CameraData _data;

    [SerializeField, Tooltip("ボムの処理に追加するためのボムイベント")] 
    private BombEvent _bombEvent;

    [SerializeField, Tooltip("ダメージを受け取るプレイヤー。爆風の自傷ダメージもここから届く")]
    private PlayerDamageReceiver _damageReceiver;

    [Header("MainCamera")]
    [SerializeField, Tooltip("カメラの演出のステージ種類")]
    private Stage _stage;

    [SerializeField] private CinemachinePanTilt _mainPanTilt;
    [SerializeField] private CinemachinePositionComposer _mainComposer;
    [SerializeField] private CinemachineInputAxisController _mainInputAxisController;
    [SerializeField] private CinemachineImpulseSource _mainImpulseSource;
    [SerializeField] private Transform _cameraTarget;

    [SerializeField, Tooltip("被弾したときの画面の揺れ幅 (m)。ダメージ量に関係なく、いつも同じ強さで揺らす")]
    [Range(0f, 1f)]
    private float _damageShakeAmplitude = 0.15f;

    [SerializeField, Tooltip("被弾したときに揺れている時間 (秒)")]
    [Range(0.05f, 1f)]
    private float _damageShakeSeconds = 0.2f;

    [SerializeField, Tooltip("グレネードが爆発したときの画面の揺れ幅 (m)。爆発の範囲内にいるときがこの強さで、離れるほど弱くなる")]
    [Range(0f, 1f)]
    private float _explosionShakeAmplitude = 0.1f;

    [SerializeField, Tooltip("グレネードの爆発の揺れが届く距離 (m)。プレイヤーが爆心からこれより遠いと揺れない")]
    [Range(0f, 100f)]
    private float _explosionShakeRange = 25f;

    [SerializeField, Tooltip("グレネードが爆発したときに揺れている時間 (秒)")]
    [Range(0.05f, 1f)]
    private float _explosionShakeSeconds = 0.25f;

    [Header("Plant")]
    [SerializeField, Tooltip("爆弾を設置したときのカメラの演出を流すか。オフにすると、設置してもカメラはそのままで、すぐに脱出に移る")]
    private bool _isPlantAnimationEnabled = true;

    [SerializeField, Tooltip("爆弾設置後に向かせる出口。空ならシーンの ExplosionArea を探す")]
    private Transform _exitTarget;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary> メインカメラが映らなくなるのを待つ最大秒数 (実時間)。過ぎたらそのまま出口に向ける </summary>
    private const float EXIT_FACE_TIMEOUT = 3f;

    /// <summary> フェードアウト中か確認する </summary>
    private FadeOutUI _fadeOutUI;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnEnable()
    {
        if (_bombEvent == null)
        {
            Debug.LogWarning("BombEventをアタッチして～");
            return;
        }

        _bombEvent.OnPlant += Plant;
        _bombEvent.OnExplosion += Explosion;
        Grenade.OnAnyExploded += OnGrenadeExploded;

        if (_damageReceiver == null)
        {
            return;
        }

        _damageReceiver.OnDamaged += OnDamaged;
    }

    private void Start()
    {
        StartCoroutine(LookMainTarget());
    }

    private void Update()
    {
        CameraDataUpdate();
    }

    private void OnDisable()
    {
        if (_bombEvent == null)
        {
            Debug.LogWarning("BombEventをアタッチして～");
            return;
        }

        _bombEvent.OnPlant -= Plant;
        _bombEvent.OnExplosion -= Explosion;
        Grenade.OnAnyExploded -= OnGrenadeExploded;

        if (_damageReceiver == null)
        {
            return;
        }

        _damageReceiver.OnDamaged -= OnDamaged;
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private IEnumerator LookMainTarget()
    {
        if (_fadeOutUI == null)
        {
            _fadeOutUI = FindFirstObjectByType<FadeOutUI>();
        }

        // フェードが明けた瞬間に普段の画面が見えないよう、最初のフレームからノイズで隠しておく
        Canvas fadeCanvas = _fadeOutUI != null ? _fadeOutUI.GetComponentInChildren<Canvas>() : null;
        SurveillanceIntro intro = SurveillanceIntro.TryCreate(_data.Surveillance, fadeCanvas);

        // 最初のステージに初めて入ったときだけ、監視カメラの映像の前に導入を流す
        OpeningIntro opening = OpeningIntro.TryCreate(_data.Opening, intro);

        // タイトルを通らずに直接再生したときはフェードが無いので、待たずに始める
        if (_fadeOutUI != null)
        {
            yield return new WaitUntil(() => _fadeOutUI == null || !_fadeOutUI.Fade);
        }

        _animator.SetInteger("Stage", (int)_stage);

        if (opening != null)
        {
            opening.Play();
            yield break;
        }

        if (intro != null)
        {
            intro.Play();
            yield break;
        }

        _animator.SetTrigger("MainTarget");
    }

    private void Plant()
    {
        if (!_isPlantAnimationEnabled)
        {
            return;
        }

        // メインカメラが映らなくなってから出口に向けると、演出明けにプレイヤーも出口を向き、回る様子は見えない
        StartCoroutine(FaceMainCameraToExitWhenHidden());
        _animator.SetTrigger("Plant");
    }

    /// <summary> メインカメラが演出カメラへのブレンドから外れるのを待ってから、出口に向ける </summary>
    private IEnumerator FaceMainCameraToExitWhenHidden()
    {
        // 演出中は Time.timeScale が 0 になることがあるので、実時間で待つ
        float startTime = Time.realtimeSinceStartup;
        CinemachineCamera mainCamera = _mainPanTilt != null ? _mainPanTilt.GetComponent<CinemachineCamera>() : null;

        // トリガーを引いた次のフレーム以降に演出カメラへ切り替わる
        yield return null;

        while (mainCamera != null
            && CinemachineCore.IsLive(mainCamera)
            && Time.realtimeSinceStartup - startTime < EXIT_FACE_TIMEOUT)
        {
            yield return null;
        }

        FaceMainCameraToExit();
    }

    /// <summary> メインカメラの向き (Pan) をプレイヤーから出口の方向にする。プレイヤーはカメラの向きを向くので一緒に出口を向く </summary>
    private void FaceMainCameraToExit()
    {
        Transform player = _damageReceiver != null ? _damageReceiver.transform : _cameraTarget;
        if (_mainPanTilt == null || player == null)
        {
            return;
        }

        Transform exitTarget = _exitTarget;
        if (exitTarget == null)
        {
            var explosionArea = FindAnyObjectByType<Bomb.Battle.ExplosionArea>();
            if (explosionArea == null)
            {
                return;
            }

            exitTarget = explosionArea.transform;
        }

        Vector3 direction = exitTarget.position - player.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.000001f)
        {
            return;
        }

        Transform parent = _mainPanTilt.transform.parent;
        if (parent != null)
        {
            direction = Quaternion.Inverse(parent.rotation) * direction;
        }

        _mainPanTilt.PanAxis.Value = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    }

    private void Explosion()
    {
        _animator.SetTrigger("Explosion");
    }

    /// <summary>
    /// 被弾したら画面を少し揺らす。ダメージ量に合わせると弱い攻撃ではほとんど揺れず気づけないので、いつも同じ強さにしている。
    /// ポーズメニューの OPTIONS で揺れをオフにしていたら揺らさない。
    /// </summary>
    private void OnDamaged(float damageValue)
    {
        Shake(_damageShakeAmplitude, _damageShakeSeconds);
    }

    /// <summary>
    /// グレネードが爆発したら、当たっていなくても画面を揺らす。
    /// 爆発の範囲内なら最大の強さで、そこから揺れが届く距離に向かって弱くしていく。
    /// 当たったときは被弾の揺れも足されるので、当たっていないときより大きく揺れる。
    /// </summary>
    private void OnGrenadeExploded(Vector3 center, float radius)
    {
        Transform player = _damageReceiver != null ? _damageReceiver.transform : _cameraTarget;
        if (player == null)
        {
            return;
        }

        float distance = Vector3.Distance(player.position, center);
        float falloffRange = Mathf.Max(_explosionShakeRange - radius, 0.01f);
        float strength = 1f - Mathf.Clamp01((distance - radius) / falloffRange);

        if (strength <= 0f)
        {
            return;
        }

        Shake(_explosionShakeAmplitude * strength, _explosionShakeSeconds);
    }

    /// <summary> 画面を揺らす。ポーズメニューの OPTIONS で揺れをオフにしていたら揺らさない </summary>
    private void Shake(float amplitude, float seconds)
    {
        if (!GameSettings.IsCameraShakeEnabled || _mainImpulseSource == null || amplitude <= 0f)
        {
            return;
        }

        // 画面の上下左右のどこかへ揺らす (奥行き方向は揺れが見えにくいので使わない)
        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);

        _mainImpulseSource.ImpulseDefinition.ImpulseDuration = seconds;
        _mainImpulseSource.GenerateImpulseWithVelocity(direction * amplitude);
    }

    private void CameraDataUpdate()
    {
        _cameraTarget.localPosition = _data.CameraPos;
        _mainComposer.CameraDistance = _data.CameraRadius;

        _cameraTarget.localPosition = _data.TargetPos;

        _mainInputAxisController.Controllers[0].Input.Gain = _data.CameraGainX;
        _mainInputAxisController.Controllers[1].Input.Gain = _data.CameraGainY;
    }

    // ==========================================
    // Public Methods
    // ==========================================

    public void OnMainCamera()
    {
        _animator.SetTrigger("Main");
    }

    public void OnExitCamera()
    {
        _animator.SetTrigger("Exit");
    }

    // ==========================================
    // Animator
    // ==========================================

    public void ChangeTimeScale(int timeScale)
    {
        Time.timeScale = timeScale;
    }

    // ==========================================
    // Debug
    // ==========================================

    /// <summary>
    /// Explosion
    /// </summary>
    [ContextMenu("Explosion")]
    public void ExplosionDebug()
    {
        _animator.SetTrigger("Explosion");
    }
}
