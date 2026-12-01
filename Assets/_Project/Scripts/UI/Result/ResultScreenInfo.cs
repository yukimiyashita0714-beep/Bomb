/// <summary>
/// リザルト画面に出す戦果をまとめたもの。ResultUI（クリア）と GameOverUI（失敗）が作って ResultScreenView に渡す。
/// </summary>
public struct ResultScreenInfo
{
    /// <summary>クリアなら true、失敗なら false。</summary>
    public bool IsCleared;

    /// <summary>失敗した理由（DOWN! / TIME UP! など）。クリアなら空でよい。</summary>
    public string Reason;

    /// <summary>壊したブロックの数。</summary>
    public int DestroyedBlocks;

    /// <summary>爆弾を付けたサブターゲットの数。</summary>
    public int SubTargets;

    /// <summary>シーンにあるサブターゲットの数。</summary>
    public int SubTargetMax;

    /// <summary>始まってからかかった時間（秒）。</summary>
    public float ElapsedSeconds;

    /// <summary>メインに爆弾を付けたときに残っていた制限時間（秒）。スコアに使う。</summary>
    public float RemainingSeconds;
}
