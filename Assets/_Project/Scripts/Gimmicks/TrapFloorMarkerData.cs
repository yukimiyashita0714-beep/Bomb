using UnityEngine;

/// <summary>
/// 罠の床の目印 (<see cref="TrapFloorMarker"/>) の色と光り方の調整値。閉じ込めと緊急隔壁で共有する。
/// 爆弾を置く前は黄色でぼんやり光り、作動待ちの間は赤く点滅し、作動したら赤く強く光る。
/// </summary>
[CreateAssetMenu(fileName = "SO_TrapFloorMarkerData", menuName = "Bomb/Gimmicks/Trap Floor Marker Data")]
public class TrapFloorMarkerData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Idle (爆弾を置く前)")]
    [SerializeField, Tooltip("爆弾を置く前の色。まだ作動しないが、罠があることは分かるようにする")]
    private Color _idleColor = new Color(1f, 0.75f, 0.1f);

    [SerializeField, Tooltip("爆弾を置く前の光の強さ")]
    [Min(0f)]
    private float _idleIntensity = 0.6f;

    [Header("Armed (作動待ち)")]
    [SerializeField, Tooltip("作動待ちの間の色 (点滅する)")]
    private Color _armedColor = new Color(1f, 0.12f, 0.05f);

    [SerializeField, Tooltip("作動待ちの点滅の、いちばん暗いときの強さ")]
    [Min(0f)]
    private float _armedMinIntensity = 0.3f;

    [SerializeField, Tooltip("作動待ちの点滅の、いちばん明るいときの強さ")]
    [Min(0f)]
    private float _armedMaxIntensity = 3f;

    [SerializeField, Tooltip("作動待ちの点滅の速さ (回/秒)")]
    [Min(0.1f)]
    private float _armedBlinkPerSecond = 2f;

    [Header("Fired (作動中)")]
    [SerializeField, Tooltip("作動している間の色")]
    private Color _firedColor = new Color(1f, 0.05f, 0.02f);

    [SerializeField, Tooltip("作動している間の光の強さ")]
    [Min(0f)]
    private float _firedIntensity = 2.5f;

    [Header("Off (終わったあと)")]
    [SerializeField, Tooltip("終わったあとの色 (光らない)")]
    private Color _offColor = new Color(0.25f, 0.25f, 0.25f);

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>爆弾を置く前の色。</summary>
    public Color IdleColor => _idleColor;

    /// <summary>爆弾を置く前の光の強さ。</summary>
    public float IdleIntensity => _idleIntensity;

    /// <summary>作動待ちの色。</summary>
    public Color ArmedColor => _armedColor;

    /// <summary>作動待ちの点滅の速さ (回/秒)。</summary>
    public float ArmedBlinkPerSecond => _armedBlinkPerSecond;

    /// <summary>作動中の色。</summary>
    public Color FiredColor => _firedColor;

    /// <summary>作動中の光の強さ。</summary>
    public float FiredIntensity => _firedIntensity;

    /// <summary>終わったあとの色。</summary>
    public Color OffColor => _offColor;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>点滅の明るさ (0〜1) から、作動待ちの光の強さを返す。</summary>
    public float GetArmedIntensity(float blink)
    {
        return Mathf.Lerp(_armedMinIntensity, _armedMaxIntensity, blink);
    }
}
