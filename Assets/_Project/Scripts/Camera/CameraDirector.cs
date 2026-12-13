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

    [SerializeField] private float _impulseMagnification;

    [Header("Plant")]
    [SerializeField, Tooltip("爆弾を設置したときのカメラの演出を流すか。オフにすると、設置してもカメラはそのままで、すぐに脱出に移る (Sc_Ship ではオフ)")]
    private bool _isPlantAnimationEnabled = true;

    // ==========================================
    // Private Fields
    // ==========================================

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

        // タイトルを通らずに直接再生したときはフェードが無いので、待たずに始める
        if (_fadeOutUI != null)
        {
            yield return new WaitUntil(() => _fadeOutUI == null || !_fadeOutUI.Fade);
        }

        _animator.SetInteger("Stage", (int)_stage);
        _animator.SetTrigger("MainTarget");
    }

    private void Plant()
    {
        if (!_isPlantAnimationEnabled)
        {
            return;
        }

        _animator.SetTrigger("Plant");
    }

    private void Explosion()
    {
        _animator.SetTrigger("Explosion");
    }

    private void OnDamaged(float damageValue)
    {
        var vel = damageValue * _impulseMagnification;

        _mainImpulseSource.GenerateImpulse(vel);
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
