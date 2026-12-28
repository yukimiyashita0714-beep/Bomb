using Bomb.Core;
using UnityEngine;

/// <summary>
/// 飛ぶ敵の移動。置いた場所を中心にした箱の中で、行き先を選んでは飛んでいくことを繰り返す。
/// プレイヤーを見つけている間 (<see cref="EnemyTurret.IsEngaged"/>) は減速して止まり、向きと射撃は EnemyTurret に任せる。
/// 倒されたら床まで落ち、復活したら置いた場所へ戻る。
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
[RequireComponent(typeof(EnemyTurret))]
[DisallowMultipleComponent]
public class FlyingEnemyMover : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("速さや落ち方などの調整値")]
    private FlyingEnemyData _data;

    [SerializeField, Tooltip("徘徊する範囲。置いた場所から前後・上下・左右にこの距離 (m) まで飛ぶ")]
    private Vector3 _roamHalfExtents = new Vector3(9f, 1f, 9f);

    [SerializeField, Tooltip("倒れたときに切る当たり判定。残骸がプレイヤーを閉じ込めないようにする")]
    private Collider _bodyCollider;

    // ==========================================
    // Private Fields
    // ==========================================

    private const int MAX_PICK_ATTEMPTS = 12;
    private const int HIT_BUFFER_SIZE = 32;
    private const float ARRIVE_DISTANCE = 0.3f;
    private const float RETRY_WAIT_SECONDS = 0.3f;

    /// <summary>壁に触れる手前で止まるための余白 (m)。</summary>
    private const float SKIN_WIDTH = 0.1f;

    private static readonly RaycastHit[] HitBuffer = new RaycastHit[HIT_BUFFER_SIZE];

    private EnemyHealth _health;
    private EnemyTurret _turret;
    private BombEvent _bombEvent;
    private Transform _player;

    private Vector3 _homePosition;
    private Quaternion _homeRotation;

    private Vector3 _velocity;
    private Vector3 _destination;
    private bool _hasDestination;
    private float _waitTimer;

    private bool _isFrozen;
    private bool _isFalling;
    private float _fallTimer;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _health = GetComponent<EnemyHealth>();
        _turret = GetComponent<EnemyTurret>();
        _bombEvent = FindAnyObjectByType<BombEvent>();
        _homePosition = transform.position;
        _homeRotation = transform.rotation;

        if (_data == null)
        {
            Debug.LogError($"[{nameof(FlyingEnemyMover)}] FlyingEnemyData が未設定のため動作できない。", this);
            enabled = false;
        }
    }

    private void Start()
    {
        // 行き先を選ぶときにプレイヤーを壁と間違えないよう、開始時に一度だけ探しておく。
        PlayerDamageReceiver player = FindAnyObjectByType<PlayerDamageReceiver>();

        if (player != null)
        {
            _player = player.transform;
        }

        // 何体か置いても一斉に動き出さないよう、最初の待ち時間をばらけさせる。
        _waitTimer = Random.Range(0f, _data.MaxWaitSeconds);
    }

    private void OnEnable()
    {
        _health.OnDied += HandleDied;
        _health.OnRevived += HandleRevived;

        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion += HandleExplosion;
        }
    }

    private void OnDisable()
    {
        _health.OnDied -= HandleDied;
        _health.OnRevived -= HandleRevived;

        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion -= HandleExplosion;
        }
    }

    private void Update()
    {
        if (_isFalling)
        {
            TickFall();
            return;
        }

        if (_isFrozen || _health.IsDead)
        {
            return;
        }

        if (_turret.IsEngaged)
        {
            // 撃ち終わったら、その場所から行き先を選び直す。
            _hasDestination = false;
            Move(Vector3.zero);
            return;
        }

        TickRoam();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.7f);
        Gizmos.DrawWireCube(Application.isPlaying ? _homePosition : transform.position, _roamHalfExtents * 2f);

        if (_hasDestination)
        {
            Gizmos.DrawLine(transform.position, _destination);
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    private void TickRoam()
    {
        if (!_hasDestination)
        {
            Move(Vector3.zero);
            _waitTimer -= Time.deltaTime;

            if (_waitTimer <= 0f && !TryPickDestination())
            {
                _waitTimer = RETRY_WAIT_SECONDS;
            }

            return;
        }

        Vector3 offset = _destination - transform.position;
        float distance = offset.magnitude;

        if (distance <= ARRIVE_DISTANCE)
        {
            StopAndWait(Random.Range(_data.MinWaitSeconds, _data.MaxWaitSeconds));
            return;
        }

        // 行き過ぎて戻らないよう、止まれる速さまで手前から落とす。
        float speed = Mathf.Min(_data.MoveSpeed, Mathf.Sqrt(2f * _data.Acceleration * distance));

        if (!Move(offset / distance * speed))
        {
            StopAndWait(RETRY_WAIT_SECONDS);
            return;
        }

        FaceMoveDirection();
    }

    private void StopAndWait(float seconds)
    {
        _hasDestination = false;
        _waitTimer = seconds;
    }

    /// <summary>箱の中から、間に障害物の無い行き先を探す。</summary>
    private bool TryPickDestination()
    {
        for (int i = 0; i < MAX_PICK_ATTEMPTS; i++)
        {
            Vector3 candidate = _homePosition + new Vector3(
                Random.Range(-_roamHalfExtents.x, _roamHalfExtents.x),
                Random.Range(-_roamHalfExtents.y, _roamHalfExtents.y),
                Random.Range(-_roamHalfExtents.z, _roamHalfExtents.z));

            Vector3 offset = candidate - transform.position;
            float distance = offset.magnitude;

            if (distance <= ARRIVE_DISTANCE || distance < _data.MinTravelDistance)
            {
                continue;
            }

            if (TryCastBody(offset / distance, distance, out _))
            {
                continue;
            }

            _destination = candidate;
            _hasDestination = true;
            return true;
        }

        return false;
    }

    /// <summary>目標の速度へ近づけながら動かす。障害物の手前で止まったら false。</summary>
    private bool Move(Vector3 targetVelocity)
    {
        _velocity = Vector3.MoveTowards(_velocity, targetVelocity, _data.Acceleration * Time.deltaTime);

        Vector3 delta = _velocity * Time.deltaTime;
        float distance = delta.magnitude;

        if (distance <= Mathf.Epsilon)
        {
            return true;
        }

        // 壊れた壁が元に戻るなど、行き先を選んだあとに道がふさがることもあるので毎回確かめる。
        if (TryCastBody(delta / distance, distance + SKIN_WIDTH, out _))
        {
            _velocity = Vector3.zero;
            return false;
        }

        transform.position += delta;
        return true;
    }

    private void FaceMoveDirection()
    {
        Vector3 direction = _velocity;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.01f)
        {
            return;
        }

        Quaternion look = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, _data.TurnSpeedDegrees * Time.deltaTime);
    }

    private bool TryCastBody(Vector3 direction, float distance, out RaycastHit closestHit)
    {
        int count = Physics.SphereCastNonAlloc(
            transform.position,
            _data.BodyRadius,
            direction,
            HitBuffer,
            distance,
            _data.ObstacleLayers,
            QueryTriggerInteraction.Ignore);

        return TryGetClosestObstacle(count, out closestHit);
    }

    private bool TryGetClosestObstacle(int count, out RaycastHit closestHit)
    {
        closestHit = default;
        bool isHit = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = HitBuffer[i];

            // 最初から重なっている相手 (距離0) は、抜け出せなくならないように無視する。
            if (hit.distance <= 0f || IsIgnored(hit.collider))
            {
                continue;
            }

            if (!isHit || hit.distance < closestHit.distance)
            {
                closestHit = hit;
                isHit = true;
            }
        }

        return isHit;
    }

    /// <summary>自分とプレイヤーは障害物に数えない。</summary>
    private bool IsIgnored(Collider other)
    {
        return other.transform.IsChildOf(transform) || (_player != null && other.transform.IsChildOf(_player));
    }

    private void TickFall()
    {
        _fallTimer += Time.deltaTime;
        _velocity.y -= _data.FallGravity * Time.deltaTime;

        // 横へは少し流れるだけにして、壁に当たったら真下へ落とす。
        Vector3 horizontal = new Vector3(_velocity.x, 0f, _velocity.z) * Time.deltaTime;
        float horizontalDistance = horizontal.magnitude;

        if (horizontalDistance > Mathf.Epsilon)
        {
            if (TryCastBody(horizontal / horizontalDistance, horizontalDistance + SKIN_WIDTH, out _))
            {
                _velocity.x = 0f;
                _velocity.z = 0f;
            }
            else
            {
                transform.position += horizontal;
            }
        }

        transform.Rotate(0f, _data.FallSpinDegrees * Time.deltaTime, 0f, Space.World);

        float fallDistance = -_velocity.y * Time.deltaTime;
        int count = Physics.RaycastNonAlloc(
            transform.position,
            Vector3.down,
            HitBuffer,
            fallDistance + _data.LandingHeight,
            _data.ObstacleLayers & ~(1 << gameObject.layer),
            QueryTriggerInteraction.Ignore);

        if (TryGetClosestObstacle(count, out RaycastHit floor))
        {
            transform.position = floor.point + Vector3.up * _data.LandingHeight;
            StopFall();
            return;
        }

        transform.position += Vector3.down * fallDistance;

        if (_fallTimer >= _data.MaxFallSeconds)
        {
            StopFall();
        }
    }

    private void StopFall()
    {
        _isFalling = false;
        _velocity = Vector3.zero;
    }

    private void SetBodyColliderEnabled(bool isEnabled)
    {
        if (_bodyCollider != null)
        {
            _bodyCollider.enabled = isEnabled;
        }
    }

    private void HandleDied()
    {
        _hasDestination = false;
        _isFalling = true;
        _fallTimer = 0f;
        _velocity.y = 0f;
        SetBodyColliderEnabled(false);
    }

    /// <summary>落ちた場所ではなく、置いた場所から徘徊をやり直す。</summary>
    private void HandleRevived()
    {
        StopFall();
        StopAndWait(Random.Range(0f, _data.MaxWaitSeconds));
        transform.SetPositionAndRotation(_homePosition, _homeRotation);
        SetBodyColliderEnabled(true);
    }

    /// <summary>起爆後は、ほかの敵と同じくその場で止まる。</summary>
    private void HandleExplosion()
    {
        _isFrozen = true;
        _velocity = Vector3.zero;
    }
}
