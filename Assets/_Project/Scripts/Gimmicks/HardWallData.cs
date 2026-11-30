using UnityEngine;

/// <summary>
/// 罠でせり上がる・降りてくる「硬い壁」(<see cref="HardWall"/>) の調整値。
/// 隔壁 (EmergencyBulkhead) と閉じ込め (LockdownZone) の壁で共有する。
/// </summary>
[CreateAssetMenu(fileName = "SO_HardWallData", menuName = "Bomb/Gimmicks/Hard Wall Data")]
public class HardWallData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Durability")]
    [SerializeField, Tooltip("グレネードが何回当たったら壊れるか")]
    [Min(1)]
    private int _hitsToBreak = 3;

    [SerializeField, Tooltip("オンなら、閉まっている壁にグレネードが当たったとき、跳ね返さずにすぐ爆発させる (確実に1回と数える)")]
    private bool _detonatesGrenadesOnContact = true;

    [Header("Hit Feedback")]
    [SerializeField, Tooltip("無傷のときの色")]
    private Color _intactColor = new Color(0.35f, 0.38f, 0.42f);

    [SerializeField, Tooltip("壊れる寸前の色。当たるたびにこの色へ近づく")]
    private Color _crackedColor = new Color(0.9f, 0.25f, 0.15f);

    [SerializeField, Tooltip("当たった瞬間に光らせる色 (発光)")]
    [ColorUsage(false, true)]
    private Color _hitFlashColor = new Color(2f, 0.6f, 0.2f);

    [SerializeField, Tooltip("当たった瞬間の光が消えるまでの時間 (秒)")]
    [Min(0.01f)]
    private float _hitFlashSeconds = 0.25f;

    [SerializeField, Tooltip("当たったときに揺れる大きさ (m)")]
    [Min(0f)]
    private float _hitShakeDistance = 0.08f;

    [SerializeField, Tooltip("当たったときに揺れる時間 (秒)")]
    [Min(0.01f)]
    private float _hitShakeSeconds = 0.2f;

    [Header("Move")]
    [SerializeField, Tooltip("閉まる・開くときの動き方。横軸が経過割合 (0〜1)、縦軸が進み具合 (0〜1)")]
    private AnimationCurve _moveCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Main Target Blast")]
    [SerializeField, Tooltip("メインターゲットの爆発の合図から、閉まっている壁が砕けるまでの時間 (秒)。爆風が届くころに合わせる")]
    [Min(0f)]
    private float _mainBlastDelaySeconds = 1.2f;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>壊れるまでの回数。</summary>
    public int HitsToBreak => _hitsToBreak;

    /// <summary>閉まっている壁にグレネードが当たったら、すぐ爆発させるなら true。</summary>
    public bool DetonatesGrenadesOnContact => _detonatesGrenadesOnContact;

    /// <summary>無傷のときの色。</summary>
    public Color IntactColor => _intactColor;

    /// <summary>壊れる寸前の色。</summary>
    public Color CrackedColor => _crackedColor;

    /// <summary>当たった瞬間の発光色。</summary>
    public Color HitFlashColor => _hitFlashColor;

    /// <summary>当たった瞬間の光が消えるまでの時間 (秒)。</summary>
    public float HitFlashSeconds => _hitFlashSeconds;

    /// <summary>当たったときに揺れる大きさ (m)。</summary>
    public float HitShakeDistance => _hitShakeDistance;

    /// <summary>当たったときに揺れる時間 (秒)。</summary>
    public float HitShakeSeconds => _hitShakeSeconds;

    /// <summary>メインターゲットの爆発の合図から砕けるまでの時間 (秒)。</summary>
    public float MainBlastDelaySeconds => _mainBlastDelaySeconds;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>動きの経過割合 (0〜1) から、進み具合 (0〜1) を返す。</summary>
    public float EvaluateMove(float t)
    {
        return _moveCurve != null && _moveCurve.length > 0 ? _moveCurve.Evaluate(t) : t;
    }
}
