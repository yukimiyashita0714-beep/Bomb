using UnityEngine;

/// <summary>
/// 飛ぶ敵の動きの調整値。体力・射程・弾などは今までどおり <see cref="EnemyData"/> 側で調整する。
/// </summary>
[CreateAssetMenu(fileName = "SO_FlyingEnemyData", menuName = "Bomb/Flying Enemy Data")]
public class FlyingEnemyData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Roam")]
    [SerializeField, Tooltip("徘徊するときの速さ (m/s)")]
    [Range(0.5f, 20f)]
    private float _moveSpeed = 4f;

    [SerializeField, Tooltip("加速と減速の強さ (m/s²)。小さいほどふわっと動く")]
    [Range(0.5f, 40f)]
    private float _acceleration = 5f;

    [SerializeField, Tooltip("進む方向へ向き直る速さ (度/秒)")]
    [Range(10f, 720f)]
    private float _turnSpeedDegrees = 140f;

    [SerializeField, Tooltip("目的地に着いてから次へ動き出すまでの最短の時間 (秒)")]
    [Range(0f, 10f)]
    private float _minWaitSeconds = 0.4f;

    [SerializeField, Tooltip("目的地に着いてから次へ動き出すまでの最長の時間 (秒)")]
    [Range(0f, 10f)]
    private float _maxWaitSeconds = 1.6f;

    [SerializeField, Tooltip("次の目的地までの最短の距離 (m)。小さすぎると細かく動いて落ち着かない")]
    [Range(0f, 20f)]
    private float _minTravelDistance = 4f;

    [Header("Obstacle")]
    [SerializeField, Tooltip("ぶつかり判定に使う球の半径 (m)。プロペラの端まで入る大きさにする")]
    [Range(0.1f, 5f)]
    private float _bodyRadius = 1.3f;

    [SerializeField, Tooltip("よける相手の Layer。自分とプレイヤーは自動で外す")]
    private LayerMask _obstacleLayers = ~0;

    [Header("View")]
    [SerializeField, Tooltip("旋回するときに機体を傾ける最大の角度 (度)")]
    [Range(0f, 45f)]
    private float _maxBankDegrees = 14f;

    [SerializeField, Tooltip("機体の傾きと銃の向きが追いつく速さ。大きいほど素早い")]
    [Range(1f, 30f)]
    private float _viewSharpness = 7f;

    [SerializeField, Tooltip("銃を下へ向けられる最大の角度 (度)")]
    [Range(0f, 90f)]
    private float _maxGunDownDegrees = 80f;

    [SerializeField, Tooltip("銃を上へ向けられる最大の角度 (度)")]
    [Range(0f, 90f)]
    private float _maxGunUpDegrees = 25f;

    [Header("Fall")]
    [SerializeField, Tooltip("倒されて落ちるときの重力 (m/s²)")]
    [Range(1f, 40f)]
    private float _fallGravity = 11f;

    [SerializeField, Tooltip("落ちながら回る速さ (度/秒)")]
    [Range(0f, 720f)]
    private float _fallSpinDegrees = 200f;

    [SerializeField, Tooltip("床に着いたとみなす高さ。機体の中心から床までの距離 (m)")]
    [Range(0f, 3f)]
    private float _landingHeight = 0.65f;

    [SerializeField, Tooltip("床が見つからないときに落ち続ける最長の時間 (秒)")]
    [Range(0.5f, 20f)]
    private float _maxFallSeconds = 6f;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>徘徊するときの速さ (m/s)。</summary>
    public float MoveSpeed => _moveSpeed;

    /// <summary>加速と減速の強さ (m/s²)。</summary>
    public float Acceleration => _acceleration;

    /// <summary>進む方向へ向き直る速さ (度/秒)。</summary>
    public float TurnSpeedDegrees => _turnSpeedDegrees;

    /// <summary>次へ動き出すまでの最短の時間 (秒)。</summary>
    public float MinWaitSeconds => _minWaitSeconds;

    /// <summary>次へ動き出すまでの最長の時間 (秒)。</summary>
    public float MaxWaitSeconds => _maxWaitSeconds;

    /// <summary>次の目的地までの最短の距離 (m)。</summary>
    public float MinTravelDistance => _minTravelDistance;

    /// <summary>ぶつかり判定に使う球の半径 (m)。</summary>
    public float BodyRadius => _bodyRadius;

    /// <summary>よける相手の Layer。</summary>
    public LayerMask ObstacleLayers => _obstacleLayers;

    /// <summary>機体を傾ける最大の角度 (度)。</summary>
    public float MaxBankDegrees => _maxBankDegrees;

    /// <summary>傾きと銃の向きが追いつく速さ。</summary>
    public float ViewSharpness => _viewSharpness;

    /// <summary>銃を下へ向けられる最大の角度 (度)。</summary>
    public float MaxGunDownDegrees => _maxGunDownDegrees;

    /// <summary>銃を上へ向けられる最大の角度 (度)。</summary>
    public float MaxGunUpDegrees => _maxGunUpDegrees;

    /// <summary>落ちるときの重力 (m/s²)。</summary>
    public float FallGravity => _fallGravity;

    /// <summary>落ちながら回る速さ (度/秒)。</summary>
    public float FallSpinDegrees => _fallSpinDegrees;

    /// <summary>床に着いたとみなす、機体の中心から床までの距離 (m)。</summary>
    public float LandingHeight => _landingHeight;

    /// <summary>床が見つからないときに落ち続ける最長の時間 (秒)。</summary>
    public float MaxFallSeconds => _maxFallSeconds;
}
