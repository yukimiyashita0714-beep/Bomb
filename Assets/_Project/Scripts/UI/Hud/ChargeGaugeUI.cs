using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 投擲のチャージ量とクールタイムを、SF のホログラム風リングで表示する。
/// 下地のリングは常に薄く出し、その上に Radial360 で塗りを重ねるので、
/// 「明るく光っている区切り＝溜まった分」が一目で分かる。
/// チャージ中は黄緑 → 水色 → 強い青とだんだん色が変わりながら真ん中に % を出し、満タンで MAX が脈打ち、クールタイム中は RELOAD を出す。
/// チャージ中とクールタイム中だけ、アルファをフェードさせて出し入れする。
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
[DisallowMultipleComponent]
public class ChargeGaugeUI : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("References")]
    [SerializeField, Tooltip("表示対象の投擲コンポーネント")]
    private PlayerThrower _thrower;

    [SerializeField, Tooltip("下地のリング（区切り入り）")]
    private Image _background;

    [SerializeField, Tooltip("上に重ねるリング（区切り入り）。Image Type は Filled / Radial360")]
    private Image _fill;

    [SerializeField, Tooltip("真ん中に出す文字。未設定なら文字は出さない")]
    private TMP_Text _label;

    [SerializeField, Tooltip("状態に合わせて色を変える飾り（外枠のリングや四隅の L 字など）。空でもよい")]
    private Graphic[] _accentGraphics;

    [Header("Follow")]
    [SerializeField, Tooltip("プレイヤーに追従させる。切るとその場に固定される")]
    private bool _followTarget = true;

    [SerializeField, Tooltip("プレイヤーから見たオフセット (m)。x=右 / y=上 / z=前。後ろ右斜め上は x+ y+ z-")]
    private Vector3 _localOffset = new Vector3(1.1f, 2.4f, -1.2f);

    [SerializeField, Tooltip("画面座標への変換に使うカメラ。未設定なら Camera.main")]
    private Camera _camera;

    [Header("Fade")]
    [SerializeField, Tooltip("表示しきるまでの時間 (秒)")]
    [Range(0f, 2f)]
    private float _fadeInDuration = 0.2f;

    [SerializeField, Tooltip("消えきるまでの時間 (秒)")]
    [Range(0f, 2f)]
    private float _fadeOutDuration = 0.5f;

    [Header("Colors")]
    [SerializeField, Tooltip("チャージを始めたときの色。溜まるほど 水色 → 満タンの青 に近づく")]
    private Color _chargeStartColor = new Color(0.6f, 1f, 0.2f, 1f);

    [SerializeField, Tooltip("チャージが半分のときの色。HUD のホログラム色とそろえる")]
    private Color _chargingColor = new Color(0.25f, 0.9f, 1f, 1f);

    [SerializeField, Tooltip("チャージが満タンになったときの色。赤だと「ダメ」に見えるので、水色を強めた青にする")]
    private Color _fullChargeColor = new Color(0.2f, 0.5f, 1f, 1f);

    [SerializeField, Tooltip("クールタイムの回復表示に使う色。チャージと区別できるよう薄くする")]
    private Color _cooldownColor = new Color(0.25f, 0.9f, 1f, 0.35f);

    [SerializeField, Tooltip("待機中の下地の色")]
    private Color _idleBackgroundColor = new Color(0.25f, 0.9f, 1f, 0.12f);

    [SerializeField, Tooltip("チャージ中・クールタイム中の下地の色")]
    private Color _activeBackgroundColor = new Color(0.25f, 0.9f, 1f, 0.22f);

    [Header("Label")]
    [SerializeField, Tooltip("満タンのときに出す文字")]
    private string _fullChargeText = "MAX";

    [SerializeField, Tooltip("クールタイム中に出す文字")]
    private string _cooldownText = "RELOAD";

    [Header("Full Charge")]
    [SerializeField, Tooltip("満タンのときに脈打つ速さ (1 秒あたりの回数)")]
    [Range(0f, 10f)]
    private float _fullChargeBlinkRate = 2.5f;

    [SerializeField, Tooltip("脈打ちで一番暗くなったときの明るさ。1 で脈打たない。下げすぎると警告の点滅に見える")]
    [Range(0f, 1f)]
    private float _fullChargeBlinkMin = 0.75f;

    [Header("Scale")]
    [SerializeField, Tooltip("チャージ最大のときのゲージの大きさ。1 で拡大しない")]
    [Range(1f, 2f)]
    private float _fullChargeScale = 1.25f;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>満タンとみなすチャージ量。浮動小数の誤差ぶん手前で満タン扱いにする。</summary>
    private const float FULL_CHARGE_THRESHOLD = 0.999f;

    private RectTransform _rectTransform;
    private CanvasGroup _canvasGroup;

    /// <summary>今の状態の色。点滅はこの色の明るさを上下させる。</summary>
    private Color _stateColor;

    private bool _isFullCharge;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _rectTransform = (RectTransform)transform;

        _canvasGroup = GetComponent<CanvasGroup>();

        if (_canvasGroup == null)
        {
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        // 飾りなので、クリックを横取りしないようにしておく。
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.alpha = 0f;

        if (_camera == null)
        {
            _camera = Camera.main;
        }

        if (_thrower == null || _background == null || _fill == null)
        {
            Debug.LogError($"[{nameof(ChargeGaugeUI)}] 参照が未設定のため動作できない。", this);
            enabled = false;
            return;
        }

        _fill.type = Image.Type.Filled;
        _fill.fillMethod = Image.FillMethod.Radial360;
        _fill.fillOrigin = (int)Image.Origin360.Top;
        _fill.fillClockwise = true;

        ShowIdle();
    }

    private void OnEnable()
    {
        _thrower.OnChargeRatioChanged += HandleChargeRatioChanged;
        _thrower.OnCooldownRatioChanged += HandleCooldownRatioChanged;
    }

    private void OnDisable()
    {
        _thrower.OnChargeRatioChanged -= HandleChargeRatioChanged;
        _thrower.OnCooldownRatioChanged -= HandleCooldownRatioChanged;
    }

    private void LateUpdate()
    {
        // カメラの背後に回ると座標が反転して画面の逆側に出るので、その間は即座に隠す。
        if (_followTarget && !TryUpdateScreenPosition())
        {
            _canvasGroup.alpha = 0f;
            return;
        }

        UpdateFade();
        UpdateFullChargeBlink();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void HandleChargeRatioChanged(float ratio)
    {
        if (ratio <= 0f)
        {
            // 離した直後。クールタイム側の表示にそのまま引き継ぐ。
            ShowIdle();
            return;
        }

        _isFullCharge = ratio >= FULL_CHARGE_THRESHOLD;

        _fill.fillAmount = ratio;
        _background.color = _activeBackgroundColor;
        ApplyStateColor(GetChargeColor(ratio));
        SetLabel(_isFullCharge ? _fullChargeText : $"{Mathf.FloorToInt(ratio * 100f)}%");

        // 溜まるほどゲージ自体を大きくする。色の変化だけより「溜めている」が伝わる。
        _rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, _fullChargeScale, ratio);
    }

    private void HandleCooldownRatioChanged(float ratio)
    {
        // チャージ中はチャージの表示が優先。クールタイムで上書きしない。
        if (_thrower.IsCharging)
        {
            return;
        }

        if (ratio <= 0f)
        {
            ShowIdle();
            return;
        }

        _isFullCharge = false;

        // 残り時間ではなく「回復した分」を満たしていく。満ちたら投げられる、と読める。
        _fill.fillAmount = 1f - ratio;
        _background.color = _activeBackgroundColor;
        ApplyStateColor(_cooldownColor);
        SetLabel(_cooldownText);
        _rectTransform.localScale = Vector3.one;
    }

    private void ShowIdle()
    {
        _isFullCharge = false;

        _fill.fillAmount = 0f;
        _background.color = _idleBackgroundColor;
        ApplyStateColor(_chargeStartColor);
        SetLabel(string.Empty);
        _rectTransform.localScale = Vector3.one;
    }

    /// <summary>
    /// チャージ量に合わせた色。前半で黄緑 → 水色、後半で水色 → 満タンの青へ、だんだん変える。
    /// 途中で急に色が切り替わらないので、溜まっていく感じが伝わる。
    /// </summary>
    private Color GetChargeColor(float ratio)
    {
        if (ratio < 0.5f)
        {
            return Color.Lerp(_chargeStartColor, _chargingColor, ratio * 2f);
        }

        return Color.Lerp(_chargingColor, _fullChargeColor, (ratio - 0.5f) * 2f);
    }

    /// <summary>塗り・文字・飾りを同じ色にそろえる。</summary>
    private void ApplyStateColor(Color color)
    {
        _stateColor = color;
        SetStateGraphicsColor(color);
    }

    private void SetStateGraphicsColor(Color color)
    {
        _fill.color = color;

        if (_label != null)
        {
            // 文字は薄いと読めないので、クールタイムの薄い色でもしっかり出す。
            _label.color = new Color(color.r, color.g, color.b, 1f);
        }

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

            // 飾りごとの濃さ（アルファ）は残し、色だけ差し替える。
            graphic.color = new Color(color.r, color.g, color.b, graphic.color.a);
        }
    }

    private void SetLabel(string text)
    {
        if (_label != null)
        {
            _label.text = text;
        }
    }

    /// <summary>満タンの間だけ、色の明るさをゆっくり上下させて「今離せば最大威力」を知らせる。</summary>
    private void UpdateFullChargeBlink()
    {
        if (!_isFullCharge)
        {
            return;
        }

        // 0〜1 を行き来させる。unscaledTime なのでヒットストップ中も点滅は止まらない。
        float wave = (Mathf.Sin(Time.unscaledTime * _fullChargeBlinkRate * Mathf.PI * 2f) + 1f) * 0.5f;
        float brightness = Mathf.Lerp(_fullChargeBlinkMin, 1f, wave);

        Color color = new Color(
            _stateColor.r * brightness,
            _stateColor.g * brightness,
            _stateColor.b * brightness,
            _stateColor.a);

        SetStateGraphicsColor(color);
    }

    /// <summary>チャージ中と、クールタイム中は表示する。</summary>
    private bool ShouldShow()
    {
        // クールタイム中は押していなくても出す。待ち時間が見えないと次を投げる判断ができない。
        if (!_thrower.CanThrow)
        {
            return true;
        }

        // キーを押しているかどうかでは判定しない。クールタイム中から押しっぱなしにすると、
        // 明けてもチャージは始まらない（押し直しが要る）ので、空のリングが出たまま残ってしまう。
        return _thrower.IsCharging;
    }

    private void UpdateFade()
    {
        float target = ShouldShow() ? 1f : 0f;

        if (Mathf.Approximately(_canvasGroup.alpha, target))
        {
            return;
        }

        float duration = target > _canvasGroup.alpha ? _fadeInDuration : _fadeOutDuration;

        if (duration <= 0f)
        {
            _canvasGroup.alpha = target;
            return;
        }

        _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, target, Time.deltaTime / duration);
    }

    /// <summary>
    /// プレイヤー基準のオフセットを画面座標に変換して位置を更新する。
    /// カメラの背後に回っていて位置が決まらない場合は false。
    /// </summary>
    private bool TryUpdateScreenPosition()
    {
        if (_camera == null)
        {
            return false;
        }

        Transform target = _thrower.transform;

        // プレイヤーの回転を掛けることで、視点を回しても後ろ右斜め上の位置関係を保つ。
        Vector3 worldPosition = target.position + target.rotation * _localOffset;
        Vector3 screenPosition = _camera.WorldToScreenPoint(worldPosition);

        if (screenPosition.z <= 0f)
        {
            return false;
        }

        screenPosition.z = 0f;
        _rectTransform.position = screenPosition;
        return true;
    }
}
