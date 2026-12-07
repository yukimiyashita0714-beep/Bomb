using UnityEngine;

/// <summary>
/// 左上のスコア通知（ScoreFeedUI）の調整値。
/// 何件までためるか、何秒で消えるか、色や文字をここで変える。
/// </summary>
[CreateAssetMenu(fileName = "SO_ScoreFeedData", menuName = "Bomb/UI/Score Feed Data")]
public class ScoreFeedData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Count & Time")]
    [SerializeField, Min(1), Tooltip("一度に出しておく通知の数。これより多くなったら一番古い（一番下の）ものから消す")]
    private int _maxCount = 4;

    [SerializeField, Min(0.1f), Tooltip("通知が出てから消え始めるまでの秒数")]
    private float _lifeSeconds = 3f;

    [SerializeField, Min(0.01f), Tooltip("消えるときのフェードの秒数")]
    private float _fadeOutSeconds = 0.3f;

    [SerializeField, Min(0.01f), Tooltip("あふれて押し出されたときのフェードの秒数。ふつうより早く消す")]
    private float _pushOutSeconds = 0.12f;

    [Header("Motion")]
    [SerializeField, Min(0.01f), Tooltip("左からすべり込んでくる秒数")]
    private float _slideInSeconds = 0.18f;

    [SerializeField, Min(0f), Tooltip("すべり込みを始める位置（左にどれだけずらすか）")]
    private float _slideInDistance = 80f;

    [SerializeField, Min(1f), Tooltip("新しい通知が来て下に押し出されるときの動きの速さ。大きいほどすぐ動く")]
    private float _moveSharpness = 18f;

    [SerializeField, Min(0f), Tooltip("通知どうしのすき間")]
    private float _spacing = 6f;

    [Header("Enemy")]
    [SerializeField, Tooltip("敵を倒したときの文字")]
    private string _enemyLabel = "ENEMY DOWN";

    [SerializeField, Tooltip("敵を倒したときの色（枠と点数）")]
    private Color _enemyColor = new Color(0.25f, 0.9f, 1f, 1f);

    [Header("Sub Target")]
    [SerializeField, Tooltip("サブターゲットに爆弾を付けたときの文字")]
    private string _subTargetLabel = "SUB TARGET";

    [SerializeField, Tooltip("サブターゲットの色。リザルトのサブターゲット行と同じ金色")]
    private Color _subTargetColor = new Color(1f, 0.85f, 0.3f, 1f);

    [SerializeField, Min(1f), Tooltip("サブターゲットの通知が出た瞬間にふくらむ大きさ")]
    private float _subTargetPopScale = 1.25f;

    [SerializeField, Min(0.01f), Tooltip("ふくらんでから元の大きさに戻るまでの秒数")]
    private float _subTargetPopSeconds = 0.25f;

    [Header("Score")]
    [SerializeField, Tooltip("今のスコアの前に出す文字")]
    private string _scoreLabel = "SCORE";

    [SerializeField, Min(0.01f), Tooltip("点が入ったとき、スコアの数字が増えきるまでの秒数")]
    private float _scoreCountUpSeconds = 0.4f;

    [SerializeField, Min(1f), Tooltip("点が入った瞬間にスコアの数字がふくらむ大きさ")]
    private float _scorePulseScale = 1.15f;

    [SerializeField, Min(0.01f), Tooltip("ふくらんでから元の大きさに戻るまでの秒数")]
    private float _scorePulseSeconds = 0.25f;

    [Header("Fallback Points")]
    [SerializeField, Min(0), Tooltip("ResultScreenData が見つからないときの敵 1 体の点")]
    private int _fallbackEnemyPoints = 300;

    [SerializeField, Min(0), Tooltip("ResultScreenData が見つからないときのサブターゲット 1 個の点")]
    private int _fallbackSubTargetPoints = 3000;

    // ==========================================
    // Properties
    // ==========================================

    public int MaxCount => _maxCount;
    public float LifeSeconds => _lifeSeconds;
    public float FadeOutSeconds => _fadeOutSeconds;
    public float PushOutSeconds => _pushOutSeconds;
    public float SlideInSeconds => _slideInSeconds;
    public float SlideInDistance => _slideInDistance;
    public float MoveSharpness => _moveSharpness;
    public float Spacing => _spacing;
    public string EnemyLabel => _enemyLabel;
    public Color EnemyColor => _enemyColor;
    public string SubTargetLabel => _subTargetLabel;
    public Color SubTargetColor => _subTargetColor;
    public float SubTargetPopScale => _subTargetPopScale;
    public float SubTargetPopSeconds => _subTargetPopSeconds;
    public string ScoreLabel => _scoreLabel;
    public float ScoreCountUpSeconds => _scoreCountUpSeconds;
    public float ScorePulseScale => _scorePulseScale;
    public float ScorePulseSeconds => _scorePulseSeconds;
    public int FallbackEnemyPoints => _fallbackEnemyPoints;
    public int FallbackSubTargetPoints => _fallbackSubTargetPoints;
}
