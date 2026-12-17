using Bomb.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 脱出フェーズで残り 10 秒になったら、タイマーの数字を赤く点滅させて 1 秒ごとにドクンと大きくし、
/// 画面のふちを赤く点滅させる。爆発したら (出口で起爆しても時間切れでも) 元に戻す。
/// </summary>
/// <remarks>
/// Bomb/UI/Escape 10s Warning で置かれる。GameTimer の OnBombTenSecond を合図に始まる。
/// 数字の色は TimerUI が毎フレーム決めるので、その後 (LateUpdate) で上書きする。
/// </remarks>
public class EscapeCountdownWarningUI : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("References")]
    [SerializeField, Tooltip("残り時間を読むタイマー。空ならシーンから探す")]
    private GameTimer _gameTimer;

    [SerializeField, Tooltip("爆発の合図。空ならシーンから探す")]
    private BombEvent _bombEvent;

    [SerializeField, Tooltip("点滅・拡大させるタイマーの数字")]
    private TMP_Text _numberText;

    [SerializeField, Tooltip("画面のふちを赤くする全画面の Image。Sprite が空なら、ふちが濃いグラデーションを自動で作る")]
    private Image _edgeImage;

    [Header("Number (数字の点滅と拡大)")]
    [SerializeField, Tooltip("点滅の明るいときの色")]
    private Color _flashColor = new Color(1f, 0.25f, 0.3f, 1f);

    [SerializeField, Range(0f, 1f), Tooltip("点滅の暗いときの透明度")]
    private float _dimAlpha = 0.35f;

    [SerializeField, Min(1f), Tooltip("ドクンと大きくなったときの倍率")]
    private float _pulseScale = 1.3f;

    [SerializeField, Range(0.05f, 1f), Tooltip("大きくなってから元に戻るまでの秒数")]
    private float _pulseDuration = 0.35f;

    [Header("Edge (画面のふちの点滅)")]
    [SerializeField, Tooltip("ふちの色")]
    private Color _edgeColor = new Color(1f, 0.1f, 0.15f, 1f);

    [SerializeField, Range(0f, 1f), Tooltip("ふちが一番濃いときの透明度")]
    private float _edgeMaxAlpha = 0.6f;

    [SerializeField, Range(0f, 1f), Tooltip("ふちが一番薄いときの透明度")]
    private float _edgeMinAlpha = 0.1f;

    [SerializeField, Range(0f, 0.95f), Tooltip("画面の中心からどこまで色を付けないか (0 だと全体、大きいほどふちだけ)")]
    private float _edgeInner = 0.55f;

    [Header("Sound")]
    [SerializeField, Tooltip("残り 10 秒になった瞬間に 1 回鳴らす音。None なら鳴らさない")]
    private SEType _startSe = SEType.None;

    [SerializeField, Tooltip("1 秒ごとに鳴らす音。None なら鳴らさない")]
    private SEType _tickSe = SEType.None;

    // ==========================================
    // Private Fields
    // ==========================================

    private const int EDGE_TEXTURE_SIZE = 128;

    /// <summary>警告を出す残り秒数。GameTimer の OnBombTenSecond と同じ 10 秒。</summary>
    private const float WARNING_SECONDS = 10f;

    private bool _isWarning;
    private int _lastWholeSecond;
    private Vector3 _baseNumberScale = Vector3.one;
    private Color _baseNumberColor = Color.white;
    private Texture2D _edgeTexture;
    private Sprite _edgeSprite;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (_gameTimer == null)
        {
            _gameTimer = GameTimer.FindOrCreate();
        }

        if (_bombEvent == null)
        {
            _bombEvent = FindFirstObjectByType<BombEvent>();
        }

        PrepareEdgeImage();
        SetEdgeVisible(false);
    }

    private void OnEnable()
    {
        SubscribeTimer();

        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion += StopWarning;
        }
    }

    private void Start()
    {
        if (_gameTimer == null)
        {
            _gameTimer = GameTimer.FindOrCreate();
            SubscribeTimer();
        }
    }

    private void OnDisable()
    {
        if (_gameTimer != null)
        {
            _gameTimer.OnBombTenSecond -= StartWarning;
        }

        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion -= StopWarning;
        }

        StopWarning();
    }

    private void OnDestroy()
    {
        if (_edgeSprite != null)
        {
            Destroy(_edgeSprite);
        }

        if (_edgeTexture != null)
        {
            Destroy(_edgeTexture);
        }
    }

    private void LateUpdate()
    {
        if (!_isWarning || _gameTimer == null)
        {
            return;
        }

        float remaining = _gameTimer.EscapeRemainingSeconds;

        // 稼働時間モードでは回復で 10 秒を超えることがある。そのときは警告をやめ、次に 10 秒を切ったらまた始める
        if (remaining > WARNING_SECONDS)
        {
            StopWarning();
            return;
        }

        int wholeSecond = Mathf.FloorToInt(remaining);

        // 表示の数字が切り替わった瞬間に音を鳴らす
        if (wholeSecond != _lastWholeSecond)
        {
            _lastWholeSecond = wholeSecond;
            PlaySe(_tickSe);
        }

        // 数字が切り替わってからの経過 (0 = 切り替わった瞬間、1 = 次の切り替わりの直前)
        float sinceTick = 1f - (remaining - wholeSecond);

        ApplyNumber(sinceTick);
        ApplyEdge(sinceTick);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>警告を始める。ふつうは OnBombTenSecond から呼ばれる。</summary>
    public void StartWarning()
    {
        if (_isWarning)
        {
            return;
        }

        _isWarning = true;
        _lastWholeSecond = Mathf.FloorToInt(_gameTimer != null ? _gameTimer.EscapeRemainingSeconds : 0f);

        if (_numberText != null)
        {
            _baseNumberScale = _numberText.rectTransform.localScale;
            _baseNumberColor = _numberText.color;
        }

        SetEdgeVisible(true);
        PlaySe(_startSe);
    }

    /// <summary>警告を止めて、数字と画面のふちを元に戻す。</summary>
    public void StopWarning()
    {
        if (!_isWarning)
        {
            return;
        }

        _isWarning = false;

        if (_numberText != null)
        {
            _numberText.rectTransform.localScale = _baseNumberScale;
            _numberText.color = _baseNumberColor;
        }

        SetEdgeVisible(false);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void SubscribeTimer()
    {
        if (_gameTimer != null)
        {
            _gameTimer.OnBombTenSecond += StartWarning;
        }
    }

    /// <summary>数字を、切り替わった瞬間に大きく明るくし、だんだん元の大きさと暗い色に戻す。</summary>
    private void ApplyNumber(float sinceTick)
    {
        if (_numberText == null)
        {
            return;
        }

        float pulse = 1f - Mathf.Clamp01(sinceTick / _pulseDuration);
        pulse = pulse * pulse;
        _numberText.rectTransform.localScale = _baseNumberScale * Mathf.Lerp(1f, _pulseScale, pulse);

        // 前半は明るく、後半は暗くして点滅に見せる
        float alpha = sinceTick < 0.5f ? _flashColor.a : _flashColor.a * _dimAlpha;
        _numberText.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, alpha);
    }

    /// <summary>画面のふちを、切り替わった瞬間に濃くし、だんだん薄くする。</summary>
    private void ApplyEdge(float sinceTick)
    {
        if (_edgeImage == null)
        {
            return;
        }

        float alpha = Mathf.Lerp(_edgeMaxAlpha, _edgeMinAlpha, Mathf.SmoothStep(0f, 1f, sinceTick));
        _edgeImage.color = new Color(_edgeColor.r, _edgeColor.g, _edgeColor.b, alpha);
    }

    private void SetEdgeVisible(bool isVisible)
    {
        if (_edgeImage == null)
        {
            return;
        }

        _edgeImage.enabled = isVisible;
        _edgeImage.color = new Color(_edgeColor.r, _edgeColor.g, _edgeColor.b, isVisible ? _edgeMaxAlpha : 0f);
    }

    /// <summary>ふちの Image に Sprite が無ければ、中心が透明でふちが白いグラデーションを作って入れる。</summary>
    private void PrepareEdgeImage()
    {
        if (_edgeImage == null)
        {
            return;
        }

        _edgeImage.raycastTarget = false;

        if (_edgeImage.sprite != null)
        {
            return;
        }

        _edgeTexture = new Texture2D(EDGE_TEXTURE_SIZE, EDGE_TEXTURE_SIZE, TextureFormat.RGBA32, false);
        _edgeTexture.wrapMode = TextureWrapMode.Clamp;
        _edgeTexture.name = "EscapeWarningEdge";

        Color32[] pixels = new Color32[EDGE_TEXTURE_SIZE * EDGE_TEXTURE_SIZE];
        float half = (EDGE_TEXTURE_SIZE - 1) * 0.5f;

        for (int y = 0; y < EDGE_TEXTURE_SIZE; y++)
        {
            for (int x = 0; x < EDGE_TEXTURE_SIZE; x++)
            {
                float u = Mathf.Abs((x - half) / half);
                float v = Mathf.Abs((y - half) / half);

                // 角の丸い四角の形で、ふちに近いほど濃くする
                float distance = Mathf.Pow(Mathf.Pow(u, 4f) + Mathf.Pow(v, 4f), 0.25f);
                float strength = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_edgeInner, 1f, distance));
                pixels[y * EDGE_TEXTURE_SIZE + x] = new Color32(255, 255, 255, (byte)(strength * 255f));
            }
        }

        _edgeTexture.SetPixels32(pixels);
        _edgeTexture.Apply();

        _edgeSprite = Sprite.Create(
            _edgeTexture,
            new Rect(0f, 0f, EDGE_TEXTURE_SIZE, EDGE_TEXTURE_SIZE),
            new Vector2(0.5f, 0.5f));
        _edgeImage.sprite = _edgeSprite;
        _edgeImage.type = Image.Type.Simple;
        _edgeImage.preserveAspect = false;
    }

    private void PlaySe(SEType type)
    {
        if (type == SEType.None)
        {
            return;
        }

        SEEvents.PlayOneShot(type);
    }
}
