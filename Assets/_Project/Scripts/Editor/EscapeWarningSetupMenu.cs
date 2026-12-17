using Bomb.Core;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 開いているシーンに、脱出の残り 10 秒の警告 (EscapeCountdownWarningUI) を置くエディタ拡張。
/// Bomb/UI/Escape 10s Warning : タイマーと同じ Canvas に全画面の赤いふち (EscapeWarningEdge) を作り、つなぎ先を入れる。
/// </summary>
/// <remarks>
/// 何度実行しても、前に作った EscapeWarningEdge を使い回すので重複しない。
/// ふちは Canvas の一番後ろに置くので、HP やタイマーの表示の上にはかぶらない。
/// </remarks>
public static class EscapeWarningSetupMenu
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/UI/Escape 10s Warning";
    private const string DIALOG_TITLE = "Escape 10s Warning Setup";
    private const string EDGE_OBJECT_NAME = "EscapeWarningEdge";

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
    private static void Setup()
    {
        TimerUI timerUI = Object.FindFirstObjectByType<TimerUI>(FindObjectsInactive.Include);

        if (timerUI == null)
        {
            EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                "開いているシーンに TimerUI が見当たらない。ゲームのシーン（Sc_Ship / Sc_Main など）で実行してほしい。",
                "OK");
            return;
        }

        Canvas canvas = timerUI.GetComponentInParent<Canvas>(true);

        if (canvas == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "TimerUI の親に Canvas が見当たらないので置けなかった。", "OK");
            return;
        }

        Canvas rootCanvas = canvas.rootCanvas;
        TMP_Text numberText = new SerializedObject(timerUI).FindProperty("_timerText").objectReferenceValue as TMP_Text;
        BombEvent bombEvent = Object.FindFirstObjectByType<BombEvent>(FindObjectsInactive.Include);

        Image edgeImage = GetOrCreateEdge(rootCanvas.transform);

        EscapeCountdownWarningUI warning = edgeImage.GetComponent<EscapeCountdownWarningUI>();
        if (warning == null)
        {
            warning = Undo.AddComponent<EscapeCountdownWarningUI>(edgeImage.gameObject);
        }

        SerializedObject serialized = new SerializedObject(warning);
        serialized.FindProperty("_gameTimer").objectReferenceValue = Object.FindFirstObjectByType<GameTimer>();
        serialized.FindProperty("_bombEvent").objectReferenceValue = bombEvent;
        serialized.FindProperty("_numberText").objectReferenceValue = numberText;
        serialized.FindProperty("_edgeImage").objectReferenceValue = edgeImage;
        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = edgeImage.gameObject;

        string numberNote = numberText != null ? "" : "\n※ TimerUI の数字のテキストが空だったので、数字の点滅はつながっていない。";

        EditorUtility.DisplayDialog(
            DIALOG_TITLE,
            "「" + rootCanvas.name + "」に " + EDGE_OBJECT_NAME + " を置いた。\n" +
            "脱出中に残り 10 秒になると、数字の点滅・拡大と、画面のふちの赤い点滅が始まる。" + numberNote + "\n\n" +
            "色や強さは " + EDGE_OBJECT_NAME + " の EscapeCountdownWarningUI で変えられる。\n" +
            "シーンを保存してほしい。",
            "OK");
    }

    /// <summary>Canvas の直下に全画面の Image を作る。前に作ったものがあればそれを使う。</summary>
    private static Image GetOrCreateEdge(Transform canvasRoot)
    {
        Transform existing = canvasRoot.Find(EDGE_OBJECT_NAME);
        GameObject edgeObject;

        if (existing != null)
        {
            edgeObject = existing.gameObject;
            Undo.RegisterFullObjectHierarchyUndo(edgeObject, "Setup Escape Warning");
        }
        else
        {
            edgeObject = new GameObject(EDGE_OBJECT_NAME, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(edgeObject, "Setup Escape Warning");
            edgeObject.transform.SetParent(canvasRoot, false);
            edgeObject.layer = canvasRoot.gameObject.layer;
        }

        RectTransform rect = (RectTransform)edgeObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;

        // 一番後ろに置いて、HUD の文字や枠より奥に描く
        rect.SetAsFirstSibling();

        Image image = edgeObject.GetComponent<Image>();
        if (image == null)
        {
            image = Undo.AddComponent<Image>(edgeObject);
        }

        image.raycastTarget = false;
        image.color = new Color(1f, 0.1f, 0.15f, 0f);
        image.enabled = false;
        return image;
    }
}
