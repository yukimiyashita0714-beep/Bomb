using UnityEngine;

/// <summary>
/// ステージごとの最高ランクと最速時間を覚えておく。値は PlayerPrefs に保存し、次に起動しても残る。
/// クリアしたとき (ResultUI) に SaveClear() を呼び、ステージ選択 (StageSelectView) が読む。
/// </summary>
/// <remarks>
/// static なのでシーンに置く必要はない。画面の部品には持たせず、表示が無くても記録だけは残るようにしてある。
/// </remarks>
public static class StageRecord
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string BEST_RANK_PREF_KEY_PREFIX = "Bomb.BestRank.";
    private const string BEST_SECONDS_PREF_KEY_PREFIX = "Bomb.BestSeconds.";

    /// <summary>良いランクほど後ろに並べる。</summary>
    private const string RANK_ORDER = "CBAS";

    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>そのステージの最高ランク (S / A / B / C)。まだクリアしていなければ空。</summary>
    public static string GetBestRank(string sceneName)
    {
        return PlayerPrefs.GetString(BEST_RANK_PREF_KEY_PREFIX + sceneName, string.Empty);
    }

    /// <summary>そのステージの最速時間 (秒)。記録が無ければ 0。</summary>
    public static float GetBestSeconds(string sceneName)
    {
        return PlayerPrefs.GetFloat(BEST_SECONDS_PREF_KEY_PREFIX + sceneName, 0f);
    }

    /// <summary>そのステージをクリアしたことがあれば true。</summary>
    public static bool IsCleared(string sceneName)
    {
        return !string.IsNullOrEmpty(GetBestRank(sceneName));
    }

    /// <summary>クリアしたときの結果を渡す。ランクと時間は別々に、今までの記録より良い方だけを保存する。</summary>
    public static void SaveClear(string sceneName, string rank, float seconds)
    {
        if (!string.IsNullOrEmpty(rank) && GetOrder(rank) > GetOrder(GetBestRank(sceneName)))
        {
            PlayerPrefs.SetString(BEST_RANK_PREF_KEY_PREFIX + sceneName, rank);
        }

        float bestSeconds = GetBestSeconds(sceneName);

        if (seconds > 0f && seconds < float.MaxValue && (bestSeconds <= 0f || seconds < bestSeconds))
        {
            PlayerPrefs.SetFloat(BEST_SECONDS_PREF_KEY_PREFIX + sceneName, seconds);
        }

        PlayerPrefs.Save();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>ランクの良さ。記録が無いときは -1。</summary>
    private static int GetOrder(string rank)
    {
        return string.IsNullOrEmpty(rank) ? -1 : RANK_ORDER.IndexOf(rank, System.StringComparison.Ordinal);
    }
}
