using System.Collections.Generic;
using Bomb.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 開いているシーンに SF 報告書風のリザルト画面（クリア / 失敗）をメニュー 1 回で組むエディタ拡張。
/// Bomb/UI/Result Screen : MissionCompleteCanvas と MissionFailedCanvas を作り、ResultUI・GameOverUI とつなぐ。
/// 何度実行しても、前に作ったものは消してから作り直すので重複しない。
/// </summary>
public static class ResultScreenSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/UI/Result Screen";
    private const string DIALOG_TITLE = "Result Screen Setup";

    private const string COMPLETE_CANVAS_NAME = "MissionCompleteCanvas";
    private const string FAILED_CANVAS_NAME = "MissionFailedCanvas";

    private const string DATA_FOLDER = "Assets/_Project/ScriptableObjects";
    private const string DATA_PATH = DATA_FOLDER + "/SO_ResultScreenData.asset";
    private const string FONT_PATH = "Assets/_Project/Fonts/Orbitron-VariableFont_wght SDF.asset";

    /// <summary>ゲームオーバー画面（100）とポーズ（90）より前に出す。</summary>
    private const int SORTING_ORDER = 120;

    private const float ROW_HEIGHT = 48f;
    private const float ROW_TOP_Y = 128f;
    private const float ROW_LABEL_X = -620f;
    private const float ROW_FORMULA_X = -170f;
    private const float ROW_POINTS_X = 620f;
    private const float ROW_FONT_SIZE = 30f;
    private const float SUB_TARGET_FONT_SIZE = 36f;
    private const float SCORE_Y = -130f;
    private const float BORDER_THICKNESS = 3f;
    private const float CORNER_LENGTH = 70f;

    private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
    private static readonly Vector2 StatsPanelPosition = new Vector2(-170f, -95f);
    private static readonly Vector2 StatsPanelSize = new Vector2(1300f, 330f);
    private static readonly Vector2 RankPosition = new Vector2(650f, -95f);
    private static readonly Vector2 RankSize = new Vector2(300f, 300f);
    private static readonly Vector2 ButtonSize = new Vector2(380f, 84f);

    private static readonly Color BackgroundColor = new Color(0.02f, 0.04f, 0.08f, 0.82f);
    private static readonly Color PanelColor = new Color(0.05f, 0.12f, 0.18f, 0.65f);
    private static readonly Color ButtonNormalColor = new Color(0.05f, 0.12f, 0.18f, 0.9f);
    private static readonly Color ValueColor = Color.white;

    /// <summary>組み立て中に、クリア/失敗で色を変える Graphic を集めておく。</summary>
    private static readonly List<Graphic> AccentGraphics = new List<Graphic>();

    private static TMP_FontAsset _font;

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    private static void SetupResultScreen()
    {
        ResultUI resultUI = Object.FindFirstObjectByType<ResultUI>(FindObjectsInactive.Include);
        GameOverUI gameOverUI = Object.FindFirstObjectByType<GameOverUI>(FindObjectsInactive.Include);

        if (resultUI == null && gameOverUI == null)
        {
            EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                "開いているシーンに ResultUI も GameOverUI も見当たらない。ゲームのシーン（Sc_Main など）で実行してほしい。",
                "OK");
            return;
        }

        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);
        ResultScreenData data = LoadOrCreateData();

        RemoveOldScreens();
        EnsureEventSystem();

        List<string> messages = new List<string>();

        if (resultUI != null)
        {
            ResultScreenView view = BuildScreen(COMPLETE_CANVAS_NAME, data, data.CompleteColor, out Button retry, out Button title);
            UnityEventTools.AddPersistentListener(retry.onClick, resultUI.OnRestart);
            UnityEventTools.AddPersistentListener(title.onClick, resultUI.OnTitle);
            SetReference(resultUI, "_screenView", view);
            messages.Add("・クリア画面（MissionCompleteCanvas）を ResultUI につないだ。");
        }
        else
        {
            messages.Add("・ResultUI が無いのでクリア画面は作っていない。");
        }

        if (gameOverUI != null)
        {
            ResultScreenView view = BuildScreen(FAILED_CANVAS_NAME, data, data.FailedColor, out Button retry, out Button title);
            UnityEventTools.AddPersistentListener(retry.onClick, gameOverUI.OnRetry);
            UnityEventTools.AddPersistentListener(title.onClick, gameOverUI.OnBackToTitle);
            SetReference(gameOverUI, "_screenView", view);
            SetReference(gameOverUI, "_resultUI", resultUI);
            messages.Add("・失敗画面（MissionFailedCanvas）を GameOverUI につないだ。");
        }
        else
        {
            messages.Add("・GameOverUI が無いので失敗画面は作っていない。");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        EditorUtility.DisplayDialog(
            DIALOG_TITLE,
            string.Join("\n", messages) + "\n\n" +
            "点数・ランク・演出の速さは SO_ResultScreenData で変えられる。\n" +
            "効果音は SO_SEData の ResultOpen / ResultCount / ResultStamp / ResultStampLow / ResultMiss に音を登録すると鳴る。\n" +
            "確認は再生中に ResultUI / GameOverUI の右クリックメニュー（Result / GameOver）でできる。\n" +
            "シーンを保存してほしい。",
            "OK");
    }

    private static ResultScreenData LoadOrCreateData()
    {
        ResultScreenData data = AssetDatabase.LoadAssetAtPath<ResultScreenData>(DATA_PATH);

        if (data != null)
        {
            return data;
        }

        if (!AssetDatabase.IsValidFolder(DATA_FOLDER))
        {
            AssetDatabase.CreateFolder("Assets/_Project", "ScriptableObjects");
        }

        data = ScriptableObject.CreateInstance<ResultScreenData>();
        AssetDatabase.CreateAsset(data, DATA_PATH);
        AssetDatabase.SaveAssets();
        return data;
    }

    /// <summary>前回までに作ったリザルト画面を消す。</summary>
    private static void RemoveOldScreens()
    {
        ResultScreenView[] oldViews = Object.FindObjectsByType<ResultScreenView>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (ResultScreenView oldView in oldViews)
        {
            Undo.DestroyObjectImmediate(oldView.gameObject);
        }
    }

    /// <summary>リザルト画面を 1 つ組み立てる。</summary>
    private static ResultScreenView BuildScreen(string canvasName, ResultScreenData data, Color accent, out Button retryButton, out Button titleButton)
    {
        AccentGraphics.Clear();

        GameObject canvas = CreateCanvas(canvasName);
        CanvasGroup canvasGroup = canvas.AddComponent<CanvasGroup>();
        ResultScreenView view = canvas.AddComponent<ResultScreenView>();

        CreateFullScreenImage("Background", canvas.transform, BackgroundColor);
        RawImage scanlines = CreateScanlines(canvas.transform, accent);

        RectTransform content = CreateStretch("Content", canvas.transform);
        CreateCorners(content, accent);

        // ヘッダー
        TMP_Text header = CreateText("HeaderText", content, "GRENADIER // MISSION REPORT", 32f, accent,
            new Vector2(-880f, 470f), new Vector2(1000f, 50f), TextAlignmentOptions.Left, new Vector2(0f, 0.5f), true);
        TMP_Text log = CreateText("LogText", content, "LOG No.0000-0000\nUNIT : GRENADIER TEAM A", 22f, WithAlpha(accent, 0.8f),
            new Vector2(880f, 460f), new Vector2(700f, 80f), TextAlignmentOptions.Right, new Vector2(1f, 0.5f), true);
        CreateBar("HeaderLine", content, new Vector2(0f, 425f), new Vector2(1760f, 2f), WithAlpha(accent, 0.5f));

        // 見出し
        RectTransform lineTop = CreateBar("LineTop", content, new Vector2(0f, 335f), new Vector2(1400f, 4f), accent);
        RectTransform lineBottom = CreateBar("LineBottom", content, new Vector2(0f, 150f), new Vector2(1400f, 4f), accent);
        TMP_Text title = CreateText("TitleText", content, "MISSION COMPLETE", 128f, accent,
            new Vector2(0f, 242f), new Vector2(1700f, 170f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), true);
        title.characterSpacing = 8f;
        TMP_Text reason = CreateText("ReasonText", content, "CAUSE : ---", 40f, accent,
            new Vector2(0f, 100f), new Vector2(1400f, 60f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), true);

        // スコアの内訳パネル（1 行ずつ出して、下の合計に足していく）
        RectTransform statsPanel = CreatePanel("StatsPanel", content, StatsPanelPosition, StatsPanelSize, accent);
        CanvasGroup statsGroup = statsPanel.gameObject.AddComponent<CanvasGroup>();

        // サブターゲットの行の後ろの帯。色は ResultScreenView が演出中に決める
        Image subTargetHighlight = CreateImage("SubTargetHighlight", statsPanel,
            new Vector2(0f, GetRowY(3)), new Vector2(StatsPanelSize.x - 20f, ROW_HEIGHT + 4f), Color.clear);

        RowParts plantRow = CreateRow(statsPanel, 0, "PLANT PHASE", accent, ROW_FONT_SIZE);
        RowParts escapeRow = CreateRow(statsPanel, 1, "ESCAPE PHASE", accent, ROW_FONT_SIZE);
        RowParts enemyRow = CreateRow(statsPanel, 2, "ENEMIES", accent, ROW_FONT_SIZE);
        RowParts subTargetRow = CreateRow(statsPanel, 3, "SUB TARGETS", accent, SUB_TARGET_FONT_SIZE);
        RowParts clearBonusRow = CreateRow(statsPanel, 4, "CLEAR BONUS", accent, ROW_FONT_SIZE);

        CreateBar("ScoreLine", statsPanel, new Vector2(0f, GetRowY(4) - ROW_HEIGHT * 0.5f - 6f),
            new Vector2(StatsPanelSize.x - 40f, 2f), WithAlpha(accent, 0.6f));
        CreateText("ScoreLabel", statsPanel, "TOTAL SCORE", 34f, accent,
            new Vector2(ROW_LABEL_X, SCORE_Y), new Vector2(500f, 60f), TextAlignmentOptions.Left, new Vector2(0f, 0.5f), true);
        TMP_Text score = CreateText("ScoreValue", statsPanel, "0", 60f, ValueColor,
            new Vector2(ROW_POINTS_X, SCORE_Y), new Vector2(600f, 64f), TextAlignmentOptions.Right, new Vector2(1f, 0.5f), false);

        // ランク
        RectTransform rankRoot = CreatePanel("Rank", content, RankPosition, RankSize, accent);
        CanvasGroup rankGroup = rankRoot.gameObject.AddComponent<CanvasGroup>();
        CreateText("RankLabel", rankRoot, "RANK", 30f, accent,
            new Vector2(0f, 115f), new Vector2(260f, 50f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), true);
        RectTransform rankStamp = CreateRect("RankStamp", rankRoot, new Vector2(0f, -15f), new Vector2(260f, 240f));
        TMP_Text rankText = CreateText("RankText", rankStamp, "A", 200f, ValueColor,
            Vector2.zero, new Vector2(260f, 240f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), false);
        Image rankFlash = CreateImage("RankFlash", rankRoot, Vector2.zero, RankSize, new Color(1f, 1f, 1f, 0f));

        // ボタン
        RectTransform buttons = CreateRect("Buttons", content, new Vector2(0f, -340f), new Vector2(ButtonSize.x * 2f + 60f, ButtonSize.y));
        CanvasGroup buttonsGroup = buttons.gameObject.AddComponent<CanvasGroup>();
        HorizontalLayoutGroup layout = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 60f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        retryButton = CreateButton("RetryButton", buttons, "RETRY", accent);
        titleButton = CreateButton("TitleButton", buttons, "TITLE", accent);

        // フッター
        TMP_Text footer = CreateText("FooterText", content, "STATUS : ---", 22f, WithAlpha(accent, 0.7f),
            new Vector2(-880f, -475f), new Vector2(1200f, 40f), TextAlignmentOptions.Left, new Vector2(0f, 0.5f), true);

        SerializedObject serialized = new SerializedObject(view);
        serialized.FindProperty("_data").objectReferenceValue = data;
        serialized.FindProperty("_canvasGroup").objectReferenceValue = canvasGroup;
        serialized.FindProperty("_contentRoot").objectReferenceValue = content;
        serialized.FindProperty("_scanlines").objectReferenceValue = scanlines;
        serialized.FindProperty("_headerText").objectReferenceValue = header;
        serialized.FindProperty("_logText").objectReferenceValue = log;
        serialized.FindProperty("_footerText").objectReferenceValue = footer;
        serialized.FindProperty("_lineTop").objectReferenceValue = lineTop;
        serialized.FindProperty("_lineBottom").objectReferenceValue = lineBottom;
        serialized.FindProperty("_titleText").objectReferenceValue = title;
        serialized.FindProperty("_reasonText").objectReferenceValue = reason;
        serialized.FindProperty("_statsPanel").objectReferenceValue = statsPanel;
        serialized.FindProperty("_statsGroup").objectReferenceValue = statsGroup;
        SetRow(serialized.FindProperty("_plantRow"), plantRow);
        SetRow(serialized.FindProperty("_escapeRow"), escapeRow);
        SetRow(serialized.FindProperty("_enemyRow"), enemyRow);
        SetRow(serialized.FindProperty("_subTargetRow"), subTargetRow);
        SetRow(serialized.FindProperty("_clearBonusRow"), clearBonusRow);
        serialized.FindProperty("_subTargetHighlight").objectReferenceValue = subTargetHighlight;
        serialized.FindProperty("_scoreValue").objectReferenceValue = score;
        serialized.FindProperty("_rankRoot").objectReferenceValue = rankRoot;
        serialized.FindProperty("_rankGroup").objectReferenceValue = rankGroup;
        serialized.FindProperty("_rankStamp").objectReferenceValue = rankStamp;
        serialized.FindProperty("_rankText").objectReferenceValue = rankText;
        serialized.FindProperty("_rankFlash").objectReferenceValue = rankFlash;
        serialized.FindProperty("_buttonsGroup").objectReferenceValue = buttonsGroup;
        serialized.FindProperty("_firstSelectedButton").objectReferenceValue = retryButton.gameObject;
        SetGraphicArray(serialized.FindProperty("_accentGraphics"), AccentGraphics);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // 編集中にゲーム画面を隠さないよう、最初は透明にしておく（再生時も ResultScreenView が透明にする）
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        Undo.RegisterCreatedObjectUndo(canvas, "Create Result Screen");
        AccentGraphics.Clear();
        return view;
    }

    /// <summary>内訳の 1 行（ラベル・式・点）を作る。行ごとフェードできるよう CanvasGroup を付ける。</summary>
    private static RowParts CreateRow(RectTransform panel, int index, string label, Color accent, float fontSize)
    {
        string baseName = label.Replace(" ", string.Empty);
        RectTransform row = CreateRect(baseName + "Row", panel, new Vector2(0f, GetRowY(index)), new Vector2(StatsPanelSize.x, ROW_HEIGHT));
        CanvasGroup group = row.gameObject.AddComponent<CanvasGroup>();

        CreateText(baseName + "Label", row, label, fontSize, WithAlpha(accent, 0.9f),
            new Vector2(ROW_LABEL_X, 0f), new Vector2(420f, ROW_HEIGHT), TextAlignmentOptions.Left, new Vector2(0f, 0.5f), true);

        TMP_Text formula = CreateText(baseName + "Formula", row, "---", fontSize, ValueColor,
            new Vector2(ROW_FORMULA_X, 0f), new Vector2(520f, ROW_HEIGHT), TextAlignmentOptions.Left, new Vector2(0f, 0.5f), false);

        TMP_Text points = CreateText(baseName + "Points", row, "+0", fontSize + 4f, ValueColor,
            new Vector2(ROW_POINTS_X, 0f), new Vector2(320f, ROW_HEIGHT), TextAlignmentOptions.Right, new Vector2(1f, 0.5f), false);

        // 演出中に点をふくらませるので、真ん中ではなく右端を軸にして、右に揃ったままふくらむようにする
        return new RowParts { Group = group, Formula = formula, Points = points };
    }

    private static float GetRowY(int index)
    {
        return ROW_TOP_Y - index * ROW_HEIGHT;
    }

    private static void SetRow(SerializedProperty property, RowParts parts)
    {
        property.FindPropertyRelative("Group").objectReferenceValue = parts.Group;
        property.FindPropertyRelative("Formula").objectReferenceValue = parts.Formula;
        property.FindPropertyRelative("Points").objectReferenceValue = parts.Points;
    }

    /// <summary>半透明の板と、色付きの枠線で囲んだパネルを作る。</summary>
    private static RectTransform CreatePanel(string name, Transform parent, Vector2 position, Vector2 size, Color accent)
    {
        RectTransform panel = CreateRect(name, parent, position, size);
        Image background = panel.gameObject.AddComponent<Image>();
        background.color = PanelColor;
        background.raycastTarget = false;

        Color border = WithAlpha(accent, 0.7f);
        float halfWidth = size.x * 0.5f;
        float halfHeight = size.y * 0.5f;
        CreateBar("BorderTop", panel, new Vector2(0f, halfHeight), new Vector2(size.x, BORDER_THICKNESS), border);
        CreateBar("BorderBottom", panel, new Vector2(0f, -halfHeight), new Vector2(size.x, BORDER_THICKNESS), border);
        CreateBar("BorderLeft", panel, new Vector2(-halfWidth, 0f), new Vector2(BORDER_THICKNESS, size.y), border);
        CreateBar("BorderRight", panel, new Vector2(halfWidth, 0f), new Vector2(BORDER_THICKNESS, size.y), border);

        return panel;
    }

    /// <summary>画面の四隅に L 字のブラケットを置く。</summary>
    private static void CreateCorners(Transform parent, Color accent)
    {
        Color color = WithAlpha(accent, 0.8f);
        Vector2 inset = new Vector2(920f, 510f);

        for (int i = 0; i < 4; i++)
        {
            float signX = i % 2 == 0 ? -1f : 1f;
            float signY = i < 2 ? 1f : -1f;
            Vector2 corner = new Vector2(inset.x * signX, inset.y * signY);

            CreateBar("CornerH" + i, parent, corner + new Vector2(-signX * CORNER_LENGTH * 0.5f, 0f), new Vector2(CORNER_LENGTH, BORDER_THICKNESS), color);
            CreateBar("CornerV" + i, parent, corner + new Vector2(0f, -signY * CORNER_LENGTH * 0.5f), new Vector2(BORDER_THICKNESS, CORNER_LENGTH), color);
        }
    }

    private static RawImage CreateScanlines(Transform parent, Color accent)
    {
        RectTransform rect = CreateStretch("Scanlines", parent);
        RawImage scanlines = rect.gameObject.AddComponent<RawImage>();
        scanlines.color = WithAlpha(accent, 0.06f);
        scanlines.raycastTarget = false;
        AccentGraphics.Add(scanlines);
        return scanlines;
    }

    private static Button CreateButton(string name, Transform parent, string text, Color accent)
    {
        RectTransform rect = CreateRect(name, parent, Vector2.zero, ButtonSize);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        // 選ばれたボタンだけホログラムの色で光らせる
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonNormalColor;
        colors.highlightedColor = accent;
        colors.selectedColor = accent;
        colors.pressedColor = accent * 0.8f;
        colors.colorMultiplier = 1f;
        button.colors = colors;

        CreateBar("BorderTop", rect, new Vector2(0f, ButtonSize.y * 0.5f), new Vector2(ButtonSize.x, 2f), accent);
        CreateBar("BorderBottom", rect, new Vector2(0f, -ButtonSize.y * 0.5f), new Vector2(ButtonSize.x, 2f), accent);

        TMP_Text label = CreateText("Label", rect, text, 40f, ValueColor,
            Vector2.zero, ButtonSize, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), false);
        label.characterSpacing = 6f;

        // 選択中のボタンを少し大きくする
        rect.gameObject.AddComponent<SelectableScaler>();
        return button;
    }

    private static TMP_Text CreateText(string name, Transform parent, string text, float fontSize, Color color,
        Vector2 position, Vector2 size, TextAlignmentOptions alignment, Vector2 pivot, bool isAccent)
    {
        RectTransform rect = CreateRect(name, parent, position, size);
        rect.pivot = pivot;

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

        if (isAccent)
        {
            AccentGraphics.Add(label);
        }

        return label;
    }

    private static RectTransform CreateBar(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        Image image = CreateImage(name, parent, position, size, color);
        AccentGraphics.Add(image);
        return image.rectTransform;
    }

    private static Image CreateImage(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = CreateRect(name, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void CreateFullScreenImage(string name, Transform parent, Color color)
    {
        RectTransform rect = CreateStretch(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
    }

    private static RectTransform CreateStretch(string name, Transform parent)
    {
        RectTransform rect = CreateRect(name, parent, Vector2.zero, Vector2.zero);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject uiObject = new GameObject(name, typeof(RectTransform));
        uiObject.transform.SetParent(parent, false);
        uiObject.layer = parent.gameObject.layer;

        RectTransform rect = (RectTransform)uiObject.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static GameObject CreateCanvas(string name)
    {
        GameObject canvasObject = new GameObject(
            name,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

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

    private static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null)
        {
            return;
        }

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        // キーボード・ゲームパッドでもボタンを選べるように、標準の UI 操作を入れておく
        eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        Undo.RegisterCreatedObjectUndo(eventSystem, "Create EventSystem");
    }

    private static void SetReference(Object target, string propertyName, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);

        if (property == null)
        {
            Debug.LogWarning($"[{nameof(ResultScreenSetupMenu)}] {target.GetType().Name} に {propertyName} が無い。", target);
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }

    private static void SetGraphicArray(SerializedProperty property, List<Graphic> values)
    {
        property.arraySize = values.Count;

        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        return new Color(color.r, color.g, color.b, alpha);
    }

    // ==========================================
    // Nested Types
    // ==========================================

    /// <summary>CreateRow で作った 1 行ぶんの部品。</summary>
    private struct RowParts
    {
        public CanvasGroup Group;
        public TMP_Text Formula;
        public TMP_Text Points;
    }
}
