using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 開いているシーンのチャージゲージ（ChargeGaugeUI）を、HP・タイマーと同じ SF のホログラム風に着せ替えるエディタ拡張。
/// Bomb/UI/Charge Gauge (SF) : リングの画像を区切り入りに差し替え、外枠・四隅の L 字・真ん中の文字を足し、色をそろえる。
/// </summary>
/// <remarks>
/// 既存の Background / Fill のオブジェクトは消さずに、画像と色だけ変える。
/// 足した飾りは名前が "ChargeSf" で始まる。何度実行しても、前に足した飾りは消してから作り直すので重複しない。
/// </remarks>
public static class ChargeGaugeSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/UI/Charge Gauge (SF)";
    private const string DIALOG_TITLE = "Charge Gauge Setup";

    private const string DECOR_PREFIX = "ChargeSf";
    private const string TEXTURE_FOLDER = "Assets/_Project/Textures/UI";
    private const string BACK_SPRITE_PATH = TEXTURE_FOLDER + "/Spr_ChargeGauge_Sf_Back.png";
    private const string FILL_SPRITE_PATH = TEXTURE_FOLDER + "/Spr_ChargeGauge_Sf_Fill.png";
    private const string FRAME_SPRITE_PATH = TEXTURE_FOLDER + "/Spr_ChargeGauge_Sf_Frame.png";
    private const string FONT_PATH = "Assets/_Project/Fonts/Orbitron-VariableFont_wght SDF.asset";
    /// <summary>HUD のセットアップで作った光る文字のマテリアル。無ければフォントの標準マテリアルを使う。</summary>
    private const string GLOW_MATERIAL_PATH = "Assets/_Project/Materials/M_Hud_TextGlow.mat";

    private const float BRACKET_THICKNESS = 2f;
    private const float BRACKET_LENGTH = 16f;
    /// <summary>四隅の L 字をゲージの四角からどれだけ外に出すか (px)。</summary>
    private const float BRACKET_MARGIN = 4f;
    private const float FRAME_ALPHA = 0.8f;
    private const float BRACKET_ALPHA = 0.9f;
    /// <summary>満タンで脈打つ速さと、一番暗いときの明るさ。暗くしすぎると警告の点滅に見える。</summary>
    private const float FULL_CHARGE_BLINK_RATE = 2.5f;
    private const float FULL_CHARGE_BLINK_MIN = 0.75f;
    private const float LABEL_FONT_SIZE_MIN = 12f;
    private const float LABEL_FONT_SIZE_MAX = 28f;
    /// <summary>真ん中の文字の枠の大きさ。ゲージの大きさに対する割合（リングの内側に収める）。</summary>
    private const float LABEL_WIDTH_RATIO = 0.56f;
    private const float LABEL_HEIGHT_RATIO = 0.24f;

    /// <summary>ホログラムの色。HudSetupMenu とそろえる。</summary>
    private static readonly Color AccentColor = new Color(0.25f, 0.9f, 1f, 1f);
    /// <summary>チャージを始めたときの色。溜まるほど AccentColor → FullChargeColor に近づく。ChargeGaugeUI の初期値とそろえる。</summary>
    private static readonly Color ChargeStartColor = new Color(0.6f, 1f, 0.2f, 1f);
    /// <summary>満タンの色。赤だと「ダメ」に見えるので、シアンを強めた青にする。ChargeGaugeUI の初期値とそろえる。</summary>
    private static readonly Color FullChargeColor = new Color(0.2f, 0.5f, 1f, 1f);

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    private static void SetupChargeGauge()
    {
        ChargeGaugeUI gauge = Object.FindFirstObjectByType<ChargeGaugeUI>(FindObjectsInactive.Include);

        if (gauge == null)
        {
            EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                "開いているシーンに ChargeGaugeUI が見当たらない。ゲームのシーン（Sc_Ship / Sc_Main など）で実行してほしい。",
                "OK");
            return;
        }

        Sprite backSprite = LoadSprite(BACK_SPRITE_PATH);
        Sprite fillSprite = LoadSprite(FILL_SPRITE_PATH);
        Sprite frameSprite = LoadSprite(FRAME_SPRITE_PATH);

        if (backSprite == null || fillSprite == null || frameSprite == null)
        {
            EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                $"リングの画像が見つからない。{TEXTURE_FOLDER} に Spr_ChargeGauge_Sf_Back / Fill / Frame の 3 枚があるか確認してほしい。",
                "OK");
            return;
        }

        SerializedObject serialized = new SerializedObject(gauge);
        Image background = serialized.FindProperty("_background").objectReferenceValue as Image;
        Image fill = serialized.FindProperty("_fill").objectReferenceValue as Image;

        if (background == null || fill == null)
        {
            EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                "ChargeGaugeUI の Background / Fill が未設定なので着せ替えできない。Inspector で設定してから実行してほしい。",
                "OK");
            return;
        }

        Transform root = gauge.transform;
        Undo.RegisterFullObjectHierarchyUndo(root.gameObject, "Style Charge Gauge");
        RemoveDecorations(root);

        StyleRing(background, backSprite);
        StyleRing(fill, fillSprite);

        List<Graphic> accentGraphics = new List<Graphic>();

        Image frame = CreateImage(DECOR_PREFIX + "Frame", root, WithAlpha(AccentColor, FRAME_ALPHA));
        frame.sprite = frameSprite;
        frame.preserveAspect = true;
        Stretch(frame.rectTransform);
        // 外枠は一番奥に置き、リングの区切りを邪魔しないようにする。
        frame.transform.SetAsFirstSibling();
        accentGraphics.Add(frame);

        Vector2 size = ((RectTransform)root).sizeDelta;
        CreateBrackets(root, size, accentGraphics);

        TMP_Text label = CreateLabel(root, size);

        serialized.FindProperty("_label").objectReferenceValue = label;
        SetGraphicArray(serialized.FindProperty("_accentGraphics"), accentGraphics);
        serialized.FindProperty("_chargeStartColor").colorValue = ChargeStartColor;
        serialized.FindProperty("_chargingColor").colorValue = AccentColor;
        serialized.FindProperty("_fullChargeColor").colorValue = FullChargeColor;
        serialized.FindProperty("_cooldownColor").colorValue = WithAlpha(AccentColor, 0.35f);
        serialized.FindProperty("_idleBackgroundColor").colorValue = WithAlpha(AccentColor, 0.12f);
        serialized.FindProperty("_activeBackgroundColor").colorValue = WithAlpha(AccentColor, 0.22f);
        serialized.FindProperty("_fullChargeBlinkRate").floatValue = FULL_CHARGE_BLINK_RATE;
        serialized.FindProperty("_fullChargeBlinkMin").floatValue = FULL_CHARGE_BLINK_MIN;
        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(gauge.gameObject.scene);

        EditorUtility.DisplayDialog(
            DIALOG_TITLE,
            $"「{gauge.name}」を SF 風にした。\n" +
            "・リングを区切り入りの画像に差し替えた\n" +
            "・外枠のリング、四隅の L 字、真ん中の文字（% / MAX / RELOAD）を足した\n" +
            "・チャージ中は黄緑 → 水色 → 強い青とだんだん変わり、満タンで脈打つ\n\n" +
            "色や文字は ChargeGaugeUI の Colors / Label / Full Charge の項目で変えられる。\n" +
            "元に戻したいときは Ctrl+Z（または保存前ならシーンを保存せずに開き直す）。\n" +
            "シーンを保存してほしい。",
            "OK");
    }

    /// <summary>画像を Sprite として読めるよう取り込み設定を整えてから読み込む。</summary>
    private static Sprite LoadSprite(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

        if (importer == null)
        {
            return null;
        }

        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void StyleRing(Image image, Sprite sprite)
    {
        Undo.RecordObject(image, "Style Charge Gauge");
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    /// <summary>ゲージの四角の四隅に L 字のブラケットを置く。満タンで青くなるよう色変えの対象に入れる。</summary>
    private static void CreateBrackets(Transform parent, Vector2 size, List<Graphic> accentGraphics)
    {
        Vector2 half = size * 0.5f + Vector2.one * BRACKET_MARGIN;
        Color color = WithAlpha(AccentColor, BRACKET_ALPHA);

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                Vector2 corner = new Vector2(half.x * x, half.y * y);
                // 角から内側へ伸ばす。横棒と縦棒の 2 本で L 字にする。
                Vector2 horizontalCenter = corner + new Vector2(-x * BRACKET_LENGTH * 0.5f, 0f);
                Vector2 verticalCenter = corner + new Vector2(0f, -y * BRACKET_LENGTH * 0.5f);

                Image horizontal = CreateImage(DECOR_PREFIX + "Bracket", parent, color);
                Place(horizontal.rectTransform, horizontalCenter, new Vector2(BRACKET_LENGTH, BRACKET_THICKNESS));

                Image vertical = CreateImage(DECOR_PREFIX + "Bracket", parent, color);
                Place(vertical.rectTransform, verticalCenter, new Vector2(BRACKET_THICKNESS, BRACKET_LENGTH));

                accentGraphics.Add(horizontal);
                accentGraphics.Add(vertical);
            }
        }
    }

    private static TMP_Text CreateLabel(Transform parent, Vector2 size)
    {
        RectTransform rect = CreateRect(DECOR_PREFIX + "Label", parent);
        Place(rect, Vector2.zero, new Vector2(size.x * LABEL_WIDTH_RATIO, size.y * LABEL_HEIGHT_RATIO));

        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);
        Material glowMaterial = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MATERIAL_PATH);

        if (font != null)
        {
            text.font = font;
            text.fontSharedMaterial = glowMaterial != null ? glowMaterial : font.material;
        }

        text.text = string.Empty;
        // RELOAD のような長い文字でもリングの内側に収まるよう、自動で縮める。
        text.enableAutoSizing = true;
        text.fontSizeMin = LABEL_FONT_SIZE_MIN;
        text.fontSizeMax = LABEL_FONT_SIZE_MAX;
        text.fontStyle = FontStyles.Bold;
        text.color = AccentColor;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>前回このメニューで足した飾り（名前が ChargeSf で始まるもの）を消す。</summary>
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
        Undo.RegisterCreatedObjectUndo(uiObject, "Style Charge Gauge");
        uiObject.transform.SetParent(parent, false);
        uiObject.layer = parent.gameObject.layer;
        return (RectTransform)uiObject.transform;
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
