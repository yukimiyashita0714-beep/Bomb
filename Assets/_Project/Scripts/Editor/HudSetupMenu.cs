using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 開いているシーンの HP 表示（HpUI）とタイマー（TimerUI）を、リザルト画面と同じ SF のホログラム風に着せ替えるエディタ拡張。
/// Bomb/Setup/HUD (HP &amp; Timer) : 既存のオブジェクトは消さずに色・フォント・位置を整え、枠や目盛りを足す。
/// </summary>
/// <remarks>
/// アニメーション（AC_HpBar / AC_Timer）が名前で動かしているオブジェクトは名前を変えない。
/// HP の Frame / TextFrame はアニメーションが揺らす対象の名前なので、その名前でまとめ直す（今まで揺れていなかったのが揺れるようになる）。
/// 足した飾りは名前が "Hud" で始まる。何度実行しても、前に足した飾りは消してから作り直すので重複しない。
/// </remarks>
public static class HudSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/Setup/HUD (HP & Timer)";
    private const string DIALOG_TITLE = "HUD Setup";

    private const string DECOR_PREFIX = "Hud";
    private const string FONT_PATH = "Assets/_Project/Fonts/Orbitron-VariableFont_wght SDF.asset";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials";
    private const string GLOW_MATERIAL_PATH = MATERIAL_FOLDER + "/M_Hud_TextGlow.mat";

    private const float BORDER_THICKNESS = 2f;
    private const float SPINE_THICKNESS = 6f;
    private const float CORNER_LENGTH = 16f;
    private const int HP_SEGMENTS = 10;
    private const float GLOW_ALPHA = 0.35f;
    private const float GLOW_OUTER = 0.3f;

    // HP（Hp の左下の角が基準。アニメーションが Frame / TextFrame をこの位置に戻すので変えない）
    private static readonly Vector2 HpFramePosition = new Vector2(200f, 75f);
    private static readonly Vector2 HpFrameSize = new Vector2(340f, 46f);
    private static readonly Vector2 HpBarSize = new Vector2(312f, 20f);
    private static readonly Vector2 HpBarPosition = new Vector2(8f, 0f);
    private static readonly Vector2 HpTextFramePosition = new Vector2(100f, 125f);
    private static readonly Vector2 HpTextFrameSize = new Vector2(140f, 34f);

    // タイマー（Timer の上の辺の中央が基準。Image / Text / BombText / Timer の高さはアニメーションが決める）
    private static readonly Vector2 TimerPanelPosition = new Vector2(0f, -90f);
    /// <summary>爆弾を付けた後、アニメーションで Image が 320x100 までふくらむので、それが収まる大きさにする。</summary>
    private static readonly Vector2 TimerPanelSize = new Vector2(360f, 108f);
    private static readonly Vector2 TimerLabelSize = new Vector2(340f, 30f);
    private static readonly Vector2 TimerNumberSize = new Vector2(340f, 64f);

    /// <summary>ホログラムの色。リザルト画面のクリア色（ResultScreenData の初期値）とそろえる。</summary>
    private static readonly Color AccentColor = new Color(0.25f, 0.9f, 1f, 1f);
    private static readonly Color WarningColor = new Color(1f, 0.25f, 0.3f, 1f);
    private static readonly Color PanelColor = new Color(0.02f, 0.06f, 0.1f, 0.72f);
    private static readonly Color ValueColor = Color.white;

    /// <summary>爆弾を付けたときに色を変える Graphic を、組み立て中に集めておく。</summary>
    private static readonly List<Graphic> TimerAccentGraphics = new List<Graphic>();

    private static TMP_FontAsset _font;
    private static Material _glowMaterial;

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    private static void SetupHud()
    {
        HpUI hpUI = Object.FindFirstObjectByType<HpUI>(FindObjectsInactive.Include);
        TimerUI timerUI = Object.FindFirstObjectByType<TimerUI>(FindObjectsInactive.Include);

        if (hpUI == null && timerUI == null)
        {
            EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                "開いているシーンに HpUI も TimerUI も見当たらない。ゲームのシーン（Sc_Ship / Sc_Main など）で実行してほしい。",
                "OK");
            return;
        }

        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);
        _glowMaterial = LoadOrCreateGlowMaterial();

        List<string> messages = new List<string>();

        if (hpUI != null)
        {
            messages.Add(StyleHp(hpUI));
        }
        else
        {
            messages.Add("・HpUI が無いので HP は変えていない。");
        }

        if (timerUI != null)
        {
            messages.Add(StyleTimer(timerUI));
        }
        else
        {
            messages.Add("・TimerUI が無いのでタイマーは変えていない。");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        EditorUtility.DisplayDialog(
            DIALOG_TITLE,
            string.Join("\n", messages) + "\n\n" +
            "色は HpUI / TimerUI の Look の項目で変えられる。\n" +
            "元に戻したいときは Ctrl+Z（または保存前ならシーンを保存せずに開き直す）。\n" +
            "シーンを保存してほしい。",
            "OK");
    }

    // ------------------------------------------
    // HP
    // ------------------------------------------

    private static string StyleHp(HpUI hpUI)
    {
        Transform root = hpUI.transform;
        Undo.RegisterFullObjectHierarchyUndo(root.gameObject, "Style HP");
        RemoveDecorations(root);

        Image panel = FindComponent<Image>(root, "Image");
        Image labelBack = FindComponent<Image>(root, "Image (1)");
        TMP_Text label = FindComponent<TMP_Text>(root, "Text");
        Image maxValue = FindComponent<Image>(root, "MaxValue");
        Image value = FindComponent<Image>(root, "Value");

        if (panel == null || labelBack == null || label == null || maxValue == null || value == null)
        {
            return "・HP の子（Image / Image (1) / Text / MaxValue / Value）が見つからなかったので変えていない。";
        }

        // バーの枠（アニメーションが揺らす Frame にまとめる）
        RectTransform frame = GetOrCreateGroup(root, "Frame", HpFramePosition, HpFrameSize);
        Reparent(panel.rectTransform, frame);
        Stretch(panel.rectTransform);
        panel.color = PanelColor;
        panel.transform.SetSiblingIndex(0);

        Reparent(maxValue.rectTransform, frame);
        Place(maxValue.rectTransform, HpBarPosition, HpBarSize);
        maxValue.color = WithAlpha(WarningColor, 0.3f);

        Reparent(value.rectTransform, frame);
        Place(value.rectTransform, HpBarPosition, HpBarSize);
        value.color = AccentColor;

        CreateSegments(frame);
        CreateBar("HudBorderTop", frame, new Vector2(0f, HpFrameSize.y * 0.5f), new Vector2(HpFrameSize.x, BORDER_THICKNESS), WithAlpha(AccentColor, 0.7f));
        CreateBar("HudBorderBottom", frame, new Vector2(0f, -HpFrameSize.y * 0.5f), new Vector2(HpFrameSize.x, BORDER_THICKNESS), WithAlpha(AccentColor, 0.7f));
        CreateBar("HudSpine", frame, new Vector2(-HpFrameSize.x * 0.5f, 0f), new Vector2(SPINE_THICKNESS, HpFrameSize.y), AccentColor);
        CreateCornerTick(frame, HpFrameSize, WithAlpha(AccentColor, 0.9f));

        // 見出しのタブ（アニメーションが揺らす TextFrame にまとめる）
        RectTransform textFrame = GetOrCreateGroup(root, "TextFrame", HpTextFramePosition, HpTextFrameSize);
        Reparent(labelBack.rectTransform, textFrame);
        Stretch(labelBack.rectTransform);
        labelBack.color = WithAlpha(AccentColor, 0.15f);
        labelBack.transform.SetSiblingIndex(0);
        CreateBar("HudTabLine", textFrame, new Vector2(0f, -HpTextFrameSize.y * 0.5f), new Vector2(HpTextFrameSize.x, BORDER_THICKNESS), AccentColor);

        Reparent(label.rectTransform, textFrame);
        Stretch(label.rectTransform);
        StyleText(label, "HP", 22f, AccentColor, TextAlignmentOptions.Left, false);
        label.characterSpacing = 8f;
        label.margin = new Vector4(12f, 0f, 0f, 0f);

        TMP_Text valueText = CreateText("HudValueText", textFrame, "100", 22f, ValueColor, TextAlignmentOptions.Right, true);
        Stretch(valueText.rectTransform);
        valueText.margin = new Vector4(0f, 0f, 12f, 0f);

        SerializedObject serialized = new SerializedObject(hpUI);
        serialized.FindProperty("_hpValueText").objectReferenceValue = valueText;
        serialized.FindProperty("_useDangerColor").boolValue = true;
        serialized.FindProperty("_normalColor").colorValue = AccentColor;
        serialized.FindProperty("_dangerColor").colorValue = WarningColor;
        serialized.ApplyModifiedProperties();

        return "・HP を SF 風にした（数字の表示と、HP が少ないときの赤い点滅つき）。";
    }

    /// <summary>HP バーを 10 区切りに見せる細い線を置く。</summary>
    private static void CreateSegments(RectTransform frame)
    {
        float step = HpBarSize.x / HP_SEGMENTS;
        float left = HpBarPosition.x - HpBarSize.x * 0.5f;

        for (int i = 1; i < HP_SEGMENTS; i++)
        {
            Vector2 position = new Vector2(left + step * i, HpBarPosition.y);
            Image segment = CreateImage("HudSegment" + i, frame, position, new Vector2(2f, HpBarSize.y), PanelColor);
            segment.color = new Color(PanelColor.r, PanelColor.g, PanelColor.b, 0.9f);
        }
    }

    // ------------------------------------------
    // Timer
    // ------------------------------------------

    private static string StyleTimer(TimerUI timerUI)
    {
        Transform root = timerUI.transform;
        Undo.RegisterFullObjectHierarchyUndo(root.gameObject, "Style Timer");
        RemoveDecorations(root);
        TimerAccentGraphics.Clear();

        Image flash = FindComponent<Image>(root, "Image");
        TMP_Text label = FindComponent<TMP_Text>(root, "Text");
        TMP_Text bombLabel = FindComponent<TMP_Text>(root, "BombText");
        TMP_Text number = FindComponent<TMP_Text>(root, "Timer");

        if (flash == null || label == null || bombLabel == null || number == null)
        {
            return "・タイマーの子（Image / Text / BombText / Timer）が見つからなかったので変えていない。";
        }

        // 一番後ろに暗い板と枠を置く。Image は爆弾のときにアニメーションで白や赤に点滅するので、薄く重ねて光らせる役にする
        Image panel = CreateImage("HudPanel", root, TimerPanelPosition, TimerPanelSize, PanelColor);
        SetTopCenterAnchor(panel.rectTransform);
        panel.transform.SetSiblingIndex(0);

        flash.color = WithAlpha(AccentColor, 0.1f);

        RectTransform frame = panel.rectTransform;
        TimerAccentGraphics.Add(CreateBar("HudBorderTop", frame, new Vector2(0f, TimerPanelSize.y * 0.5f), new Vector2(TimerPanelSize.x, BORDER_THICKNESS), WithAlpha(AccentColor, 0.5f)));
        TimerAccentGraphics.Add(CreateBar("HudBorderBottom", frame, new Vector2(0f, -TimerPanelSize.y * 0.5f), new Vector2(TimerPanelSize.x, BORDER_THICKNESS), AccentColor));
        CreateBrackets(frame, TimerPanelSize, WithAlpha(AccentColor, 0.9f));

        // 上の小さい見出し。高さはアニメーションが決めるので、横の大きさと見た目だけ変える
        StyleText(label, "MISSION TIME", 18f, AccentColor, TextAlignmentOptions.Center, false);
        label.characterSpacing = 10f;
        SetWidth(label.rectTransform, TimerLabelSize);
        TimerAccentGraphics.Add(label);

        StyleText(bombLabel, "DETONATION IN", 18f, WarningColor, TextAlignmentOptions.Center, false);
        bombLabel.characterSpacing = 10f;
        SetWidth(bombLabel.rectTransform, TimerLabelSize);

        StyleText(number, number.text, 50f, ValueColor, TextAlignmentOptions.Center, true);
        number.characterSpacing = 4f;
        SetWidth(number.rectTransform, TimerNumberSize);

        // 前に置いた子より手前に出す
        flash.transform.SetSiblingIndex(1);

        SerializedObject serialized = new SerializedObject(timerUI);
        serialized.FindProperty("_useWarningColor").boolValue = true;
        serialized.FindProperty("_normalTextColor").colorValue = ValueColor;
        serialized.FindProperty("_warningTextColor").colorValue = WarningColor;
        serialized.FindProperty("_bombAccentColor").colorValue = WarningColor;
        SetGraphicArray(serialized.FindProperty("_accentGraphics"), TimerAccentGraphics);

        // グリッチ風にしていたときの色ずれ用の文字は上で消したので、つなぎ先も空にしておく
        serialized.FindProperty("_ghostTexts").arraySize = 0;
        serialized.ApplyModifiedProperties();
        TimerAccentGraphics.Clear();

        return "・タイマーを SF 風にした（残り 30 秒以下と爆弾を付けた後は赤くなる）。";
    }

    /// <summary>板の四隅に L 字のブラケットを置く。爆弾を付けたら赤くなるよう色変えの対象に入れる。</summary>
    private static void CreateBrackets(RectTransform parent, Vector2 size, Color color)
    {
        Vector2 half = size * 0.5f;

        for (int i = 0; i < 4; i++)
        {
            float signX = i % 2 == 0 ? -1f : 1f;
            float signY = i < 2 ? 1f : -1f;
            Vector2 corner = new Vector2(half.x * signX, half.y * signY);

            TimerAccentGraphics.Add(CreateBar("HudCornerH" + i, parent, corner + new Vector2(-signX * CORNER_LENGTH * 0.5f, 0f), new Vector2(CORNER_LENGTH, 3f), color));
            TimerAccentGraphics.Add(CreateBar("HudCornerV" + i, parent, corner + new Vector2(0f, -signY * CORNER_LENGTH * 0.5f), new Vector2(3f, CORNER_LENGTH), color));
        }
    }

    /// <summary>HP の枠の右上に小さな L 字を置く。</summary>
    private static void CreateCornerTick(RectTransform parent, Vector2 size, Color color)
    {
        Vector2 corner = size * 0.5f + new Vector2(4f, 4f);
        CreateBar("HudCornerH", parent, corner + new Vector2(-CORNER_LENGTH * 0.5f, 0f), new Vector2(CORNER_LENGTH, 3f), color);
        CreateBar("HudCornerV", parent, corner + new Vector2(0f, -CORNER_LENGTH * 0.5f), new Vector2(3f, CORNER_LENGTH), color);
    }

    // ------------------------------------------
    // 共通
    // ------------------------------------------

    /// <summary>前回このメニューで足した飾り（名前が Hud で始まるもの）を消す。</summary>
    private static void RemoveDecorations(Transform root)
    {
        List<GameObject> targets = new List<GameObject>();

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child != root && child.name.StartsWith(DECOR_PREFIX))
            {
                targets.Add(child.gameObject);
            }
        }

        foreach (GameObject target in targets)
        {
            // 親を先に消していると、子はもう消えている
            if (target != null)
            {
                Undo.DestroyObjectImmediate(target);
            }
        }
    }

    /// <summary>root の子孫から名前で探す。同じ名前があれば浅い方を優先する。</summary>
    private static T FindComponent<T>(Transform root, string name) where T : Component
    {
        Queue<Transform> queue = new Queue<Transform>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            Transform current = queue.Dequeue();

            foreach (Transform child in current)
            {
                if (child.name == name && child.TryGetComponent(out T component))
                {
                    return component;
                }

                queue.Enqueue(child);
            }
        }

        return null;
    }

    /// <summary>root の直下に、まとめ役の空オブジェクトを用意する（前回作ったものがあれば使い回す）。</summary>
    private static RectTransform GetOrCreateGroup(Transform root, string name, Vector2 position, Vector2 size)
    {
        Transform existing = root.Find(name);
        RectTransform group = existing != null ? (RectTransform)existing : CreateRect(name, root, position, size);

        group.anchorMin = Vector2.zero;
        group.anchorMax = Vector2.zero;
        group.pivot = new Vector2(0.5f, 0.5f);
        group.anchoredPosition = position;
        group.sizeDelta = size;
        return group;
    }

    private static void Reparent(RectTransform target, Transform parent)
    {
        if (target.parent != parent)
        {
            Undo.SetTransformParent(target, parent, "Style HUD");
        }
    }

    private static void StyleText(TMP_Text text, string value, float fontSize, Color color, TextAlignmentOptions alignment, bool isGlow)
    {
        ApplyFont(text, isGlow);
        text.text = value;
        text.fontSize = fontSize;
        text.enableAutoSizing = false;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
    }

    private static TMP_Text CreateText(string name, Transform parent, string value, float fontSize, Color color, TextAlignmentOptions alignment, bool isGlow)
    {
        RectTransform rect = CreateRect(name, parent, Vector2.zero, Vector2.zero);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        StyleText(text, value, fontSize, color, alignment, isGlow);
        return text;
    }

    private static void ApplyFont(TMP_Text text, bool isGlow)
    {
        if (_font == null)
        {
            return;
        }

        text.font = _font;
        text.fontSharedMaterial = isGlow && _glowMaterial != null ? _glowMaterial : _font.material;
    }

    /// <summary>
    /// 数字を光らせる TextMeshPro のマテリアルを用意する。
    /// フォントのマテリアルを直接いじると、同じフォントを使う全部の文字が光ってしまうので、コピーを作る。
    /// </summary>
    private static Material LoadOrCreateGlowMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MATERIAL_PATH);

        if (material != null || _font == null)
        {
            return material;
        }

        if (!AssetDatabase.IsValidFolder(MATERIAL_FOLDER))
        {
            AssetDatabase.CreateFolder("Assets/_Project", "Materials");
        }

        material = new Material(_font.material);

        if (material.HasProperty(ShaderUtilities.ID_GlowColor))
        {
            material.EnableKeyword(ShaderUtilities.Keyword_Glow);
            // 爆弾を付けて数字が赤くなっても合うよう、光は色を付けずに白にする
            material.SetColor(ShaderUtilities.ID_GlowColor, WithAlpha(Color.white, GLOW_ALPHA));
            material.SetFloat(ShaderUtilities.ID_GlowOuter, GLOW_OUTER);
        }

        AssetDatabase.CreateAsset(material, GLOW_MATERIAL_PATH);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static Image CreateBar(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        return CreateImage(name, parent, position, size, color);
    }

    private static Image CreateImage(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = CreateRect(name, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject uiObject = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(uiObject, "Style HUD");
        uiObject.transform.SetParent(parent, false);
        uiObject.layer = parent.gameObject.layer;

        RectTransform rect = (RectTransform)uiObject.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    /// <summary>タイマーの子はどれも Timer の上の辺の中央に合わせてあるので、それにそろえる。</summary>
    private static void SetTopCenterAnchor(RectTransform rect)
    {
        Vector2 position = rect.anchoredPosition;
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
    }

    /// <summary>高さの位置はアニメーションに任せ、横の大きさだけ変える。</summary>
    private static void SetWidth(RectTransform rect, Vector2 size)
    {
        rect.anchoredPosition = new Vector2(0f, rect.anchoredPosition.y);
        rect.sizeDelta = size;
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
}
