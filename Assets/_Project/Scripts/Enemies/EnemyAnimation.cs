using UnityEngine;

public class EnemyAnimation : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private EnemyData _data;

    [SerializeField] private Animator _animator;

    [SerializeField] private EnemyHealth _health;

    // ==========================================
    // Private Fields
    // ==========================================

    private bool _hasWarnedAboutMissingReferences;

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

    private void OnDisable()
    {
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
        _animator.SetFloat("AnimationSpeed", _data.AnimationSpeed);
    }

    private void Move(float move)
    {
        _animator.SetFloat("Move", move);
    }

    private void OnDied()
    {
        if (ValidateReferences())
        {
            _animator.SetTrigger("Died");
        }
    }

    private void OnRevived()
    {
        if (!ValidateReferences())
        {
            return;
        }

        _animator.ResetTrigger("Died");
        _animator.Rebind();
        _animator.Update(0f);
        SetAnimationSpeed();
        Move(0);
    }
}
