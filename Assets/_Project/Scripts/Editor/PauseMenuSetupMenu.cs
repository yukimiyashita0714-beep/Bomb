using System.Collections.Generic;
using Bomb.Core;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 開いているシーンにポーズメニューをメニュー1回で組むエディタ拡張。
/// Bomb/UI/Pause Menu : PauseCanvas を作り、GameOverUI・BombEvent・GameTimer・カメラ入力とつなぐ。
/// 見た目は白と水色の「グリッチ」風（細い線、砂嵐、色ずれした PAUSED、ときどき画面がずれる）。
/// 後ろのゲーム画面は真っ黒な背景で隠し、SF の画面のような格子・走査線・四隅の枠（SfFrame）を重ねる。
/// SfFrame を非アクティブにすると、ただの黒い板になる。
/// 何度実行しても、前に作ったものは消してから作り直すので重複しない。
/// ボタンは RESUME / RETRY / OPTIONS / TITLE。OPTIONS の設定画面（OptionsMenu）も同じ見た目で作る。
/// </summary>
public static class PauseMenuSetupMenu
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/UI/Pause Menu";
    private const string DIALOG_TITLE = "Pause Menu Setup";

    private const string PAUSE_NAME = "PauseCanvas";
    private const string FONT_PATH = "Assets/_Project/Fonts/Orbitron-VariableFont_wght SDF.asset";

    /// <summary>ゲームオーバー画面（100）とリザルト画面（120）より下に出す。両方出ることはないが、念のため後ろにする。</summary>
    private const int SORTING_ORDER = 90;

    private const float MENU_WIDTH = 900f;
    private const float CONTENT_LEFT = 120f;
    private const float BUTTON_TOP = -500f;
    private const float BUTTON_SPACING = 96f;
    private const float LINE_THICKNESS = 2f;
    private const int GLITCH_BAR_COUNT = 6;

    /// <summary>四隅の枠を画面の端からどれだけ内側に置くか（UI のピクセル）。</summary>
    private const float FRAME_MARGIN = 36f;
    private const float CORNER_LENGTH = 120f;
    private const float CORNER_THICKNESS = 4f;

    /// <summary>角の枠と上下の線のすき間（UI のピクセル）。</summary>
    private const float EDGE_GAP = 16f;

    /// <summary>ポーズ中に止めたいカメラ入力の型名。Cinemachine 2 / 3 のどちらでも拾えるよう名前で探す。</summary>
    private static readonly string[] CameraInputTypeNames =
    {
        "CinemachineInputAxisController",
        "CinemachineInputProvider",
    };

    private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
    private static readonly Vector2 ButtonSize = new Vector2(560f, 76f);
    private static readonly Vector2 InfoPanelSize = new Vector2(540f, 300f);

    private static readonly Color AccentColor = new Color(0.25f, 0.9f, 1f, 1f);
    private static readonly Color GhostBlueColor = new Color(0.15f, 0.45f, 1f, 0.75f);
    // 砂嵐の後ろにゲーム画面が透けないよう、不透明（100%）にしている
    private static readonly Color BackgroundColor = new Color(0.03f, 0.01f, 0.04f, 1f);
    private static readonly Color GridColor = new Color(0.25f, 0.9f, 1f, 0.07f);
    private static readonly Color ScanlineColor = new Color(0f, 0f, 0f, 0.45f);
    // ボタンや情報パネルの下に敷く黒い背景。ノイズが透けて文字が読みにくくならないよう 75% にしている
    private static readonly Color PanelBackColor = new Color(0f, 0f, 0f, 0.75f);
    private static readonly Color ButtonNormalColor = PanelBackColor;
    private static readonly Color LineColor = new Color(1f, 1f, 1f, 0.45f);
    private static readonly Color SubTextColor = new Color(0.78f, 0.76f, 0.82f, 1f);
    private static readonly Color ValueColor = new Color(0.96f, 0.95f, 0.98f, 1f);

    private static TMP_FontAsset _font;

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    private static void SetupPauseMenu()
    {
        if (Object.FindFirstObjectByType<PlayerInputReceiver>(FindObjectsInactive.Include) == null
            && !EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                "開いているシーンにプレイヤーが見当たらない。ゲームのシーン（Sc_Main など）以外でも作ってよいか？",
                "作る",
                "やめる"))
        {
            return;
        }

        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);

        RemoveOldPauseMenus();
        EnsureEventSystem();

        GameObject canvas = CreateCanvas(PAUSE_NAME);
        CanvasGroup canvasGroup = canvas.AddComponent<CanvasGroup>();
        PauseMenuUI pauseMenuUI = canvas.AddComponent<PauseMenuUI>();

        // 閉じるときにブラウン管のようにまとめてつぶす画面全体
        RectTransform screen = (RectTransform)CreateUIObject("Screen", canvas.transform).transform;
        Stretch(screen);

        Stretch(CreateImage("Background", screen, BackgroundColor).rectTransform);
        RawImage noise = CreateNoise(screen);
        CreateSfFrame(screen, out RawImage grid, out RawImage scanlines);

        // グリッチでまとめて横にずらす中身
        GameObject contentObject = CreateUIObject("Content", screen);
        RectTransform content = (RectTransform)contentObject.transform;
        Stretch(content);

        // 左のメニュー
        RectTransform sidePanel = CreateMenuGroup(content);
        TMP_Text title = BuildMenuHeader(sidePanel, out List<Object> titleGhosts);

        // 左のメニューは OPTIONS を開いている間だけ隠すので、まとめて消せるようにしておく
        sidePanel.gameObject.AddComponent<CanvasGroup>();

        Button resumeButton = CreateButton("ResumeButton", sidePanel, "RESUME", "01", 0);
        Button retryButton = CreateButton("RetryButton", sidePanel, "RETRY", "02", 1);
        Button optionsButton = CreateButton("OptionsButton", sidePanel, "OPTIONS", "03", 2);
        Button titleButton = CreateButton("TitleButton", sidePanel, "TITLE", "04", 3);
        SetVerticalNavigation(resumeButton, retryButton, optionsButton, titleButton);

        UnityEventTools.AddPersistentListener(resumeButton.onClick, pauseMenuUI.Resume);
        UnityEventTools.AddPersistentListener(retryButton.onClick, pauseMenuUI.OnRetry);
        UnityEventTools.AddPersistentListener(optionsButton.onClick, pauseMenuUI.OnOpenOptions);
        UnityEventTools.AddPersistentListener(titleButton.onClick, pauseMenuUI.OnBackToTitle);

        // OPTIONS で開く設定画面（ふだんは隠しておく）
        CanvasGroup optionsPanel = CreateOptionsPanel(content, out Button cameraShakeButton, out TMP_Text cameraShakeValue, out Button backButton);
        UnityEventTools.AddPersistentListener(cameraShakeButton.onClick, pauseMenuUI.OnToggleCameraShake);
        UnityEventTools.AddPersistentListener(backButton.onClick, pauseMenuUI.OnCloseOptions);

        TMP_Text hint = CreateText("HintText", sidePanel, "ESC / START : RESUME", 22f, SubTextColor, TextAlignmentOptions.Left);
        Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(CONTENT_LEFT, 70f), new Vector2(600f, 40f));

        // 右のミッション情報
        RectTransform infoPanel = CreateInfoPanel(content, out TMP_Text statusText, out Image lamp);
        CanvasGroup infoGroup = infoPanel.gameObject.AddComponent<CanvasGroup>();

        List<Object> glitchBars = CreateGlitchBars(content);

        TMP_Text version = CreateText("VersionText", content, "GRENADIER.EXE  //  BUILD TEAM-A", 20f, SubTextColor, TextAlignmentOptions.Right);
        Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-60f, 50f), new Vector2(800f, 40f));

        SerializedObject serialized = new SerializedObject(pauseMenuUI);
        serialized.FindProperty("_canvasGroup").objectReferenceValue = canvasGroup;
        serialized.FindProperty("_firstSelectedButton").objectReferenceValue = resumeButton.gameObject;
        serialized.FindProperty("_gameOverUI").objectReferenceValue =
            Object.FindFirstObjectByType<GameOverUI>(FindObjectsInactive.Include);
        // PauseMenuUI 側のフィールド名は _bombEvent。名前が違うと null が返ってメニューが途中で止まる。
        serialized.FindProperty("_bombEvent").objectReferenceValue =
            Object.FindFirstObjectByType<BombEvent>(FindObjectsInactive.Include);
        serialized.FindProperty("_gameTimer").objectReferenceValue =
            Object.FindFirstObjectByType<GameTimer>(FindObjectsInactive.Include);
        SetObjectArray(serialized.FindProperty("_disableWhilePaused"), FindCameraInputs());
        // いちばん手前に置く、閉じるときに白く光らせる板（ふだんは透明）
        Image powerOffFlash = CreateImage("PowerOffFlash", screen, new Color(1f, 1f, 1f, 0f));
        Stretch(powerOffFlash.rectTransform);

        serialized.FindProperty("_noise").objectReferenceValue = noise;
        serialized.FindProperty("_screenRoot").objectReferenceValue = screen;
        serialized.FindProperty("_powerOffFlash").objectReferenceValue = powerOffFlash;
        serialized.FindProperty("_gridOverlay").objectReferenceValue = grid;
        serialized.FindProperty("_scanlineOverlay").objectReferenceValue = scanlines;
        serialized.FindProperty("_contentRoot").objectReferenceValue = content;
        serialized.FindProperty("_sidePanel").objectReferenceValue = sidePanel;
        serialized.FindProperty("_infoPanel").objectReferenceValue = infoGroup;
        serialized.FindProperty("_titleText").objectReferenceValue = title;
        SetObjectArray(serialized.FindProperty("_titleGhosts"), titleGhosts);
        SetObjectArray(serialized.FindProperty("_glitchBars"), glitchBars);
        serialized.FindProperty("_statusText").objectReferenceValue = statusText;
        serialized.FindProperty("_standbyLamp").objectReferenceValue = lamp;
        SetObjectArray(serialized.FindProperty("_buttonItems"), new List<Object>
        {
            resumeButton.transform,
            retryButton.transform,
            optionsButton.transform,
            titleButton.transform,
        });
        serialized.FindProperty("_optionsPanel").objectReferenceValue = optionsPanel;
        serialized.FindProperty("_optionsFirstSelected").objectReferenceValue = cameraShakeButton.gameObject;
        serialized.FindProperty("_optionsButton").objectReferenceValue = optionsButton.gameObject;
        serialized.FindProperty("_cameraShakeValueText").objectReferenceValue = cameraShakeValue;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // 編集中にゲーム画面を隠さないよう、最初は透明にしておく（再生時も PauseMenuUI が透明にする）
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        Undo.RegisterCreatedObjectUndo(canvas, "Create Pause Menu");
        EditorSceneManager.MarkSceneDirty(canvas.scene);
        Selection.activeGameObject = canvas;

        EditorUtility.DisplayDialog(
            DIALOG_TITLE,
            "グリッチ風のポーズメニューを作った。再生中に Esc（ゲームパッドは START）で開閉できる。\n" +
            "演出の速さやグリッチの頻度は PauseMenuUI の Animation の項目で変えられる。\n" +
            "OPTIONS では被弾したときの画面揺れの ON / OFF を切り替えられる。\n" +
            "見た目を確認したいときは PauseCanvas の CanvasGroup の Alpha を 1 にする（確認後は 0 に戻す）。\n" +
            "シーンを保存してほしい。",
            "OK");
    }

    /// <summary>左側に、メニューをまとめる透明な枠を置く。左の辺に細い白線と水色の印を引く。</summary>
    private static RectTransform CreateMenuGroup(Transform parent)
    {
        RectTransform group = (RectTransform)CreateUIObject("Menu", parent).transform;
        group.anchorMin = new Vector2(0f, 0f);
        group.anchorMax = new Vector2(0f, 1f);
        group.pivot = new Vector2(0f, 0.5f);
        group.anchoredPosition = Vector2.zero;
        group.sizeDelta = new Vector2(MENU_WIDTH, 0f);

        Image line = CreateImage("SideLine", group, LineColor);
        PlaceTopLeft(line.rectTransform, new Vector2(CONTENT_LEFT - 40f, -540f), new Vector2(LINE_THICKNESS, 760f));

        Image mark = CreateImage("SideMark", group, AccentColor);
        PlaceTopLeft(mark.rectTransform, new Vector2(CONTENT_LEFT - 44f, -170f), new Vector2(10f, 60f));

        return group;
    }

    /// <summary>「/// SIGNAL INTERRUPTED」・色ずれした PAUSED・下線・エラー文を置き、PAUSED の文字を返す。</summary>
    private static TMP_Text BuildMenuHeader(RectTransform group, out List<Object> titleGhosts)
    {
        TMP_Text header = CreateText("HeaderText", group, "/// SIGNAL INTERRUPTED", 24f, AccentColor, TextAlignmentOptions.Left);
        header.characterSpacing = 6f;
        PlaceTopLeft(header.rectTransform, new Vector2(CONTENT_LEFT, -150f), new Vector2(700f, 40f));

        // 後ろに重ねる色ずれ用の文字を先に作る（あとから作ったものほど手前に出る）
        Vector2 titlePosition = new Vector2(CONTENT_LEFT - 8f, -265f);
        Vector2 titleSize = new Vector2(780f, 180f);
        titleGhosts = new List<Object>
        {
            CreateTitle("TitleGhostLightBlue", group, new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.85f), titlePosition, titleSize),
            CreateTitle("TitleGhostDeepBlue", group, GhostBlueColor, titlePosition, titleSize),
        };
        TMP_Text title = CreateTitle("TitleText", group, ValueColor, titlePosition, titleSize);

        Image underline = CreateImage("Underline", group, LineColor);
        PlaceTopLeft(underline.rectTransform, new Vector2(CONTENT_LEFT, -365f), new Vector2(560f, LINE_THICKNESS));

        Image underlineMark = CreateImage("UnderlineMark", group, AccentColor);
        PlaceTopLeft(underlineMark.rectTransform, new Vector2(CONTENT_LEFT, -365f), new Vector2(90f, 6f));

        TMP_Text sub = CreateText("SubText", group, "ERR_0x7F  //  GAME PROCESS HALTED", 24f, SubTextColor, TextAlignmentOptions.Left);
        sub.characterSpacing = 4f;
        PlaceTopLeft(sub.rectTransform, new Vector2(CONTENT_LEFT, -405f), new Vector2(700f, 40f));

        return title;
    }

    private static TMP_Text CreateTitle(string name, RectTransform parent, Color color, Vector2 position, Vector2 size)
    {
        TMP_Text title = CreateText(name, parent, "PAUSED", 160f, color, TextAlignmentOptions.Left);
        title.characterSpacing = 6f;
        PlaceTopLeft(title.rectTransform, position, size);
        return title;
    }

    /// <summary>
    /// メニューのボタンを作る。ふだんは細い線だけで、選ばれると水色で塗られる。
    /// 選ばれたときに右へずれる動きは PauseMenuUI が行う。
    /// </summary>
    private static Button CreateButton(string name, RectTransform panel, string text, string index, int order)
    {
        Image image = CreateImage(name, panel, Color.white);
        image.raycastTarget = true;
        PlaceTopLeft(image.rectTransform, new Vector2(CONTENT_LEFT, BUTTON_TOP - BUTTON_SPACING * order), ButtonSize);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        ColorBlock colors = button.colors;
        colors.normalColor = ButtonNormalColor;
        colors.highlightedColor = AccentColor;
        colors.selectedColor = AccentColor;
        colors.pressedColor = AccentColor * 0.8f;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.05f;
        button.colors = colors;

        RectTransform rect = image.rectTransform;

        Image lineTop = CreateImage("LineTop", rect, LineColor);
        Place(lineTop.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(ButtonSize.x, 1f));
        Image lineBottom = CreateImage("LineBottom", rect, LineColor);
        Place(lineBottom.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(ButtonSize.x, 1f));

        TMP_Text indexText = CreateText("Index", rect, "[" + index + "]", 22f, ValueColor, TextAlignmentOptions.Left);
        Stretch(indexText.rectTransform);
        indexText.margin = new Vector4(22f, 0f, 0f, 0f);
        indexText.alpha = 0.6f;

        TMP_Text label = CreateText("Label", rect, text, 40f, ValueColor, TextAlignmentOptions.Left);
        Stretch(label.rectTransform);
        label.margin = new Vector4(90f, 0f, 0f, 0f);
        label.characterSpacing = 6f;

        TMP_Text arrow = CreateText("Arrow", rect, "_>", 28f, ValueColor, TextAlignmentOptions.Right);
        Stretch(arrow.rectTransform);
        arrow.margin = new Vector4(0f, 0f, 24f, 0f);
        arrow.alpha = 0.6f;

        return button;
    }

    /// <summary>
    /// OPTIONS で開く設定画面を、左のメニューと同じ場所・同じ見た目で作る。
    /// 「CAMERA SHAKE」（押すたびに ON / OFF）と「BACK」を並べる。ふだんは透明にして隠しておく。
    /// </summary>
    private static CanvasGroup CreateOptionsPanel(Transform parent, out Button cameraShakeButton, out TMP_Text cameraShakeValue, out Button backButton)
    {
        RectTransform panel = CreateMenuGroup(parent);
        panel.gameObject.name = "OptionsMenu";

        TMP_Text header = CreateText("HeaderText", panel, "/// SYSTEM CONFIG", 24f, AccentColor, TextAlignmentOptions.Left);
        header.characterSpacing = 6f;
        PlaceTopLeft(header.rectTransform, new Vector2(CONTENT_LEFT, -150f), new Vector2(700f, 40f));

        TMP_Text title = CreateText("TitleText", panel, "OPTIONS", 120f, ValueColor, TextAlignmentOptions.Left);
        title.characterSpacing = 6f;
        PlaceTopLeft(title.rectTransform, new Vector2(CONTENT_LEFT - 8f, -265f), new Vector2(780f, 180f));

        Image underline = CreateImage("Underline", panel, LineColor);
        PlaceTopLeft(underline.rectTransform, new Vector2(CONTENT_LEFT, -365f), new Vector2(560f, LINE_THICKNESS));

        Image underlineMark = CreateImage("UnderlineMark", panel, AccentColor);
        PlaceTopLeft(underlineMark.rectTransform, new Vector2(CONTENT_LEFT, -365f), new Vector2(90f, 6f));

        cameraShakeButton = CreateButton("CameraShakeButton", panel, "CAMERA SHAKE", "01", 0);

        // 右端の「_>」を、ON / OFF を出す場所として使う
        cameraShakeValue = cameraShakeButton.transform.Find("Arrow").GetComponent<TMP_Text>();
        cameraShakeValue.text = "ON";
        cameraShakeValue.fontSize = 34f;
        cameraShakeValue.alpha = 1f;

        // 「CAMERA SHAKE」はほかのボタンより長く、右の ON / OFF と重なるので少し小さくする
        TMP_Text cameraShakeLabel = cameraShakeButton.transform.Find("Label").GetComponent<TMP_Text>();
        cameraShakeLabel.fontSize = 30f;
        cameraShakeLabel.characterSpacing = 2f;

        backButton = CreateButton("BackButton", panel, "BACK", "02", 1);
        SetVerticalNavigation(cameraShakeButton, backButton);

        TMP_Text hint = CreateText("HintText", panel, "ESC / START : BACK", 22f, SubTextColor, TextAlignmentOptions.Left);
        Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0.5f), new Vector2(CONTENT_LEFT, 70f), new Vector2(600f, 40f));

        CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    /// <summary>右側に、細い白線で囲んだミッション情報のパネルを置く。</summary>
    private static RectTransform CreateInfoPanel(Transform parent, out TMP_Text statusText, out Image lamp)
    {
        RectTransform panel = (RectTransform)CreateUIObject("InfoPanel", parent).transform;
        Place(panel, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-140f, 120f), InfoPanelSize);

        Image back = CreateImage("Back", panel, PanelBackColor);
        Stretch(back.rectTransform);

        CreateOutline(panel, InfoPanelSize);

        TMP_Text header = CreateText("HeaderText", panel, "SYS.STATUS", 24f, AccentColor, TextAlignmentOptions.Left);
        header.characterSpacing = 6f;
        PlaceTopLeft(header.rectTransform, new Vector2(32f, -38f), new Vector2(300f, 40f));

        lamp = CreateImage("HoldLamp", panel, AccentColor);
        PlaceTopLeft(lamp.rectTransform, new Vector2(InfoPanelSize.x - 140f, -38f), new Vector2(12f, 12f));

        TMP_Text hold = CreateText("HoldText", panel, "HOLD", 22f, AccentColor, TextAlignmentOptions.Left);
        hold.characterSpacing = 4f;
        PlaceTopLeft(hold.rectTransform, new Vector2(InfoPanelSize.x - 118f, -38f), new Vector2(110f, 40f));

        Image divider = CreateImage("Divider", panel, LineColor);
        PlaceTopLeft(divider.rectTransform, new Vector2(32f, -72f), new Vector2(InfoPanelSize.x - 64f, 1f));

        statusText = CreateText("StatusText", panel,
            "ELAPSED<pos=55%>00:00\nTIME LEFT<pos=55%>00:00\nUNIT<pos=55%>TEAM A\nSTATUS<pos=55%>SUSPENDED",
            24f, ValueColor, TextAlignmentOptions.TopLeft);
        statusText.lineSpacing = 30f;

        // 上の辺を基準に置く。中央基準だと、高さの半分だけ上にはみ出して見出しと重なる
        Place(statusText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -92f), new Vector2(InfoPanelSize.x - 64f, 190f));

        return panel;
    }

    /// <summary>四辺に細い白線を引く。</summary>
    private static void CreateOutline(RectTransform parent, Vector2 size)
    {
        Image top = CreateImage("OutlineTop", parent, LineColor);
        Place(top.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x, LINE_THICKNESS));
        Image bottom = CreateImage("OutlineBottom", parent, LineColor);
        Place(bottom.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size.x, LINE_THICKNESS));
        Image left = CreateImage("OutlineLeft", parent, LineColor);
        Place(left.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(LINE_THICKNESS, size.y));
        Image right = CreateImage("OutlineRight", parent, LineColor);
        Place(right.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(LINE_THICKNESS, size.y));
    }

    /// <summary>グリッチのときだけ一瞬出る横長の帯を用意する。位置と大きさは PauseMenuUI がその場で決める。</summary>
    private static List<Object> CreateGlitchBars(Transform parent)
    {
        Color[] colors =
        {
            new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.7f),
            new Color(1f, 1f, 1f, 0.5f),
            GhostBlueColor,
        };

        List<Object> bars = new List<Object>();

        for (int i = 0; i < GLITCH_BAR_COUNT; i++)
        {
            Image bar = CreateImage("GlitchBar" + i, parent, colors[i % colors.Length]);
            Place(bar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 6f));
            bar.enabled = false;
            bars.Add(bar);
        }

        return bars;
    }

    private static RawImage CreateNoise(Transform parent)
    {
        GameObject noiseObject = CreateUIObject("Noise", parent);
        RawImage noise = noiseObject.AddComponent<RawImage>();
        noise.color = new Color(1f, 1f, 1f, 0.05f);
        noise.raycastTarget = false;
        Stretch(noise.rectTransform);
        return noise;
    }

    /// <summary>
    /// SF の画面のような飾り（うすい格子・走査線・四隅の水色の角・上下の細い線・NO SIGNAL の文字）をまとめて置く。
    /// 格子と走査線の絵は PauseMenuUI が再生時に作る。グリッチではずらさないよう、Content の外に置く。
    /// </summary>
    private static void CreateSfFrame(Transform parent, out RawImage grid, out RawImage scanlines)
    {
        RectTransform frame = (RectTransform)CreateUIObject("SfFrame", parent).transform;
        Stretch(frame);

        grid = CreateRawImage("Grid", frame, GridColor);
        scanlines = CreateRawImage("Scanlines", frame, ScanlineColor);

        CreateCorner("CornerTopLeft", frame, new Vector2(0f, 1f));
        CreateCorner("CornerTopRight", frame, new Vector2(1f, 1f));
        CreateCorner("CornerBottomLeft", frame, new Vector2(0f, 0f));
        CreateCorner("CornerBottomRight", frame, new Vector2(1f, 0f));

        CreateEdgeLine("EdgeTop", frame, 1f);
        CreateEdgeLine("EdgeBottom", frame, 0f);

        TMP_Text signal = CreateText("SignalText", frame, "REC  CH-07  //  NO SIGNAL", 20f, AccentColor, TextAlignmentOptions.Right);
        Place(signal.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-(FRAME_MARGIN + 24f), -(FRAME_MARGIN + 30f)), new Vector2(600f, 40f));
    }

    /// <summary>corner（(0,1) なら左上）の角に、L 字の水色の枠を置く。</summary>
    private static void CreateCorner(string name, Transform parent, Vector2 corner)
    {
        // 角から画面の内側へ向かう向き
        Vector2 inward = new Vector2(corner.x < 0.5f ? 1f : -1f, corner.y < 0.5f ? 1f : -1f);
        Vector2 position = inward * FRAME_MARGIN;

        Image horizontal = CreateImage(name + "Horizontal", parent, AccentColor);
        Place(horizontal.rectTransform, corner, corner, position, new Vector2(CORNER_LENGTH, CORNER_THICKNESS));

        Image vertical = CreateImage(name + "Vertical", parent, AccentColor);
        Place(vertical.rectTransform, corner, corner, position, new Vector2(CORNER_THICKNESS, CORNER_LENGTH));
    }

    /// <summary>左右の角のあいだに細い白線を引く。anchorY が 1 なら上、0 なら下。</summary>
    private static void CreateEdgeLine(string name, Transform parent, float anchorY)
    {
        Image line = CreateImage(name, parent, LineColor);
        RectTransform rect = line.rectTransform;
        rect.anchorMin = new Vector2(0f, anchorY);
        rect.anchorMax = new Vector2(1f, anchorY);
        rect.pivot = new Vector2(0.5f, anchorY);
        rect.anchoredPosition = new Vector2(0f, anchorY > 0.5f ? -FRAME_MARGIN : FRAME_MARGIN);
        rect.sizeDelta = new Vector2(-2f * (FRAME_MARGIN + CORNER_LENGTH + EDGE_GAP), LINE_THICKNESS);
    }

    private static RawImage CreateRawImage(string name, Transform parent, Color color)
    {
        GameObject imageObject = CreateUIObject(name, parent);
        RawImage image = imageObject.AddComponent<RawImage>();
        image.color = color;
        image.raycastTarget = false;
        Stretch(image.rectTransform);
        return image;
    }

    /// <summary>前回までに作ったポーズメニューを消す。</summary>
    private static void RemoveOldPauseMenus()
    {
        PauseMenuUI[] oldUIs = Object.FindObjectsByType<PauseMenuUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (PauseMenuUI oldUI in oldUIs)
        {
            Undo.DestroyObjectImmediate(oldUI.gameObject);
        }
    }

    /// <summary>ポーズ中もマウスで視点が回らないよう、Cinemachine の入力コンポーネントを集める。</summary>
    private static List<Object> FindCameraInputs()
    {
        List<Object> found = new List<Object>();
        Behaviour[] behaviours = Object.FindObjectsByType<Behaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Behaviour behaviour in behaviours)
        {
            if (System.Array.IndexOf(CameraInputTypeNames, behaviour.GetType().Name) >= 0)
            {
                found.Add(behaviour);
            }
        }

        return found;
    }

    private static void SetObjectArray(SerializedProperty property, List<Object> values)
    {
        property.arraySize = values.Count;

        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    /// <summary>位置を直接決めているので、上下キーで迷わないよう移動先を明示しておく。</summary>
    private static void SetVerticalNavigation(params Selectable[] selectables)
    {
        for (int i = 0; i < selectables.Length; i++)
        {
            Navigation navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = selectables[(i - 1 + selectables.Length) % selectables.Length],
                selectOnDown = selectables[(i + 1) % selectables.Length],
            };
            selectables[i].navigation = navigation;
        }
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

    private static TMP_Text CreateText(string name, Transform parent, string text, float fontSize, Color color, TextAlignmentOptions alignment)
    {
        GameObject textObject = CreateUIObject(name, parent);
        TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();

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
        GameObject imageObject = CreateUIObject(name, parent);
        Image image = imageObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject uiObject = new GameObject(name, typeof(RectTransform));
        uiObject.transform.SetParent(parent, false);
        uiObject.layer = parent.gameObject.layer;
        return uiObject;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    /// <summary>親の左上を基準に、左の辺の中央を合わせて置く。</summary>
    private static void PlaceTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        Place(rect, new Vector2(0f, 1f), new Vector2(0f, 0.5f), position, size);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
