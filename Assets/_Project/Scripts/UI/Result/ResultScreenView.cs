using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// SF の作戦報告書風リザルト画面の見た目と演出。クリア（MISSION COMPLETE）と失敗（MISSION FAILED）の両方で使う。
/// Play() を呼ぶと、背景 → 見出しの線 → 見出し → 報告書の文字 → スコアの内訳 → ランクのハンコ → ボタン の順に出す。
/// </summary>
/// <remarks>
/// 内訳は「設置の残り時間 / 脱出の残り時間 / 敵 / サブターゲット / クリアボーナス」を 1 行ずつ出し、
/// 行の点がカウントアップするのと同時に、下の合計スコアにも足していく。
/// サブターゲットは一番大事な点なので、壊せたら金色に光らせ、1 つも壊せなかったら赤くして揺らす。
/// ゲームオーバー中は Time.timeScale が 0 なので、時間はすべて Time.unscaledDeltaTime で数える。
/// 演出中にボタン・クリック・キーを押すと最後まで飛ばす。
/// シーンへの配置は Bomb/UI/Result Screen メニューで自動で行える。
/// </remarks>
[DisallowMultipleComponent]
public class ResultScreenView : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Data")]
    [SerializeField, Tooltip("点数・ランク・演出の調整値")]
    private ResultScreenData _data;

    [Header("Root")]
    [SerializeField, Tooltip("画面全体の表示/非表示とフェードに使う")]
    private CanvasGroup _canvasGroup;

    [SerializeField, Tooltip("揺らす対象（背景以外の中身）")]
    private RectTransform _contentRoot;

    [SerializeField, Tooltip("走査線。上下に流してホログラムっぽく見せる")]
    private RawImage _scanlines;

    [SerializeField, Tooltip("クリア/失敗で色を変える線・枠・文字")]
    private Graphic[] _accentGraphics;

    [Header("Header")]
    [SerializeField] private TMP_Text _headerText;
    [SerializeField] private TMP_Text _logText;
    [SerializeField] private TMP_Text _footerText;

    [Header("Title")]
    [SerializeField] private RectTransform _lineTop;
    [SerializeField] private RectTransform _lineBottom;
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _reasonText;

    [Header("Stats")]
    [SerializeField] private RectTransform _statsPanel;
    [SerializeField] private CanvasGroup _statsGroup;

    [SerializeField, Tooltip("設置フェーズ（爆弾を付けるまで）の残り時間ボーナスの行")]
    private ResultStatRow _plantRow;

    [SerializeField, Tooltip("脱出フェーズ（爆弾を付けてから出口まで）の残り時間ボーナスの行")]
    private ResultStatRow _escapeRow;

    [SerializeField, Tooltip("倒した敵の行")]
    private ResultStatRow _enemyRow;

    [SerializeField, Tooltip("サブターゲットの行。一番大事なので目立たせる")]
    private ResultStatRow _subTargetRow;

    [SerializeField, Tooltip("クリアボーナスの行")]
    private ResultStatRow _clearBonusRow;

    [SerializeField, Tooltip("サブターゲットの行の後ろに敷く帯。壊せたら金色、0 個なら赤にする")]
    private Image _subTargetHighlight;

    [SerializeField, Tooltip("合計スコアの数字")]
    private TMP_Text _scoreValue;

    [Header("Rank")]
    [SerializeField] private RectTransform _rankRoot;
    [SerializeField] private CanvasGroup _rankGroup;
    [SerializeField] private RectTransform _rankStamp;
    [SerializeField] private TMP_Text _rankText;
    [SerializeField] private Image _rankFlash;

    [Header("Buttons")]
    [SerializeField] private CanvasGroup _buttonsGroup;

    [SerializeField, Tooltip("演出が終わったときに最初に選ばれるボタン")]
    private GameObject _firstSelectedButton;

    [Header("Texts")]
    [SerializeField] private string _completeTitle = "MISSION COMPLETE";
    [SerializeField] private string _failedTitle = "MISSION FAILED";
    [SerializeField] private string _completeHeader = "GRENADIER // MISSION REPORT";
    [SerializeField] private string _failedHeader = "GRENADIER // INCIDENT REPORT";
    [SerializeField] private string _completeFooter = "STATUS : TARGET NEUTRALIZED  //  TRANSMISSION END";
    [SerializeField] private string _failedFooter = "STATUS : SIGNAL LOST  //  TRANSMISSION END";

    [Header("Sound")]
    [SerializeField] private SEType _openSE = SEType.ResultOpen;
    [SerializeField] private SEType _countSE = SEType.ResultCount;
    [SerializeField, Tooltip("サブターゲットが光るときと、ランクが A 以上のハンコの音")]
    private SEType _stampSE = SEType.ResultStamp;

    [SerializeField, Tooltip("ランクが B 以下のハンコの音")]
    private SEType _stampLowSE = SEType.ResultStampLow;

    [SerializeField, Tooltip("サブターゲットを 1 つも壊せなかったときのブブー音")]
    private SEType _missSE = SEType.ResultMiss;

    // ==========================================
    // Private Fields
    // ==========================================

    private const float SCANLINE_SCROLL_SPEED = 0.6f;
    private const float SCANLINE_REPEAT = 270f;
    private const float TITLE_START_SCALE = 1.8f;
    private const float RANK_START_SCALE = 3f;
    private const float RANK_START_ANGLE = -25f;
    private const float RANK_END_ANGLE = -8f;
    private const float PANEL_SLIDE_OFFSET = 120f;
    private const float FLASH_SECONDS = 0.35f;
    private const float FLICKER_INTERVAL_SECONDS = 0.05f;
    private const int FLICKER_COUNT = 3;
    private const float GLOW_ALPHA = 0.55f;
    private const float GLOW_OUTER = 0.35f;
    private const float DIMMED_ACCENT_ALPHA = 0.35f;
    private const float EASE_BACK_OVERSHOOT = 1.70158f;
    private const float MISS_SHAKE_WAVES = 5f;
    private const float HIGHLIGHT_ALPHA = 0.18f;
    private const float EMPTY_ROW_ALPHA = 0.4f;
    private const string EMPTY_FORMULA = "---";

    private Vector2 _contentBasePosition;
    private Vector2 _panelBasePosition;
    private Vector2 _subTargetPointsBasePosition;
    private int _shownScore;
    private Texture2D _scanlineTexture;
    private bool _isPlaying;
    private bool _isSkipping;
    private Coroutine _playRoutine;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>演出中なら true。</summary>
    public bool IsPlaying => _isPlaying;

    /// <summary>点数・ランク・演出の調整値。</summary>
    public ResultScreenData Data => _data;

    /// <summary>演出が最後まで終わり、ボタンが押せるようになったら送る。</summary>
    public event Action OnFinished;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (_contentRoot != null)
        {
            _contentBasePosition = _contentRoot.anchoredPosition;
        }

        if (_statsPanel != null)
        {
            _panelBasePosition = _statsPanel.anchoredPosition;
        }

        if (_subTargetRow != null && _subTargetRow.Points != null)
        {
            _subTargetPointsBasePosition = _subTargetRow.Points.rectTransform.anchoredPosition;
        }

        CreateScanlineTexture();
        HideImmediate();
    }

    private void Update()
    {
        ScrollScanlines();

        if (_isPlaying && !_isSkipping && WasSkipPressed())
        {
            _isSkipping = true;
        }
    }

    private void OnDestroy()
    {
        if (_scanlineTexture != null)
        {
            Destroy(_scanlineTexture);
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>リザルト画面の演出を最初から流す。</summary>
    public void Play(ResultScreenInfo info)
    {
        if (_data == null)
        {
            Debug.LogWarning($"[{nameof(ResultScreenView)}] ResultScreenData が未設定のため表示できない。", this);
            return;
        }

        if (_playRoutine != null)
        {
            StopCoroutine(_playRoutine);
        }

        _playRoutine = StartCoroutine(PlayRoutine(info));
    }

    /// <summary>画面を消す（演出も止める）。</summary>
    public void HideImmediate()
    {
        if (_playRoutine != null)
        {
            StopCoroutine(_playRoutine);
            _playRoutine = null;
        }

        _isPlaying = false;
        _isSkipping = false;
        SetGroup(_canvasGroup, 0f, false);
    }

    /// <summary>この戦果で表示されるランクの文字（S / A / B / C）。最高ランクの記録に使う。</summary>
    public string GetRank(ResultScreenInfo info)
    {
        return _data == null ? string.Empty : _data.GetRank(_data.CalculateScore(info).Total, info.IsRankSLocked);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private IEnumerator PlayRoutine(ResultScreenInfo info)
    {
        _isPlaying = true;
        _isSkipping = false;

        ResultScoreBreakdown breakdown = _data.CalculateScore(info);
        string rank = _data.GetRank(breakdown.Total, info.IsRankSLocked);
        Color accent = info.IsCleared ? _data.CompleteColor : _data.FailedColor;

        PrepareForPlay(info, accent);

        // 1. 背景が暗くなる
        SEEvents.PlayOneShot(_openSE);
        yield return TweenRoutine(_data.BackgroundFadeSeconds, t => _canvasGroup.alpha = t);

        // 2. 上の報告書ヘッダーを打ち込み、見出しの線が中央から伸びる
        StartCoroutine(TypeRoutine(_headerText));
        StartCoroutine(TypeRoutine(_logText));
        yield return TweenRoutine(_data.LineExpandSeconds, t =>
        {
            float eased = EaseOutCubic(t);
            SetScaleX(_lineTop, eased);
            SetScaleX(_lineBottom, eased);
        });

        // 3. 見出しがドンと出て、ホログラムっぽくちらつく
        yield return TweenRoutine(_data.TitleInSeconds, t =>
        {
            float eased = EaseOutBack(t);
            _titleText.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(TITLE_START_SCALE, 1f, eased);
            _titleText.alpha = t;
        });
        yield return FlickerRoutine(_titleText);

        if (!info.IsCleared)
        {
            yield return TypeRoutine(_reasonText);
        }

        // 4. 内訳パネルが下から滑り込む
        yield return TweenRoutine(_data.PanelInSeconds, t =>
        {
            float eased = EaseOutCubic(t);
            _statsPanel.anchoredPosition = GetPanelPosition(info) + Vector2.down * (PANEL_SLIDE_OFFSET * (1f - eased));
            _statsGroup.alpha = t;
        });

        // 5. 内訳を 1 行ずつ出し、点を合計スコアに足していく
        yield return RowRoutine(_plantRow, FormatTimeFormula(breakdown.PlantSeconds, _data.PointsPerPlantSecond, info.IsCleared), breakdown.PlantPoints, info.IsCleared);
        yield return RowRoutine(_escapeRow, FormatTimeFormula(breakdown.EscapeSeconds, _data.PointsPerEscapeSecond, info.IsCleared), breakdown.EscapePoints, info.IsCleared);
        yield return RowRoutine(_enemyRow, $"{info.EnemyKills} KILLS  x {FormatNumber(_data.PointsPerEnemy)}", breakdown.EnemyPoints, true);

        // サブターゲットが無いステージ（チュートリアル）では、0 / 0 と出さずに空の行にする
        bool hasSubTarget = info.SubTargetMax > 0;
        string subTargetFormula = hasSubTarget
            ? $"{info.SubTargets} / {info.SubTargetMax}  x {FormatNumber(_data.PointsPerSubTarget)}"
            : EMPTY_FORMULA;
        yield return RowRoutine(_subTargetRow, subTargetFormula, breakdown.SubTargetPoints, hasSubTarget);

        if (hasSubTarget && info.SubTargets <= 0)
        {
            SetHighlightColor(_data.MissColor);
            yield return MissRoutine(_subTargetRow.Points, _subTargetPointsBasePosition);
        }
        else if (info.SubTargets > 0)
        {
            SetHighlightColor(_data.SubTargetColor);
            yield return SubTargetPopRoutine(_subTargetRow.Points);
        }

        yield return RowRoutine(_clearBonusRow, info.IsCleared ? "MISSION CLEAR" : EMPTY_FORMULA, breakdown.ClearBonus, info.IsCleared);

        // 6. ランクのハンコ（クリアのときだけ）
        if (info.IsCleared)
        {
            yield return WaitRoutine(_data.RankPauseSeconds);
            yield return StampRankRoutine(rank);
        }

        // 7. ボタン
        yield return TweenRoutine(_data.ButtonsInSeconds, t => _buttonsGroup.alpha = t);
        FinishPlay();
    }

    /// <summary>演出の前に、文字・色・位置を最初の状態にそろえる。</summary>
    private void PrepareForPlay(ResultScreenInfo info, Color accent)
    {
        SetGroup(_canvasGroup, 0f, false);
        SetGroup(_statsGroup, 0f, false);
        SetGroup(_buttonsGroup, 0f, false);
        SetGroup(_rankGroup, 0f, false);

        _rankRoot.gameObject.SetActive(info.IsCleared);
        _contentRoot.anchoredPosition = _contentBasePosition;
        _statsPanel.anchoredPosition = GetPanelPosition(info);

        ApplyAccentColor(accent);

        _headerText.text = info.IsCleared ? _completeHeader : _failedHeader;
        _logText.text = $"LOG No.{DateTime.Now:MMdd-HHmm}\nUNIT : GRENADIER TEAM A";
        _footerText.text = info.IsCleared ? _completeFooter : _failedFooter;
        _titleText.text = info.IsCleared ? _completeTitle : _failedTitle;
        _reasonText.text = info.IsCleared ? string.Empty : $"CAUSE : {info.Reason}";

        _headerText.maxVisibleCharacters = 0;
        _logText.maxVisibleCharacters = 0;
        _reasonText.maxVisibleCharacters = 0;
        _titleText.alpha = 0f;

        ResetRow(_plantRow);
        ResetRow(_escapeRow);
        ResetRow(_enemyRow);
        ResetRow(_subTargetRow);
        ResetRow(_clearBonusRow);

        if (_subTargetRow != null && _subTargetRow.Points != null)
        {
            _subTargetRow.Points.rectTransform.anchoredPosition = _subTargetPointsBasePosition;
        }

        SetHighlightColor(Color.clear);
        _shownScore = 0;
        _scoreValue.text = FormatNumber(0);

        SetScaleX(_lineTop, 0f);
        SetScaleX(_lineBottom, 0f);

        if (_rankFlash != null)
        {
            SetAlpha(_rankFlash, 0f);
        }

        ApplyGlow(_titleText, accent);
    }

    private void FinishPlay()
    {
        _isPlaying = false;
        _isSkipping = false;
        _playRoutine = null;

        _contentRoot.anchoredPosition = _contentBasePosition;
        SetGroup(_canvasGroup, 1f, true);
        SetGroup(_buttonsGroup, 1f, true);

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(_firstSelectedButton);
        }

        OnFinished?.Invoke();
    }

    /// <summary>
    /// 内訳の 1 行を出す。行がフェードインしてから、行の点を 0 から数え上げ、同じだけ合計スコアにも足していく。
    /// </summary>
    /// <param name="isActive">false なら点が入らない行として薄く出す（失敗したときの残り時間など）。</param>
    private IEnumerator RowRoutine(ResultStatRow row, string formula, int points, bool isActive)
    {
        if (row == null)
        {
            yield break;
        }

        row.Formula.text = formula;
        row.Points.text = FormatPoints(0);

        float targetAlpha = isActive ? 1f : EMPTY_ROW_ALPHA;
        yield return TweenRoutine(_data.RowInSeconds, t => row.Group.alpha = t * targetAlpha);

        if (points > 0)
        {
            int scoreFrom = _shownScore;
            yield return CountUpRoutine(points, value =>
            {
                row.Points.text = FormatPoints(value);
                _scoreValue.text = FormatNumber(scoreFrom + value);
            });
            _shownScore = scoreFrom + points;
        }

        yield return WaitRoutine(_data.StatIntervalSeconds);
    }

    /// <summary>サブターゲットの点を金色に光らせて、ポンとふくらませる。</summary>
    private IEnumerator SubTargetPopRoutine(TMP_Text text)
    {
        RectTransform rect = text.rectTransform;
        text.color = _data.SubTargetColor;
        ApplyGlow(text, _data.SubTargetColor);
        SEEvents.PlayOneShot(_stampSE);

        yield return TweenRoutine(_data.SubTargetPopSeconds, t =>
        {
            rect.localScale = Vector3.one * Mathf.Lerp(_data.SubTargetPopScale, 1f, EaseOutCubic(t));
        });

        rect.localScale = Vector3.one;
    }

    /// <summary>行を最初の状態（透明・0 点・白い文字）に戻す。</summary>
    private static void ResetRow(ResultStatRow row)
    {
        if (row == null)
        {
            return;
        }

        if (row.Group != null)
        {
            row.Group.alpha = 0f;
        }

        if (row.Formula != null)
        {
            row.Formula.text = EMPTY_FORMULA;
        }

        if (row.Points != null)
        {
            row.Points.text = FormatPoints(0);
            row.Points.color = Color.white;
            row.Points.rectTransform.localScale = Vector3.one;
            ClearGlow(row.Points);
        }
    }

    private void SetHighlightColor(Color color)
    {
        if (_subTargetHighlight != null)
        {
            _subTargetHighlight.color = new Color(color.r, color.g, color.b, color.a > 0f ? HIGHLIGHT_ALPHA : 0f);
        }
    }

    private IEnumerator StampRankRoutine(string rank)
    {
        _rankText.text = rank;
        _rankText.color = rank == "S" ? _data.RankSColor : Color.white;
        ApplyGlow(_rankText, _rankText.color);

        yield return TweenRoutine(_data.RankStampSeconds, t =>
        {
            float eased = t * t;
            _rankStamp.localScale = Vector3.one * Mathf.Lerp(RANK_START_SCALE, 1f, eased);
            _rankStamp.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(RANK_START_ANGLE, RANK_END_ANGLE, eased));
            _rankGroup.alpha = t;
        });

        SEEvents.PlayOneShot(IsHighRank(rank) ? _stampSE : _stampLowSE);
        StartCoroutine(FlashRoutine());
        yield return ShakeRoutine();
    }

    /// <summary>A 以上のランクなら true。ハンコの音を切り替えるのに使う。</summary>
    private static bool IsHighRank(string rank)
    {
        return rank == "S" || rank == "A";
    }

    /// <summary>数字を赤くして、ふくらませながら横にブルブル揺らし、ブブー音を鳴らす。</summary>
    private IEnumerator MissRoutine(TMP_Text text, Vector2 basePosition)
    {
        RectTransform rect = text.rectTransform;
        text.color = _data.MissColor;
        ApplyGlow(text, _data.MissColor);
        SEEvents.PlayOneShot(_missSE);

        yield return TweenRoutine(_data.MissShakeSeconds, t =>
        {
            float damping = 1f - t;
            float offsetX = Mathf.Sin(t * Mathf.PI * 2f * MISS_SHAKE_WAVES) * _data.MissShakeStrength * damping;
            rect.anchoredPosition = basePosition + new Vector2(offsetX, 0f);
            rect.localScale = Vector3.one * Mathf.Lerp(_data.MissPopScale, 1f, EaseOutCubic(t));
        });

        rect.anchoredPosition = basePosition;
        rect.localScale = Vector3.one;
    }

    private IEnumerator FlashRoutine()
    {
        if (_rankFlash == null)
        {
            yield break;
        }

        yield return TweenRoutine(FLASH_SECONDS, t => SetAlpha(_rankFlash, 1f - t));
    }

    private IEnumerator ShakeRoutine()
    {
        yield return TweenRoutine(_data.ShakeSeconds, t =>
        {
            float strength = _data.ShakeStrength * (1f - t);
            _contentRoot.anchoredPosition = _contentBasePosition + UnityEngine.Random.insideUnitCircle * strength;
        });

        _contentRoot.anchoredPosition = _contentBasePosition;
    }

    private IEnumerator FlickerRoutine(TMP_Text text)
    {
        for (int i = 0; i < FLICKER_COUNT && !_isSkipping; i++)
        {
            text.alpha = DIMMED_ACCENT_ALPHA;
            yield return WaitRoutine(FLICKER_INTERVAL_SECONDS);
            text.alpha = 1f;
            yield return WaitRoutine(FLICKER_INTERVAL_SECONDS);
        }

        text.alpha = 1f;
    }

    /// <summary>文字を 1 文字ずつ出す。</summary>
    private IEnumerator TypeRoutine(TMP_Text text)
    {
        text.ForceMeshUpdate();
        int total = text.textInfo.characterCount;

        for (int i = 0; i <= total; i++)
        {
            if (_isSkipping)
            {
                break;
            }

            text.maxVisibleCharacters = i;
            yield return WaitRoutine(_data.TypeIntervalSeconds);
        }

        text.maxVisibleCharacters = total;
    }

    /// <summary>0 から目標までカウントアップし、変わるたびに apply に値を渡す。一定間隔で効果音を鳴らす。</summary>
    private IEnumerator CountUpRoutine(int target, Action<int> apply)
    {
        int shown = -1;
        float lastTickTime = float.NegativeInfinity;

        yield return TweenRoutine(_data.CountUpSeconds, t =>
        {
            int value = Mathf.RoundToInt(Mathf.Lerp(0f, target, EaseOutCubic(t)));

            if (value == shown)
            {
                return;
            }

            shown = value;
            apply(value);

            if (Time.unscaledTime - lastTickTime >= _data.CountTickIntervalSeconds)
            {
                lastTickTime = Time.unscaledTime;
                SEEvents.PlayOneShot(_countSE);
            }
        });
    }

    /// <summary>
    /// seconds 秒かけて apply に 0→1 を渡す。飛ばすボタンが押されたら、すぐ 1 を渡して終わる。
    /// </summary>
    private IEnumerator TweenRoutine(float seconds, Action<float> apply)
    {
        float elapsed = 0f;

        while (elapsed < seconds && !_isSkipping)
        {
            apply(Mathf.Clamp01(elapsed / seconds));
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        apply(1f);
    }

    private IEnumerator WaitRoutine(float seconds)
    {
        float elapsed = 0f;

        while (elapsed < seconds && !_isSkipping)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
    }

    private Vector2 GetPanelPosition(ResultScreenInfo info)
    {
        // 失敗のときはランク枠を出さないので、戦果パネルを真ん中に寄せる
        return info.IsCleared ? _panelBasePosition : new Vector2(0f, _panelBasePosition.y);
    }

    private void ApplyAccentColor(Color accent)
    {
        if (_accentGraphics == null)
        {
            return;
        }

        foreach (Graphic graphic in _accentGraphics)
        {
            if (graphic == null)
            {
                continue;
            }

            // 元の透明度は残して、色だけ差し替える
            graphic.color = new Color(accent.r, accent.g, accent.b, graphic.color.a);
        }
    }

    /// <summary>TextMeshPro の Glow を使って文字を光らせる。対応していないシェーダーなら何も起きない。</summary>
    private static void ApplyGlow(TMP_Text text, Color color)
    {
        if (text == null)
        {
            return;
        }

        Material material = text.fontMaterial;

        if (!material.HasProperty(ShaderUtilities.ID_GlowColor))
        {
            return;
        }

        material.EnableKeyword(ShaderUtilities.Keyword_Glow);
        material.SetColor(ShaderUtilities.ID_GlowColor, new Color(color.r, color.g, color.b, GLOW_ALPHA));
        material.SetFloat(ShaderUtilities.ID_GlowOuter, GLOW_OUTER);
        text.UpdateMeshPadding();
    }

    /// <summary>ApplyGlow で付けた光を消す。</summary>
    private static void ClearGlow(TMP_Text text)
    {
        if (text == null)
        {
            return;
        }

        text.fontMaterial.DisableKeyword(ShaderUtilities.Keyword_Glow);
        text.UpdateMeshPadding();
    }

    private void CreateScanlineTexture()
    {
        if (_scanlines == null)
        {
            return;
        }

        // 4 ピクセルのうち 1 本だけ明るい線。繰り返して画面全体の走査線にする
        _scanlineTexture = new Texture2D(1, 4, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point,
        };
        _scanlineTexture.SetPixels(new[] { Color.clear, Color.clear, Color.white, Color.clear });
        _scanlineTexture.Apply();

        _scanlines.texture = _scanlineTexture;
        _scanlines.uvRect = new Rect(0f, 0f, 1f, SCANLINE_REPEAT);
    }

    private void ScrollScanlines()
    {
        if (_scanlines == null || _canvasGroup == null || _canvasGroup.alpha <= 0f)
        {
            return;
        }

        Rect rect = _scanlines.uvRect;
        rect.y = Mathf.Repeat(rect.y + SCANLINE_SCROLL_SPEED * Time.unscaledDeltaTime, 1f);
        _scanlines.uvRect = rect;
    }

    private static bool WasSkipPressed()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
        {
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        return Gamepad.current != null
            && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame);
    }

    private static void SetGroup(CanvasGroup group, float alpha, bool isInteractable)
    {
        if (group == null)
        {
            return;
        }

        group.alpha = alpha;
        group.interactable = isInteractable;
        group.blocksRaycasts = isInteractable;
    }

    private static void SetScaleX(RectTransform target, float scaleX)
    {
        if (target != null)
        {
            target.localScale = new Vector3(scaleX, 1f, 1f);
        }
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    private static string FormatNumber(int value)
    {
        return value.ToString("N0");
    }

    private static string FormatPoints(int value)
    {
        return $"+{value:N0}";
    }

    private static string FormatTime(int totalSeconds)
    {
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    /// <summary>「TIME LEFT 01:23  x 20」の形にする。点が入らないときは「---」。</summary>
    private static string FormatTimeFormula(int seconds, int pointsPerSecond, bool isActive)
    {
        return isActive ? $"TIME LEFT {FormatTime(seconds)}  x {pointsPerSecond:N0}" : EMPTY_FORMULA;
    }

    private static float EaseOutCubic(float t)
    {
        float inverse = 1f - t;
        return 1f - inverse * inverse * inverse;
    }

    private static float EaseOutBack(float t)
    {
        float shifted = t - 1f;
        return 1f + (EASE_BACK_OVERSHOOT + 1f) * shifted * shifted * shifted
            + EASE_BACK_OVERSHOOT * shifted * shifted;
    }

    // ==========================================
    // Nested Types
    // ==========================================

    /// <summary>内訳の 1 行（ラベルは固定なので持たず、式と点だけ書き換える）。</summary>
    [Serializable]
    private class ResultStatRow
    {
        [Tooltip("行ごとフェードさせる")]
        public CanvasGroup Group;

        [Tooltip("「TIME LEFT 01:23  x 20」のような式")]
        public TMP_Text Formula;

        [Tooltip("「+1,660」のような、この行の点")]
        public TMP_Text Points;
    }
}
