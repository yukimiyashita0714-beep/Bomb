/// <summary>
/// リザルト画面に出す戦果をまとめたもの。ResultUI（クリア）と GameOverUI（失敗）が作って ResultScreenView に渡す。
/// </summary>
public struct ResultScreenInfo
{
    /// <summary>クリアなら true、失敗なら false。</summary>
    public bool IsCleared;

    /// <summary>失敗した理由（DOWN! / TIME UP! など）。クリアなら空でよい。</summary>
    public string Reason;

    /// <summary>倒した敵の数。</summary>
    public int EnemyKills;

    /// <summary>爆弾を付けたサブターゲットの数。</summary>
    public int SubTargets;

    /// <summary>シーンにあるサブターゲットの数。</summary>
    public int SubTargetMax;

    /// <summary>設置フェーズ（メインに爆弾を付けるまで）の残り時間（秒）。失敗なら 0 でよい。</summary>
    public float PlantRemainingSeconds;

    /// <summary>脱出フェーズ（爆弾を付けてから出口に着くまで）の残り時間（秒）。失敗なら 0 でよい。</summary>
    public float EscapeRemainingSeconds;

    /// <summary>S ランクの条件を満たしていないなら true。点数が足りていても S にしない。条件の無いシーンでは false のままでよい。</summary>
    public bool IsRankSLocked;
}
