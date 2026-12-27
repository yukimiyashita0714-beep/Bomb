using UnityEngine;

/// <summary>
/// 敵の状態を Animator に伝える。待機・歩き・攻撃・倒れるの4つを切り替える。
/// 歩きは EnemyChaser に頼らず、実際に動いた距離から決める。
/// </summary>
public class EnemyAnimation : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private EnemyData _data;

    [SerializeField] private Animator _animator;

    [SerializeField] private EnemyHealth _health;

    [SerializeField, Tooltip("撃つ直前を知らせる砲台。空なら攻撃の動きは再生しない")]
    private EnemyTurret _turret;

    [SerializeField, Min(0f), Tooltip("この速さ (m/秒) より速く動いていれば歩きの動きにする")]
    private float _walkSpeedThreshold = 0.5f;

    // ==========================================
    // Private Fields
    // ==========================================

    private static readonly int MoveId = Animator.StringToHash("Move");
    private static readonly int DiedId = Animator.StringToHash("Died");
    private static readonly int AttackId = Animator.StringToHash("Attack");
    private static readonly int AnimationSpeedId = Animator.StringToHash("AnimationSpeed");

    private bool _hasWarnedAboutMissingReferences;
    private Vector3 _previousPosition;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnEnable()
    {
        if (!ValidateReferences())
        {
            return;
        }

        _health.OnDied += OnDied;
        _health.OnRevived += OnRevived;

        if (_turret != null)
        {
            _turret.OnAimLocked += OnAimLocked;
        }

        _previousPosition = transform.position;
        SetAnimationSpeed();

        if (_health.IsDead)
        {
            _animator.Play("Died", 0, 1f);
        }
    }

    private void Start()
    {
        if (ValidateReferences())
        {
            Move(0);
        }
    }

    private void LateUpdate()
    {
        // 一時停止中は速さを計算できないので、今の動きのままにする。
        if (Time.deltaTime <= 0f || !ValidateReferences())
        {
            return;
        }

        Vector3 offset = transform.position - _previousPosition;
        offset.y = 0f;
        _previousPosition = transform.position;

        bool isWalking = !_health.IsDead && offset.magnitude / Time.deltaTime > _walkSpeedThreshold;
        Move(isWalking ? 1f : 0f);
    }

    private void OnDisable()
    {
        if (_turret != null)
        {
            _turret.OnAimLocked -= OnAimLocked;
        }

        if (_health == null)
        {
            return;
        }

        _health.OnDied -= OnDied;
        _health.OnRevived -= OnRevived;
    }

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    private bool ValidateReferences()
    {
        if (_animator != null && _health != null && _data != null)
        {
            return true;
        }

        if (!_hasWarnedAboutMissingReferences)
        {
            Debug.LogWarning($"[{nameof(EnemyAnimation)}] Animator、EnemyHealth、EnemyData のいずれかが未設定です。", this);
            _hasWarnedAboutMissingReferences = true;
        }

        return false;
    }

    private void SetAnimationSpeed()
    {
        _animator.SetFloat(AnimationSpeedId, _data.AnimationSpeed);
    }

    private void Move(float move)
    {
        _animator.SetFloat(MoveId, move);
    }

    private void OnAimLocked()
    {
        if (ValidateReferences() && !_health.IsDead)
        {
            _animator.SetTrigger(AttackId);
        }
    }

    private void OnDied()
    {
        if (ValidateReferences())
        {
            _animator.ResetTrigger(AttackId);
            _animator.SetTrigger(DiedId);
        }
    }

    private void OnRevived()
    {
        if (!ValidateReferences())
        {
            return;
        }

        _animator.ResetTrigger(DiedId);
        _animator.ResetTrigger(AttackId);
        _animator.Rebind();
        _animator.Update(0f);
        SetAnimationSpeed();
        Move(0);
    }
}
