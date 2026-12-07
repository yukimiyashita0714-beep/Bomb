using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 開いているシーンに、左上のスコア通知（ScoreFeedUI）をメニュー1回で組むエディタ拡張。
/// Bomb/UI/Score Feed : ScoreFeedCanvas に今のスコアの枠と通知の見本を作り、SO_ScoreFeedData と SO_ResultScreenData をつなぐ。
/// 見た目は HP・タイマーと同じ SF のホログラム風（紺の背景、細い枠、左の太い印）。
/// 何度実行しても、前に作ったものは消してから作り直すので重複しない。
/// </summary>
public static class ScoreFeedSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/UI/Score Feed";
    private const string DIALOG_TITLE = "Score Feed Setup";

    private const string CANVAS_NAME = "ScoreFeedCanvas";
    private const string FONT_PATH = "Assets/_Project/Fonts/Orbitron-VariableFont_wght SDF.asset";
    private const string DATA_FOLDER = "Assets/_Project/ScriptableObjects";
    private const string DATA_PATH = DATA_FOLDER + "/SO_ScoreFeedData.asset";

    /// <summary>HUD より手前、ポーズ（90）・ゲームオーバー（100）・リザルト（120）より後ろに出す。</summary>
    private const int SORTING_ORDER = 20;

    private const float BORDER_THICKNESS = 2f;
    private const float SPINE_THICKNESS = 6f;

    private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

    /// <summary>画面の左上の角から、今のスコアの枠の左上までのずれ。</summary>
    private static readonly Vector2 ScorePanelPosition = new Vector2(40f, -40f);
    private static readonly Vector2 ScorePanelSize = new Vector2(400f, 60f);

    /// <summary>画面の左上の角から、通知の並びの左上までのずれ。スコアの枠のすぐ下。</summary>
    private static readonly Vector2 ContainerPosition = new Vector2(40f, -110f);
    private static readonly Vector2 ItemSize = new Vector2(400f, 50f);

    /// <summary>HUD（HudSetupMenu）と同じ紺の背景。</summary>
    private static readonly Color PanelColor = new Color(0.02f, 0.06f, 0.1f, 0.72f);
    private static readonly Color AccentColor = new Color(0.25f, 0.9f, 1f, 1f);
    private static readonly Color BorderColor = new Color(0.25f, 0.9f, 1f, 0.6f);
    private static readonly Color LabelColor = Color.white;

    private static TMP_FontAsset _font;

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    private static void SetupScoreFeed()
    {
        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);

        RemoveOld();

        ScoreFeedData data = LoadOrCreateData();

        GameObject canvas = CreateCanvas();
        ScoreFeedUI feedUI = canvas.AddComponent<ScoreFeedUI>();

        TMP_Text scoreText = CreateScorePanel(canvas.transform, data);

        RectTransform container = CreateRect("Container", canvas.transform);
        container.anchorMin = new Vector2(0f, 1f);
        container.anchorMax = new Vector2(0f, 1f);
        container.pivot = new Vector2(0f, 1f);
        container.anchoredPosition = ContainerPosition;
        container.sizeDelta = new Vector2(ItemSize.x, 0f);

        ScoreFeedItem template = CreateTemplate(container);

        SerializedObject serialized = new SerializedObject(feedUI);
        serialized.FindProperty("_data").objectReferenceValue = data;
        serialized.FindProperty("_scoreData").objectReferenceValue = FindResultScreenData();
        serialized.FindProperty("_container").objectReferenceValue = container;
        serialized.FindProperty("_template").objectReferenceValue = template;
        serialized.FindProperty("_scoreText").objectReferenceValue = scoreText;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        template.gameObject.SetActive(false);

        Undo.RegisterCreatedObjectUndo(canvas, "Create Score Feed");
        EditorSceneManager.MarkSceneDirty(canvas.scene);
        Selection.activeGameObject = canvas;

        string warning = FindResultScreenData() == null
            ? "\n\n※ SO_ResultScreenData が見つからなかったので、点数は SO_ScoreFeedData の予備の値（敵 300 / サブ 3000）を使う。"
            : string.Empty;

        EditorUtility.DisplayDialog(
            DIALOG_TITLE,
            "左上に今のスコアと、点が入ったときの通知を作った。敵を倒すかサブターゲットに爆弾を付けると出る。\n" +
            "残り時間ボーナスとクリアボーナスは脱出したときに決まるので、ゲーム中のスコアには入らない。\n" +
            "件数・消えるまでの秒数・色は SO_ScoreFeedData で変えられる。点数はリザルトと同じ SO_ResultScreenData の値。\n" +
            "シーンを保存してほしい。" + warning,
            "OK");
    }

    /// <summary>今のスコアを出す枠を作り、数字の文字を返す。</summary>
    private static TMP_Text CreateScorePanel(Transform parent, ScoreFeedData data)
    {
        RectTransform root = CreateRect("ScorePanel", parent);
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = ScorePanelPosition;
        root.sizeDelta = ScorePanelSize;

        Image back = CreateImage("Back", root, PanelColor);
        Stretch(back.rectTransform);

        Image top = CreateImage("BorderTop", root, BorderColor);
        PlaceEdge(top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, BORDER_THICKNESS));

        Image bottom = CreateImage("BorderBottom", root, BorderColor);
        PlaceEdge(bottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, BORDER_THICKNESS));

        Image right = CreateImage("BorderRight", root, BorderColor);
        PlaceEdge(right.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(BORDER_THICKNESS, 0f));

        Image spine = CreateImage("Spine", root, AccentColor);
        PlaceEdge(spine.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(SPINE_THICKNESS, 0f));

        TMP_Text label = CreateText("LabelText", root, data.ScoreLabel, 22f, AccentColor, TextAlignmentOptions.Left);
        Stretch(label.rectTransform);
        label.margin = new Vector4(22f, 0f, 0f, 0f);
        label.characterSpacing = 6f;

        // ふくらむときに右の端を基準にしたいので、数字は右寄せの枠に入れて右端を支点にする
        TMP_Text value = CreateText("ScoreText", root, "0", 36f, LabelColor, TextAlignmentOptions.Right);
        RectTransform valueRect = value.rectTransform;
        valueRect.anchorMin = new Vector2(1f, 0f);
        valueRect.anchorMax = new Vector2(1f, 1f);
        valueRect.pivot = new Vector2(1f, 0.5f);
        valueRect.anchoredPosition = new Vector2(-18f, 0f);
        valueRect.sizeDelta = new Vector2(260f, 0f);

        return value;
    }

    /// <summary>通知 1 件分の見本を作る。ScoreFeedUI がこれを複製して使う。</summary>
    private static ScoreFeedItem CreateTemplate(RectTransform container)
    {
        RectTransform root = CreateRect("ScoreFeedItem_Template", container);
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = ItemSize;
        root.gameObject.AddComponent<CanvasGroup>();

        Image back = CreateImage("Back", root, PanelColor);
        Stretch(back.rectTransform);

        List<Graphic> tints = new List<Graphic>();

        // 上下の細い枠と、左の太い印
        Image top = CreateImage("BorderTop", root, BorderColor);
        PlaceEdge(top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, BORDER_THICKNESS));
        tints.Add(top);

        Image bottom = CreateImage("BorderBottom", root, BorderColor);
        PlaceEdge(bottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, BORDER_THICKNESS));
        tints.Add(bottom);

        Image right = CreateImage("BorderRight", root, BorderColor);
        PlaceEdge(right.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(BORDER_THICKNESS, 0f));
        tints.Add(right);

        Image spine = CreateImage("Spine", root, AccentColor);
        PlaceEdge(spine.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(SPINE_THICKNESS, 0f));
        tints.Add(spine);

        TMP_Text label = CreateText("LabelText", root, "ENEMY DOWN", 20f, LabelColor, TextAlignmentOptions.Left);
        Stretch(label.rectTransform);
        label.margin = new Vector4(22f, 0f, 0f, 0f);
        label.characterSpacing = 4f;

        TMP_Text points = CreateText("PointsText", root, "+300", 28f, AccentColor, TextAlignmentOptions.Right);
        Stretch(points.rectTransform);
        points.margin = new Vector4(0f, 0f, 18f, 0f);
        tints.Add(points);

        ScoreFeedItem item = root.gameObject.AddComponent<ScoreFeedItem>();
        SerializedObject serialized = new SerializedObject(item);
        serialized.FindProperty("_labelText").objectReferenceValue = label;
        serialized.FindProperty("_pointsText").objectReferenceValue = points;

        SerializedProperty tintProperty = serialized.FindProperty("_tintGraphics");
        tintProperty.arraySize = tints.Count;

        for (int i = 0; i < tints.Count; i++)
        {
            tintProperty.GetArrayElementAtIndex(i).objectReferenceValue = tints[i];
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        return item;
    }

    /// <summary>SO_ScoreFeedData を読む。無ければ初期値で作る。</summary>
    private static ScoreFeedData LoadOrCreateData()
    {
        ScoreFeedData data = AssetDatabase.LoadAssetAtPath<ScoreFeedData>(DATA_PATH);

        if (data != null)
        {
            return data;
        }

        if (!AssetDatabase.IsValidFolder(DATA_FOLDER))
        {
            Directory.CreateDirectory(DATA_FOLDER);
            AssetDatabase.Refresh();
        }

        data = ScriptableObject.CreateInstance<ScoreFeedData>();
        AssetDatabase.CreateAsset(data, DATA_PATH);
        AssetDatabase.SaveAssets();
        return data;
    }

    /// <summary>リザルトの点数とそろえるため、プロジェクトにある ResultScreenData を探す。</summary>
    private static ResultScreenData FindResultScreenData()
    {
        string[] guids = AssetDatabase.FindAssets("t:" + nameof(ResultScreenData));

        if (guids.Length == 0)
        {
            return null;
        }

        return AssetDatabase.LoadAssetAtPath<ResultScreenData>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }

    /// <summary>前回までに作ったスコア通知を消す。</summary>
    private static void RemoveOld()
    {
        ScoreFeedUI[] oldUIs = Object.FindObjectsByType<ScoreFeedUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (ScoreFeedUI oldUI in oldUIs)
        {
            Undo.DestroyObjectImmediate(oldUI.gameObject);
        }
    }

    private static GameObject CreateCanvas()
    {
        GameObject canvasObject = new GameObject(
            CANVAS_NAME,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler));

        canvasObject.layer = LayerMask.NameToLayer("UI");

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SORTING_ORDER;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        return canvasObject;
    }

    private static TMP_Text CreateText(string name, Transform parent, string text, float fontSize, Color color, TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(name, parent);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();

        if (_font != null)
        {
            label.font = _font;
        }
        else if (TMP_Settings.defaultFontAsset != null)
        {
            label.font = TMP_Settings.defaultFontAsset;
        }

        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        RectTransform rect = CreateRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject uiObject = new GameObject(name, typeof(RectTransform));
        uiObject.transform.SetParent(parent, false);
        uiObject.layer = parent.gameObject.layer;
        return (RectTransform)uiObject.transform;
    }

    /// <summary>親の辺に沿って線を引く。anchorMin〜anchorMax の辺に、size の太さで置く。</summary>
    private static void PlaceEdge(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(anchorMin.x, anchorMin.y);
        rect.anchoredPosition = Vector2.zero;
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
