using System;
using UnityEngine;

/// <summary>ゲーム中に点が入る行動の種類。</summary>
public enum ScoreKind
{
    Enemy,
    SubTarget,
}

/// <summary>
/// ゲーム中に点が入ったことを知らせる窓口。左上のスコア通知（ScoreFeedUI）が聞いている。
/// 敵を倒したとき（EnemyKillCounter）とサブターゲットに爆弾を付けたとき（ResultUI）に Raise() を呼ぶ。
/// </summary>
/// <remarks>
/// 点数そのものはここでは決めない。点数はリザルトと同じ ResultScreenData の値を ScoreFeedUI が読む。
/// static なのでシーンに置く必要はない。
/// </remarks>
public static class ScoreEvents
{
    // ==========================================
    // Events
    // ==========================================

    /// <summary>点が入る行動をしたときに呼ばれる。</summary>
    public static event Action<ScoreKind> OnScored;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>点が入ったことを知らせる。</summary>
    public static void Raise(ScoreKind kind)
    {
        OnScored?.Invoke(kind);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>Domain Reload を切っていても、前回の再生の登録が残らないよう空にする。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        OnScored = null;
    }
}
