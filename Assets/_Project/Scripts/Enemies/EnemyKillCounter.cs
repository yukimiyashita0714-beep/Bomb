using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 今のプレイで敵を何体倒したかを数える。リザルト画面の ENEMIES に使う。
/// EnemyHealth が倒れるたびに Add() を呼ぶ。シーンを読み込み直すと 0 に戻る。
/// </summary>
/// <remarks>
/// 復活した敵をもう一度倒した場合も 1 体として数える。
/// シーンに置く必要はない（static なので、どこからでも読める）。
/// </remarks>
public static class EnemyKillCounter
{
    // ==========================================
    // Private Fields
    // ==========================================

    private static int _count;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>このシーンで倒した敵の数。</summary>
    public static int Count => _count;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>倒した数を 1 増やす。</summary>
    public static void Add()
    {
        _count++;
        ScoreEvents.Raise(ScoreKind.Enemy);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>
    /// 再生を始めたときに一度だけ呼ばれる。
    /// Domain Reload を切っていても前回の数が残らないように 0 に戻し、シーンを読み込むたびにも 0 に戻す。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        _count = 0;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 追加読み込み（Additive）では今のプレイが続くので数を残す
        if (mode == LoadSceneMode.Single)
        {
            _count = 0;
        }
    }
}
