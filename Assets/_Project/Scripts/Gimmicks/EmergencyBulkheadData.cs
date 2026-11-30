using UnityEngine;

/// <summary>
/// 緊急隔壁 (<see cref="EmergencyBulkhead"/>) の調整値。
/// メインに爆弾を置くとカウントダウンが始まり、0 になると隔壁が降りて道をふさぐ。
/// </summary>
[CreateAssetMenu(fileName = "SO_EmergencyBulkheadData", menuName = "Bomb/Gimmicks/Emergency Bulkhead Data")]
public class EmergencyBulkheadData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Timing")]
    [SerializeField, Tooltip("爆弾を置いてから、カウントダウンが始まるまでの時間 (秒)。隔壁ごとに Inspector で足すこともできる")]
    [Min(0f)]
    private float _startDelaySeconds = 2f;

    [SerializeField, Tooltip("カウントダウンの秒数。0 になったら隔壁が閉まり始める")]
    [Min(1)]
    private int _countdownSeconds = 5;

    [SerializeField, Tooltip("隔壁が降りきるまでの時間 (秒)")]
    [Min(0.05f)]
    private float _closeSeconds = 0.6f;

    [Header("Anti Softlock")]
    [SerializeField, Tooltip("オンなら、閉まってから一定時間たつと隔壁が上がって開く (グレネードが無くて出られなくなるのを防ぐ)")]
    private bool _autoReleases = true;

    [SerializeField, Tooltip("閉まってから自動で開くまでの時間 (秒)")]
    [Min(1f)]
    private float _autoReleaseSeconds = 20f;

    [SerializeField, Tooltip("自動で開くときに上がりきるまでの時間 (秒)")]
    [Min(0.05f)]
    private float _openSeconds = 1f;

    [Header("Display")]
    [SerializeField, Tooltip("カウントダウン中の表示。{0} に残り秒数が入る")]
    private string _countdownFormat = "CLOSING\n{0}";

    [SerializeField, Tooltip("閉まっている間の表示")]
    private string _lockedText = "LOCKED";

    [SerializeField, Tooltip("警告灯が明滅する速さ (回/秒)")]
    [Min(0.1f)]
    private float _alarmBlinkPerSecond = 2f;

    [SerializeField, Tooltip("警告灯の明るさ")]
    [Min(0f)]
    private float _alarmIntensity = 8f;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>爆弾を置いてからカウントダウンが始まるまでの時間 (秒)。</summary>
    public float StartDelaySeconds => _startDelaySeconds;

    /// <summary>カウントダウンの秒数。</summary>
    public int CountdownSeconds => _countdownSeconds;

    /// <summary>隔壁が降りきるまでの時間 (秒)。</summary>
    public float CloseSeconds => _closeSeconds;

    /// <summary>一定時間で自動で開くなら true。</summary>
    public bool AutoReleases => _autoReleases;

    /// <summary>閉まってから自動で開くまでの時間 (秒)。</summary>
    public float AutoReleaseSeconds => _autoReleaseSeconds;

    /// <summary>自動で開くときの時間 (秒)。</summary>
    public float OpenSeconds => _openSeconds;

    /// <summary>警告灯が明滅する速さ (回/秒)。</summary>
    public float AlarmBlinkPerSecond => _alarmBlinkPerSecond;

    /// <summary>警告灯の明るさ。</summary>
    public float AlarmIntensity => _alarmIntensity;

    /// <summary>閉まっている間の表示。</summary>
    public string LockedText => _lockedText;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>カウントダウン中の表示を返す。</summary>
    public string GetCountdownText(int remainingSeconds)
    {
        return string.Format(_countdownFormat, remainingSeconds);
    }
}
