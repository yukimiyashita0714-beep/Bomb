using System.Collections.Generic;
using Bomb.Core;
using UnityEngine;

/// <summary>
/// 敵をプレイヤーに向かって歩かせる。撃つのと、撃つときにプレイヤーへ向くのは同じ敵の <see cref="EnemyTurret"/> に任せる。
/// プレイヤーが見えていればまっすぐ近づき、見えなければプレイヤーが通った跡 (少しずつ記録した位置) をたどる。
/// そのため、プレイヤーが壁に開けた穴やシャッターの跡を通って、ナビメッシュ無しで追いかけられる。
/// 壁や閉まったシャッターは通り抜けない (球を飛ばして確かめ、ぶつかる所では壁に沿ってずれる)。高さは置いた位置のまま変えない。
/// 近くまで来たら止まって撃つ。倒されたら止まる。
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
public class EnemyChaser : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Min(0f), Tooltip("歩く速さ (m/秒)。プレイヤーの前進 (10) より遅くして、走れば逃げ切れるようにする")]
    private float _moveSpeed = 6f;

    [SerializeField, Min(0f), Tooltip("向きを変える速さ (度/秒)。撃つ流れに入っている間は EnemyTurret が向きを決める")]
    private float _turnSpeedDegrees = 360f;

    [SerializeField, Min(0f), Tooltip("プレイヤーが見えていて、この距離 (m) より近ければ止まって撃つ")]
    private float _stopDistance = 8f;

    [SerializeField, Min(0.1f), Tooltip("プレイヤーの跡を記録する間隔 (m)。この距離だけ動くたびに1つ記録する")]
    private float _trailSpacing = 1.5f;

    [SerializeField, Min(0.1f), Tooltip("跡に着いたとみなす距離 (m)")]
    private float _trailReachDistance = 1f;

    [SerializeField, Min(1), Tooltip("跡を覚えておく最大の数。古いものから捨てる")]
    private int _maxTrailCount = 200;

    [SerializeField, Min(0.05f), Tooltip("ぶつかり判定に使う球の半径 (m)")]
    private float _bodyRadius = 0.6f;

    [SerializeField, Min(0f), Tooltip("ぶつかり判定と見通しの確認をする高さ (足元から, m)")]
    private float _bodyHeight = 1f;

    [SerializeField, Tooltip("ぶつかる相手・見通しをさえぎる相手のレイヤー")]
    private LayerMask _obstacleLayers = ~0;

    // ==========================================
    // Private Fields
    // ==========================================

    private const float SKIN_WIDTH = 0.05f;

    private EnemyHealth _health;
    private BombEvent _bombEvent;
    private bool _isFrozen;
    private EnemyTurret _turret;
    private Transform _target;
    private readonly Queue<Vector3> _trail = new Queue<Vector3>();
    private Vector3 _lastTrailPoint;
    private float _height;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _health = GetComponent<EnemyHealth>();
        _bombEvent = FindAnyObjectByType<BombEvent>();
        _turret = GetComponent<EnemyTurret>();
        _height = transform.position.y;
    }

    private void Start()
    {
        PlayerDamageReceiver player = FindAnyObjectByType<PlayerDamageReceiver>();

        if (player == null)
        {
            Debug.LogWarning($"[{nameof(EnemyChaser)}] シーンにプレイヤー (PlayerDamageReceiver) が無いので追いかけない。", this);
            enabled = false;
            return;
        }

        _target = player.transform;
    }

    private void OnEnable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion += HandleExplosion;
        }

        // 爆弾を付けたあとに出てきたときから跡を取り直す。
        _trail.Clear();

        if (_target != null)
        {
            _lastTrailPoint = _target.position;
        }
    }

    private void OnDisable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion -= HandleExplosion;
        }
    }

    private void Update()
    {
        if (_isFrozen || _target == null || _health.IsDead)
        {
            return;
        }

        RecordTrail();

        bool isTargetVisible = CanSeeTarget();
        Vector3 destination = GetDestination(isTargetVisible);
        Vector3 offset = destination - transform.position;
        offset.y = 0f;

        float distanceToTarget = Vector3.Distance(Flatten(transform.position), Flatten(_target.position));
        bool isCloseEnough = isTargetVisible && distanceToTarget <= _stopDistance;

        if (!isCloseEnough && offset.sqrMagnitude > Mathf.Epsilon)
        {
            Move(offset.normalized * (_moveSpeed * Time.deltaTime));
        }

        bool isTurretEngaged = _turret != null && _turret.IsEngaged;

        if (!isTurretEngaged && offset.sqrMagnitude > Mathf.Epsilon)
        {
            Quaternion look = Quaternion.LookRotation(offset.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, _turnSpeedDegrees * Time.deltaTime);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        Vector3 previous = transform.position;

        foreach (Vector3 point in _trail)
        {
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>起爆後は移動と旋回を止める。</summary>
    private void HandleExplosion()
    {
        _isFrozen = true;
    }

    private void RecordTrail()
    {
        Vector3 position = _target.position;

        if ((Flatten(position) - Flatten(_lastTrailPoint)).sqrMagnitude < _trailSpacing * _trailSpacing)
        {
            return;
        }

        _trail.Enqueue(position);
        _lastTrailPoint = position;

        while (_trail.Count > _maxTrailCount)
        {
            _trail.Dequeue();
        }
    }

    /// <summary>見えていればプレイヤーへ。見えなければ跡の一番古い所へ (着いた跡は捨てる)。</summary>
    private Vector3 GetDestination(bool isTargetVisible)
    {
        if (isTargetVisible)
        {
            // まっすぐ行けるなら、そこまでの跡はもう要らない。
            _trail.Clear();
            _lastTrailPoint = _target.position;
            return _target.position;
        }

        while (_trail.Count > 0)
        {
            Vector3 next = _trail.Peek();

            if ((Flatten(next) - Flatten(transform.position)).sqrMagnitude > _trailReachDistance * _trailReachDistance)
            {
                return next;
            }

            _trail.Dequeue();
        }

        // 跡が無ければ、最後に見えていた方へ向かう。
        return _lastTrailPoint;
    }

    private bool CanSeeTarget()
    {
        Vector3 origin = transform.position + Vector3.up * _bodyHeight;
        Vector3 targetPoint = _target.position + Vector3.up * _bodyHeight;
        Vector3 offset = targetPoint - origin;
        float distance = offset.magnitude;

        if (distance <= Mathf.Epsilon)
        {
            return true;
        }

        RaycastHit[] hits = Physics.RaycastAll(origin, offset / distance, distance, _obstacleLayers, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (IsIgnored(hit.collider))
            {
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>壁にぶつかる所では、壁に沿ってずらして動く。それでもぶつかるなら止まる。</summary>
    private void Move(Vector3 delta)
    {
        if (!TryCast(delta, out RaycastHit hit))
        {
            ApplyMove(delta);
            return;
        }

        // ぶつかる手前まで進み、残りは壁に沿った向きに直す。
        float distance = delta.magnitude;
        float allowed = Mathf.Max(0f, hit.distance - SKIN_WIDTH);
        Vector3 direction = delta / distance;
        ApplyMove(direction * allowed);

        Vector3 normal = hit.normal;
        normal.y = 0f;

        if (normal.sqrMagnitude <= Mathf.Epsilon)
        {
            return;
        }

        Vector3 slide = Vector3.ProjectOnPlane(direction * (distance - allowed), normal.normalized);

        if (slide.sqrMagnitude > Mathf.Epsilon && !TryCast(slide, out _))
        {
            ApplyMove(slide);
        }
    }

    private bool TryCast(Vector3 delta, out RaycastHit closestHit)
    {
        closestHit = default;
        float distance = delta.magnitude;

        if (distance <= Mathf.Epsilon)
        {
            return false;
        }

        Vector3 origin = transform.position + Vector3.up * _bodyHeight;
        RaycastHit[] hits = Physics.SphereCastAll(origin, _bodyRadius, delta / distance, distance + SKIN_WIDTH, _obstacleLayers, QueryTriggerInteraction.Ignore);
        bool isHit = false;
        float closest = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            // 最初から重なっている相手 (距離0) は、抜け出せなくならないように無視する。
            if (IsIgnored(hit.collider) || hit.distance <= 0f)
            {
                continue;
            }

            if (hit.distance < closest)
            {
                closest = hit.distance;
                closestHit = hit;
                isHit = true;
            }
        }

        return isHit;
    }

    private void ApplyMove(Vector3 delta)
    {
        Vector3 position = transform.position + delta;
        position.y = _height;
        transform.position = position;
    }

    /// <summary>自分とプレイヤーは、ぶつかる相手・さえぎる相手に数えない。</summary>
    private bool IsIgnored(Collider other)
    {
        return other.transform.IsChildOf(transform) || other.transform.IsChildOf(_target);
    }

    private static Vector3 Flatten(Vector3 value)
    {
        value.y = 0f;
        return value;
    }
}
