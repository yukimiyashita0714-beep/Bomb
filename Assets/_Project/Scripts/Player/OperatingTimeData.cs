using UnityEngine;

/// <summary>爆弾を付けたあとの稼働時間の扱い。Bomb/Operating Time/Escape メニューで切り替える。</summary>
public enum OperatingTimeEscapeRule
{
    /// <summary>稼働時間は爆弾へ移り、固定の脱出タイマー（予備電源）で逃げる。</summary>
    SeparateTimer,

    /// <summary>付けた瞬間の稼働時間の残りを、そのまま脱出の残りとして使い続ける。</summary>
    ContinueOperatingTime,
}

/// <summary>稼働時間（HP と制限時間の合体）の設定。値を持つだけで計算はしない。</summary>
[CreateAssetMenu(fileName = "SO_OperatingTimeData", menuName = "Bomb/Operating Time Data")]
public class OperatingTimeData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("爆弾を付けたあとの扱い")]
    private OperatingTimeEscapeRule _escapeRule = OperatingTimeEscapeRule.SeparateTimer;

    [SerializeField, Min(0f), Tooltip("ダメージ 1 で減る秒数。回復量 1 で増える秒数も同じ。4 なら最大 HP 45・制限時間 180 秒と同じ割合")]
    private float _secondsPerDamage = 4f;

    [SerializeField, Min(0f), Tooltip("脱出タイマーを別にするとき、脱出中のダメージ 1 で減る秒数（回復も同じ）。0 なら増減しない")]
    private float _escapeSecondsPerDamage = 1f;

    // ==========================================
    // Private Fields
    // ==========================================

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>爆弾を付けたあとの扱い。</summary>
    public OperatingTimeEscapeRule EscapeRule => _escapeRule;

    /// <summary>ダメージ 1（回復量 1）あたりの秒数。</summary>
    public float SecondsPerDamage => _secondsPerDamage;

    /// <summary>脱出タイマーを別にするときの、脱出中のダメージ 1（回復量 1）あたりの秒数。</summary>
    public float EscapeSecondsPerDamage => _escapeSecondsPerDamage;

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>脱出ルールを書きかえる。エディタのメニューから呼ぶ。</summary>
    public void SetEscapeRule(OperatingTimeEscapeRule rule)
    {
        _escapeRule = rule;
    }

    // ==========================================
    // Private Methods
    // ==========================================
}
