/// <summary>
/// リザルト画面のスコアの内訳。ResultScreenData.CalculateScore が作り、ResultScreenView が 1 行ずつ出す。
/// </summary>
public struct ResultScoreBreakdown
{
    /// <summary>設置フェーズの残り秒（切り捨て）。</summary>
    public int PlantSeconds;

    /// <summary>設置フェーズの残り時間ボーナス。</summary>
    public int PlantPoints;

    /// <summary>脱出フェーズの残り秒（切り捨て）。</summary>
    public int EscapeSeconds;

    /// <summary>脱出フェーズの残り時間ボーナス。</summary>
    public int EscapePoints;

    /// <summary>敵を倒した点。</summary>
    public int EnemyPoints;

    /// <summary>サブターゲットを壊した点。</summary>
    public int SubTargetPoints;

    /// <summary>クリアボーナス。失敗なら 0。</summary>
    public int ClearBonus;

    /// <summary>合計スコア。</summary>
    public int Total => PlantPoints + EscapePoints + EnemyPoints + SubTargetPoints + ClearBonus;
}
