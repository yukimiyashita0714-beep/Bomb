using System;
using Bomb.Core;
using UnityEngine;

/// <summary>
/// その場から動かない砲台型の敵。
/// 範囲内でプレイヤーが見えたら「向く → 予告線と警告音で狙う → 1発撃つ → 少し待つ → また狙う」を繰り返し、見失ったら最初に戻る。
/// 予告の最後の少しだけ狙いを固定し、プレイヤーが線を見て避けられるようにする。
/// 音と見た目の演出はイベントで外へ出し、ここは判断と発射だけを持つ。
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
[DisallowMultipleComponent]
public class EnemyTurret : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Data")]
    [SerializeField, Tooltip("範囲・発射間隔・弾などの調整値")]
    private EnemyData _data;

    [Header("References")]
    [SerializeField, Tooltip("弾が出る位置。向きは使わず、ここからプレイヤーへ向けて撃つ")]
    private Transform _muzzle;

    [SerializeField, Tooltip("撃つ弾のプレハブ")]
    private EnemyBullet _bulletPrefab;

    [SerializeField, Tooltip("撃つ前に出す予告線")]
    private LineRenderer _warningLine;

    // ==========================================
    // Private Fields
    // ==========================================

    private enum State
    {
        Idle,
        Turning,
        Warning,
        Cooldown,
        Dead,
    }

    /// <summary>予告線がプレイヤーを突き抜けるときに調べ直す回数の上限。プレイヤーのコライダーが複数あっても抜けられるように。</summary>
    private const int WARNING_LINE_MAX_PASS_THROUGH = 4;

    /// <summary>突き抜けたあと、同じコライダーにまた当たらないよう少し先から調べ直す距離 (m)。</summary>
    private const float WARNING_LINE_SKIN = 0.01f;

    private EnemyHealth _health;
    private BombEvent _bombEvent;
    private bool _isFrozen;
    private Transform _target;
    private Collider _targetCollider;

    private State _state = State.Idle;
    private float _stateTimer;
    private float _lostSightTimer;
    private Quaternion _turnStartRotation;
    private Vector3 _lastAimPoint;
    private Vector3 _shotAimPoint;
    private bool _isAimLocked;
    private bool _isTargetVisible;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>プレイヤーを見つけて攻撃の流れに入っていれば true。</summary>
    public bool IsEngaged => _state != State.Idle && _state != State.Dead;

    /// <summary>今狙っている位置。撃つ直前に狙いを固定したあとは、固定した位置を返す。</summary>
    public Vector3 AimPoint => _state == State.Warning ? _shotAimPoint : _lastAimPoint;

    // ==========================================
    // Events
    // ==========================================

    /// <summary>予告線を出した瞬間に発火する。警告音はこれで鳴らす。</summary>
    public event Action OnWarningStarted;

    /// <summary>撃つ直前に狙いを固定した瞬間に発火する。攻撃の動きはこれで始める。</summary>
    public event Action OnAimLocked;

    /// <summary>弾を撃った瞬間に発火する。引数は発射位置。</summary>
    public event Action<Vector3> OnFired;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _health = GetComponent<EnemyHealth>();
        _bombEvent = FindAnyObjectByType<BombEvent>();

        if (_data == null || _muzzle == null || _bulletPrefab == null)
        {
            Debug.LogError($"[{nameof(EnemyTurret)}] EnemyData / Muzzle / Bullet Prefab のどれかが未設定のため動作できない。", this);
            enabled = false;
            return;
        }

        SetWarningLineVisible(false);
    }

    private void Start()
    {
        // 敵はプレハブとしてあとから置くので、シーンのプレイヤーを Inspector で渡せない。開始時に一度だけ探す。
        PlayerDamageReceiver player = FindAnyObjectByType<PlayerDamageReceiver>();

        if (player == null)
        {
            Debug.LogWarning($"[{nameof(EnemyTurret)}] シーンにプレイヤー (PlayerDamageReceiver) が無いので攻撃しない。", this);
            return;
        }

        _target = player.transform;
        _targetCollider = player.GetComponent<Collider>();
    }

    private void OnEnable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion += HandleExplosion;
        }

        if (_health != null)
        {
            _health.OnDied += HandleDied;
            _health.OnRevived += HandleRevived;
        }
    }

    private void OnDisable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion -= HandleExplosion;
        }

        if (_health != null)
        {
            _health.OnDied -= HandleDied;
            _health.OnRevived -= HandleRevived;
        }

        SetWarningLineVisible(false);
    }

    private void Update()
    {
        if (_isFrozen || _state == State.Dead || _target == null)
        {
            return;
        }

        UpdateSight();

        switch (_state)
        {
            case State.Idle:
                TickIdle();
                break;

            case State.Turning:
                TickTurning();
                break;

            case State.Warning:
                TickWarning();
                break;

            case State.Cooldown:
                TickCooldown();
                break;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (_data == null)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, _data.AttackRange);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>起爆後は予告線を消し、旋回と発射を止める。</summary>
    private void HandleExplosion()
    {
        _isFrozen = true;
        SetWarningLineVisible(false);
    }

    private void UpdateSight()
    {
        _isTargetVisible = TryGetVisibleAimPoint(out Vector3 aimPoint);

        if (_isTargetVisible)
        {
            _lastAimPoint = aimPoint;
            _lostSightTimer = 0f;
            return;
        }

        if (_state == State.Idle)
        {
            return;
        }

        _lostSightTimer += Time.deltaTime;

        if (_lostSightTimer > _data.LoseSightGraceSeconds)
        {
            ChangeState(State.Idle);
        }
    }

    private void TickIdle()
    {
        if (!_isTargetVisible)
        {
            return;
        }

        _turnStartRotation = transform.rotation;
        ChangeState(State.Turning);
    }

    private void TickTurning()
    {
        _stateTimer += Time.deltaTime;

        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stateTimer / _data.TurnSeconds));
        transform.rotation = Quaternion.Slerp(_turnStartRotation, GetFacingRotation(_lastAimPoint), t);

        if (_stateTimer >= _data.TurnSeconds)
        {
            StartWarning();
        }
    }

    /// <summary>1発ぶんの狙いを始める。予告線を出して警告音を鳴らす。</summary>
    private void StartWarning()
    {
        ChangeState(State.Warning);
        _isAimLocked = false;
        _shotAimPoint = _lastAimPoint;
        SetWarningLineVisible(true);
        OnWarningStarted?.Invoke();
    }

    private void TickWarning()
    {
        _stateTimer += Time.deltaTime;

        // 最後の少しは狙いを固定する。固定中は向きも線も動かさない。
        if (!_isAimLocked && _stateTimer >= _data.WarningSeconds - _data.AimLockSeconds)
        {
            _isAimLocked = true;
            OnAimLocked?.Invoke();
        }

        if (!_isAimLocked)
        {
            _shotAimPoint = _lastAimPoint;
            FaceTarget();
        }

        UpdateWarningLine();

        if (_stateTimer >= _data.WarningSeconds)
        {
            SetWarningLineVisible(false);
            Fire();
            ChangeState(State.Cooldown);
        }
    }

    private void TickCooldown()
    {
        _stateTimer += Time.deltaTime;

        FaceTarget();

        if (_stateTimer >= _data.ShotCooldownSeconds)
        {
            StartWarning();
        }
    }

    private void ChangeState(State next)
    {
        _state = next;
        _stateTimer = 0f;

        if (next == State.Idle || next == State.Dead)
        {
            SetWarningLineVisible(false);
        }
    }

    /// <summary>
    /// 範囲内で、間に壁が無ければ狙う位置を返す。
    /// 足元ではなく体の中心を狙う。足元だと床すれすれの線が段差にかすって見えない扱いになりやすい。
    /// </summary>
    private bool TryGetVisibleAimPoint(out Vector3 aimPoint)
    {
        aimPoint = _targetCollider != null ? _targetCollider.bounds.center : _target.position;

        Vector3 origin = _muzzle.position;
        Vector3 offset = aimPoint - origin;
        float distance = offset.magnitude;

        if (distance > _data.AttackRange)
        {
            return false;
        }

        if (distance <= Mathf.Epsilon)
        {
            return true;
        }

        int mask = _data.SightBlockLayers & ~(1 << gameObject.layer);

        if (!Physics.Raycast(origin, offset / distance, out RaycastHit hit, distance, mask, QueryTriggerInteraction.Ignore))
        {
            return true;
        }

        // 最初に当たったのがプレイヤー自身なら、間に壁は無い。
        return hit.collider.transform.IsChildOf(_target);
    }

    private void FaceTarget()
    {
        transform.rotation = GetFacingRotation(_lastAimPoint);
    }

    /// <summary>水平方向だけプレイヤーへ向ける。上下まで傾けると地面に置いた砲台が浮いて見えるため。</summary>
    private Quaternion GetFacingRotation(Vector3 point)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= Mathf.Epsilon)
        {
            return transform.rotation;
        }

        return Quaternion.LookRotation(direction, Vector3.up);
    }

    private void Fire()
    {
        Vector3 origin = _muzzle.position;
        Vector3 direction = _shotAimPoint - origin;

        if (direction.sqrMagnitude <= Mathf.Epsilon)
        {
            direction = transform.forward;
        }

        EnemyBullet bullet = Instantiate(_bulletPrefab, origin, Quaternion.identity);
        bullet.Launch(direction, _data, gameObject.layer);

        OnFired?.Invoke(origin);
    }

    private void UpdateWarningLine()
    {
        if (_warningLine == null)
        {
            return;
        }

        Vector3 origin = _muzzle.position;
        _warningLine.SetPosition(0, origin);
        _warningLine.SetPosition(1, GetWarningLineEnd(origin));
    }

    /// <summary>
    /// プレイヤーの方へ伸ばし、プレイヤーは突き抜けて、弾が当たる壁で止めた終点を返す。
    /// 壁が無ければ最大の長さで止める。
    /// </summary>
    private Vector3 GetWarningLineEnd(Vector3 origin)
    {
        Vector3 offset = _shotAimPoint - origin;
        Vector3 direction = offset.sqrMagnitude > Mathf.Epsilon ? offset.normalized : transform.forward;

        float maxLength = _data.WarningLineMaxLength;
        int mask = _data.BulletHitLayers & ~(1 << gameObject.layer);

        Vector3 start = origin;
        float remaining = maxLength;

        // プレイヤーに当たったら、その少し先からもう一度調べる。RaycastAll を使わず確保を出さないため。
        for (int i = 0; i < WARNING_LINE_MAX_PASS_THROUGH; i++)
        {
            if (!Physics.Raycast(start, direction, out RaycastHit hit, remaining, mask, QueryTriggerInteraction.Ignore))
            {
                break;
            }

            if (_target == null || !hit.collider.transform.IsChildOf(_target))
            {
                return hit.point;
            }

            float advance = hit.distance + WARNING_LINE_SKIN;
            start += direction * advance;
            remaining -= advance;

            if (remaining <= 0f)
            {
                break;
            }
        }

        return origin + direction * maxLength;
    }

    private void SetWarningLineVisible(bool isVisible)
    {
        if (_warningLine == null)
        {
            return;
        }

        if (isVisible)
        {
            _warningLine.useWorldSpace = true;
            _warningLine.positionCount = 2;
            UpdateWarningLine();
        }

        _warningLine.enabled = isVisible;
    }

    private void HandleDied()
    {
        ChangeState(State.Dead);
    }

    /// <summary>復活したら、見つける前の状態からやり直す。</summary>
    private void HandleRevived()
    {
        _lostSightTimer = 0f;
        ChangeState(State.Idle);
    }
}
