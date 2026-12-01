using UnityEngine;

/// <summary>
/// リザルト画面（MISSION COMPLETE / MISSION FAILED）の点数・ランク・演出の調整値。
/// SO_ResultScreenData として 1 つ作り、ResultScreenView に渡す。
/// </summary>
/// <remarks>
/// 合計スコア = 破壊ブロック数 × 1 個の点 + サブターゲット数 × 1 個の点 + 残り時間 × 1 秒の点 + クリアボーナス。
/// 失敗したときは残り時間とクリアボーナスを足さない。
/// </remarks>
[CreateAssetMenu(fileName = "SO_ResultScreenData", menuName = "Bomb/ResultScreenData")]
public class ResultScreenData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Score")]
    [SerializeField, Min(0), Tooltip("ブロック 1 個を壊したときの点")]
    private int _pointsPerBlock = 10;

    [SerializeField, Min(0), Tooltip("サブターゲット 1 個を壊したときの点")]
    private int _pointsPerSubTarget = 1000;

    [SerializeField, Min(0), Tooltip("クリア時、残り時間 1 秒ごとの点")]
    private int _pointsPerRemainingSecond = 20;

    [SerializeField, Min(0), Tooltip("クリアしたときだけ足す点")]
    private int _clearBonus = 3000;

    [Header("Rank (この点以上でそのランク。どれにも届かなければ C)")]
    [SerializeField, Min(0), Tooltip("S ランクに必要な合計スコア")]
    private int _rankSScore = 10000;

    [SerializeField, Min(0), Tooltip("A ランクに必要な合計スコア")]
    private int _rankAScore = 7000;

    [SerializeField, Min(0), Tooltip("B ランクに必要な合計スコア")]
    private int _rankBScore = 4000;

    [Header("Timing (秒。すべて実時間)")]
    [SerializeField, Range(0f, 10f), Tooltip("メインの爆発で物が飛び終わってから、リザルトを出すまでの待ち時間")]
    private float _delayAfterExplosionSeconds = 1.5f;

    [SerializeField, Range(1f, 30f), Tooltip("爆発の終わりが届かなかったときでも、脱出からこの秒数でリザルトを出す")]
    private float _maxWaitAfterEscapeSeconds = 10f;

    [SerializeField, Range(0.05f, 2f), Tooltip("背景が暗くなるまでの時間")]
    private float _backgroundFadeSeconds = 0.35f;

    [SerializeField, Range(0.05f, 2f), Tooltip("見出しの上下の線が伸びきるまでの時間")]
    private float _lineExpandSeconds = 0.3f;

    [SerializeField, Range(0.05f, 2f), Tooltip("見出し（MISSION COMPLETE など）がドンと出るまでの時間")]
    private float _titleInSeconds = 0.35f;

    [SerializeField, Range(0.005f, 0.2f), Tooltip("報告書の文字を 1 文字出すごとの時間")]
    private float _typeIntervalSeconds = 0.025f;

    [SerializeField, Range(0.05f, 2f), Tooltip("戦果パネルが滑り込むまでの時間")]
    private float _panelInSeconds = 0.3f;

    [SerializeField, Range(0.1f, 3f), Tooltip("数字 1 つをカウントアップする時間")]
    private float _countUpSeconds = 0.6f;

    [SerializeField, Range(0f, 1f), Tooltip("数字と数字のあいだの間")]
    private float _statIntervalSeconds = 0.12f;

    [SerializeField, Range(0.02f, 0.3f), Tooltip("カウントアップ中に効果音を鳴らす間隔")]
    private float _countTickIntervalSeconds = 0.06f;

    [SerializeField, Range(0f, 2f), Tooltip("ランクのハンコを押す前のタメ")]
    private float _rankPauseSeconds = 0.4f;

    [SerializeField, Range(0.05f, 1f), Tooltip("ランクのハンコが落ちてくる時間")]
    private float _rankStampSeconds = 0.18f;

    [SerializeField, Range(0.05f, 1f), Tooltip("ボタンが出てくるまでの時間")]
    private float _buttonsInSeconds = 0.3f;

    [Header("Shake")]
    [SerializeField, Range(0f, 1f), Tooltip("ハンコを押したときに画面が揺れる時間")]
    private float _shakeSeconds = 0.3f;

    [SerializeField, Range(0f, 60f), Tooltip("揺れの大きさ（UI のピクセル）")]
    private float _shakeStrength = 18f;

    [Header("Miss (サブターゲットを 1 つも壊せなかったとき)")]
    [SerializeField, Range(0f, 2f), Tooltip("0 / N の数字を赤くしてブルブル揺らす時間")]
    private float _missShakeSeconds = 0.45f;

    [SerializeField, Range(0f, 60f), Tooltip("0 / N の数字を横に揺らす大きさ（UI のピクセル）")]
    private float _missShakeStrength = 16f;

    [SerializeField, Range(1f, 3f), Tooltip("0 / N の数字が一瞬ふくらむ大きさ")]
    private float _missPopScale = 1.3f;

    [Header("Colors")]
    [SerializeField, Tooltip("クリアのときのホログラムの色")]
    private Color _completeColor = new Color(0.25f, 0.9f, 1f, 1f);

    [SerializeField, Tooltip("失敗のときのホログラムの色")]
    private Color _failedColor = new Color(1f, 0.25f, 0.3f, 1f);

    [SerializeField, Tooltip("サブターゲットを 1 つも壊せなかったときの数字の色")]
    private Color _missColor = new Color(1f, 0.2f, 0.25f, 1f);

    [SerializeField, Tooltip("S ランクの文字の色")]
    private Color _rankSColor = new Color(1f, 0.85f, 0.3f, 1f);

    // ==========================================
    // Properties
    // ==========================================

    public float DelayAfterExplosionSeconds => _delayAfterExplosionSeconds;
    public float MaxWaitAfterEscapeSeconds => _maxWaitAfterEscapeSeconds;
    public float BackgroundFadeSeconds => _backgroundFadeSeconds;
    public float LineExpandSeconds => _lineExpandSeconds;
    public float TitleInSeconds => _titleInSeconds;
    public float TypeIntervalSeconds => _typeIntervalSeconds;
    public float PanelInSeconds => _panelInSeconds;
    public float CountUpSeconds => _countUpSeconds;
    public float StatIntervalSeconds => _statIntervalSeconds;
    public float CountTickIntervalSeconds => _countTickIntervalSeconds;
    public float RankPauseSeconds => _rankPauseSeconds;
    public float RankStampSeconds => _rankStampSeconds;
    public float ButtonsInSeconds => _buttonsInSeconds;
    public float ShakeSeconds => _shakeSeconds;
    public float ShakeStrength => _shakeStrength;
    public Color CompleteColor => _completeColor;
    public Color FailedColor => _failedColor;
    public Color RankSColor => _rankSColor;
    public float MissShakeSeconds => _missShakeSeconds;
    public float MissShakeStrength => _missShakeStrength;
    public float MissPopScale => _missPopScale;
    public Color MissColor => _missColor;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>戦果から合計スコアを出す。失敗なら残り時間とクリアボーナスは足さない。</summary>
    public int CalculateScore(int destroyedBlocks, int subTargets, float remainingSeconds, bool isCleared)
    {
        int score = Mathf.Max(0, destroyedBlocks) * _pointsPerBlock
            + Mathf.Max(0, subTargets) * _pointsPerSubTarget;

        if (isCleared)
        {
            score += Mathf.FloorToInt(Mathf.Max(0f, remainingSeconds)) * _pointsPerRemainingSecond;
            score += _clearBonus;
        }

        return score;
    }

    /// <summary>合計スコアからランクの文字（S / A / B / C）を出す。</summary>
    public string GetRank(int score)
    {
        if (score >= _rankSScore)
        {
            return "S";
        }

        if (score >= _rankAScore)
        {
            return "A";
        }

        if (score >= _rankBScore)
        {
            return "B";
        }

        return "C";
    }
}
