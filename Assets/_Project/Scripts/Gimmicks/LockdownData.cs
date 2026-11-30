using UnityEngine;

/// <summary>
/// 閉じ込めの罠 (<see cref="LockdownZone"/>) の調整値。
/// 逃げるフェーズに範囲へ入ると、まわりに硬い壁がせり上がって閉じ込める。
/// </summary>
[CreateAssetMenu(fileName = "SO_LockdownData", menuName = "Bomb/Gimmicks/Lockdown Data")]
public class LockdownData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Activation")]
    [SerializeField, Tooltip("オンなら、メインに爆弾を置いたあと (逃げるフェーズ) だけ作動する。オフなら最初から作動する")]
    private bool _activeOnlyAfterPlant = true;

    [SerializeField, Tooltip("オンなら1回だけ作動する。オフなら、開いたあとにまた入ると作動する")]
    private bool _triggersOnce = true;

    [SerializeField, Tooltip("範囲に入ってから、壁がせり上がり始めるまでの時間 (秒)。0 ならすぐ")]
    [Min(0f)]
    private float _triggerDelaySeconds = 0.15f;

    [SerializeField, Tooltip("壁がせり上がりきるまでの時間 (秒)")]
    [Min(0.05f)]
    private float _riseSeconds = 0.4f;

    [Header("Anti Softlock")]
    [SerializeField, Tooltip("オンなら、閉じ込めてから一定時間たつと壁が下がる (グレネードが無くて出られなくなるのを防ぐ)")]
    private bool _autoReleases = true;

    [SerializeField, Tooltip("閉じ込めてから自動で壁が下がるまでの時間 (秒)")]
    [Min(1f)]
    private float _autoReleaseSeconds = 20f;

    [SerializeField, Tooltip("自動で下がるときに下がりきるまでの時間 (秒)")]
    [Min(0.05f)]
    private float _lowerSeconds = 1f;

    [Header("Alarm")]
    [SerializeField, Tooltip("警告灯が明滅する速さ (回/秒)")]
    [Min(0.1f)]
    private float _alarmBlinkPerSecond = 2.5f;

    [SerializeField, Tooltip("警告灯の明るさ")]
    [Min(0f)]
    private float _alarmIntensity = 10f;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>逃げるフェーズだけ作動するなら true。</summary>
    public bool ActiveOnlyAfterPlant => _activeOnlyAfterPlant;

    /// <summary>1回だけ作動するなら true。</summary>
    public bool TriggersOnce => _triggersOnce;

    /// <summary>範囲に入ってからせり上がり始めるまでの時間 (秒)。</summary>
    public float TriggerDelaySeconds => _triggerDelaySeconds;

    /// <summary>せり上がりきるまでの時間 (秒)。</summary>
    public float RiseSeconds => _riseSeconds;

    /// <summary>一定時間で自動で壁が下がるなら true。</summary>
    public bool AutoReleases => _autoReleases;

    /// <summary>自動で壁が下がるまでの時間 (秒)。</summary>
    public float AutoReleaseSeconds => _autoReleaseSeconds;

    /// <summary>下がりきるまでの時間 (秒)。</summary>
    public float LowerSeconds => _lowerSeconds;

    /// <summary>警告灯が明滅する速さ (回/秒)。</summary>
    public float AlarmBlinkPerSecond => _alarmBlinkPerSecond;

    /// <summary>警告灯の明るさ。</summary>
    public float AlarmIntensity => _alarmIntensity;
}
