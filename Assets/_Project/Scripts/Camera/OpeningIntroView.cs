using System.Text;
using Bomb.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 導入 (<see cref="OpeningIntro"/>) の文字と絵。起動の文字、スーツ、電池、任務の文字、飛ばす案内を出す。
/// 表示だけを受け持ち、進み方は <see cref="OpeningIntro"/> が決める。シーンには置かず <see cref="Create"/> で作る。
/// </summary>
[DisallowMultipleComponent]
public class OpeningIntroView : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>切り替わりのノイズ (80) のすぐ奥。</summary>
    private const int SORTING_ORDER = SurveillanceNoiseView.SORTING_ORDER - 1;

    private const float BLINK_SECONDS = 0.5f;
    private const float LABEL_FADE_SECONDS = 0.2f;
    private const string CURSOR = "_";

    private static readonly Color TextColor = new Color(0.92f, 1f, 0.98f, 1f);
    private static readonly Color BandColor = new Color(0f, 0.03f, 0.05f, 0.72f);
    private static readonly Vector2 BatterySize = new Vector2(560f, 54f);

    private OpeningIntroData _data;
    private GameObject _bootGroup;
    private RawImage _suitImage;
    private TMP_Text _bootText;
    private GameObject _batteryGroup;
    private RectTransform _batteryFill;
    private TMP_Text _batteryPercentText;
    private TMP_Text _batteryMessageText;
    private CanvasGroup _missionGroup;
    private TMP_Text _missionLabelText;
    private TMP_Text _missionMessageText;
    private TMP_Text _skipText;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void LateUpdate()
    {
        // 途中でパッドに持ち替えても、正しいボタンを出す
        if (_skipText.gameObject.activeSelf)
        {
            _skipText.text = $"[{ButtonLabels.Get(ButtonAction.Jump)}] スキップ";
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>画面を作る。作った瞬間から真っ黒で画面を隠す。</summary>
    public static OpeningIntroView Create(OpeningIntroData data, Transform parent)
    {
        OpeningIntroView view = new GameObject("OpeningIntroCanvas").AddComponent<OpeningIntroView>();
        view.transform.SetParent(parent, false);
        view._data = data;
        view.Build();
        return view;
    }

    /// <summary>起動画面のスーツの絵を入れる。null なら隠す。</summary>
    public void SetSuitTexture(Texture texture)
    {
        _suitImage.texture = texture;
        _suitImage.enabled = texture != null;
    }

    /// <summary>起動の文字を、上から lineCount 行だけ出す。</summary>
    public void ShowBootLines(int lineCount)
    {
        var builder = new StringBuilder();

        for (int i = 0; i < lineCount && i < _data.BootLines.Count; i++)
        {
            builder.Append("> ").AppendLine(_data.BootLines[i]);
        }

        _bootText.text = builder.ToString();
    }

    /// <summary>電池の残り (0〜1) を出す。</summary>
    public void SetCharge(float ratio)
    {
        ratio = Mathf.Clamp01(ratio);
        _batteryGroup.SetActive(true);
        _batteryFill.anchorMax = new Vector2(ratio, 1f);
        _batteryPercentText.text = $"{Mathf.RoundToInt(ratio * 100f)}%";
    }

    /// <summary>電池の下の文字を、先頭から characterCount 文字だけ出す。</summary>
    public void SetBatteryMessage(int characterCount, float elapsedSeconds)
    {
        _batteryMessageText.text = GetTypedText(_data.BatteryMessage, characterCount, elapsedSeconds);
    }

    /// <summary>起動画面を消して、任務の文字に切り替える。文字は <see cref="SetMissionProgress"/> で出していく。</summary>
    public void ShowMission(string label, string message)
    {
        _bootGroup.SetActive(false);
        _missionGroup.gameObject.SetActive(true);
        _missionGroup.alpha = 0f;
        _missionLabelText.text = label;
        _missionMessageText.text = message;
        _missionMessageText.maxVisibleCharacters = 0;
    }

    public void SetMissionProgress(float elapsedSeconds, float characterInterval)
    {
        _missionGroup.alpha = Mathf.Clamp01(elapsedSeconds / LABEL_FADE_SECONDS);
        _missionMessageText.maxVisibleCharacters = Mathf.FloorToInt(Mathf.Max(0f, elapsedSeconds - LABEL_FADE_SECONDS) / characterInterval);
    }

    public void ShowSkipGuide()
    {
        _skipText.gameObject.SetActive(true);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SORTING_ORDER;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BuildBoot();
        BuildMission();

        _skipText = CreateText("SkipText", transform, _data.Font, 32f, TextAlignmentOptions.BottomRight, TextColor);
        Place(_skipText.rectTransform, new Vector2(1f, 0f), new Vector2(-64f, 44f), new Vector2(600f, 50f));
        _skipText.alpha = 0.75f;
        _skipText.gameObject.SetActive(false);
    }

    private void BuildBoot()
    {
        Image background = CreateImage("Boot", transform, Color.black);
        Stretch(background.rectTransform);
        _bootGroup = background.gameObject;

        _suitImage = CreateRect("Suit", _bootGroup.transform).gameObject.AddComponent<RawImage>();
        _suitImage.raycastTarget = false;
        _suitImage.enabled = false;
        Place(_suitImage.rectTransform, new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(900f, 1080f));

        _bootText = CreateText("BootText", _bootGroup.transform, _data.LabelFont, 32f, TextAlignmentOptions.TopLeft, _data.AccentColor);
        _bootText.lineSpacing = 24f;
        Place(_bootText.rectTransform, new Vector2(0f, 1f), new Vector2(150f, -210f), new Vector2(900f, 330f));

        RectTransform battery = CreateRect("Battery", _bootGroup.transform);
        Place(battery, new Vector2(0f, 1f), new Vector2(150f, -590f), new Vector2(900f, 260f));
        _batteryGroup = battery.gameObject;
        BuildBattery(battery);
        _batteryGroup.SetActive(false);
    }

    private void BuildBattery(RectTransform battery)
    {
        TMP_Text label = CreateText("Label", battery, _data.LabelFont, 28f, TextAlignmentOptions.TopLeft, TextColor);
        label.text = _data.BatteryLabel;
        Place(label.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(500f, 44f));

        // 枠 → 黒 → 中身 の順に重ねて、電池の形にする
        Image frame = CreateImage("Frame", battery, _data.AccentColor);
        Place(frame.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -56f), BatterySize);

        Image tip = CreateImage("Tip", battery, _data.AccentColor);
        Place(tip.rectTransform, new Vector2(0f, 1f), new Vector2(BatterySize.x, -56f - BatterySize.y * 0.25f), new Vector2(12f, BatterySize.y * 0.5f));

        Image inside = CreateImage("Inside", frame.transform, Color.black);
        Stretch(inside.rectTransform);
        inside.rectTransform.offsetMin = Vector2.one * 4f;
        inside.rectTransform.offsetMax = Vector2.one * -4f;

        RectTransform fillArea = CreateRect("FillArea", inside.transform);
        Stretch(fillArea);
        fillArea.offsetMin = Vector2.one * 5f;
        fillArea.offsetMax = Vector2.one * -5f;

        Image fill = CreateImage("Fill", fillArea, _data.AccentColor);
        Stretch(fill.rectTransform);
        _batteryFill = fill.rectTransform;

        _batteryPercentText = CreateText("Percent", battery, _data.LabelFont, 46f, TextAlignmentOptions.Left, TextColor);
        Place(_batteryPercentText.rectTransform, new Vector2(0f, 1f), new Vector2(BatterySize.x + 40f, -52f), new Vector2(240f, 62f));

        _batteryMessageText = CreateText("Message", battery, _data.Font, 46f, TextAlignmentOptions.TopLeft, TextColor);
        Place(_batteryMessageText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -150f), new Vector2(900f, 70f));
    }

    private void BuildMission()
    {
        Image band = CreateImage("Mission", transform, BandColor);
        band.rectTransform.anchorMin = new Vector2(0f, 0f);
        band.rectTransform.anchorMax = new Vector2(1f, 0f);
        band.rectTransform.pivot = new Vector2(0.5f, 0f);
        band.rectTransform.anchoredPosition = new Vector2(0f, 130f);
        band.rectTransform.sizeDelta = new Vector2(0f, 220f);
        _missionGroup = band.gameObject.AddComponent<CanvasGroup>();

        Image line = CreateImage("Line", band.transform, _data.AccentColor);
        Place(line.rectTransform, new Vector2(0f, 0.5f), new Vector2(150f, 0f), new Vector2(8f, 150f));

        _missionLabelText = CreateText("Label", band.transform, _data.LabelFont, 30f, TextAlignmentOptions.TopLeft, _data.AccentColor);
        Place(_missionLabelText.rectTransform, new Vector2(0f, 1f), new Vector2(190f, -34f), new Vector2(900f, 44f));

        _missionMessageText = CreateText("Message", band.transform, _data.Font, 84f, TextAlignmentOptions.TopLeft, TextColor);
        Place(_missionMessageText.rectTransform, new Vector2(0f, 1f), new Vector2(190f, -80f), new Vector2(1600f, 120f));
        _missionGroup.gameObject.SetActive(false);
    }

    private static string GetTypedText(string text, int characterCount, float elapsedSeconds)
    {
        if (characterCount < text.Length)
        {
            return text.Substring(0, Mathf.Max(0, characterCount)) + CURSOR;
        }

        bool isCursorShown = Mathf.Repeat(elapsedSeconds, BLINK_SECONDS) < BLINK_SECONDS * 0.5f;
        return isCursorShown ? text + CURSOR : text;
    }

    private TMP_Text CreateText(string objectName, Transform parent, TMP_FontAsset font, float fontSize, TextAlignmentOptions alignment, Color color)
    {
        TextMeshProUGUI text = CreateRect(objectName, parent).gameObject.AddComponent<TextMeshProUGUI>();

        if (font != null)
        {
            text.font = font;
        }

        text.text = string.Empty;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private static Image CreateImage(string objectName, Transform parent, Color color)
    {
        Image image = CreateRect(objectName, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateRect(string objectName, Transform parent)
    {
        RectTransform rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    /// <summary>親の anchor の位置に、同じ角を合わせて置く。</summary>
    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
