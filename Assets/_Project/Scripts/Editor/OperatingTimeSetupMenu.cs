using Bomb.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OperatingTimeSetupMenu
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    // ==========================================
    // Private Fields
    // ==========================================

    private const string TITLE = "Operating Time";
    private const string FOLDER = "Assets/_Project/ScriptableObjects";
    private const string PATH = FOLDER + "/SO_OperatingTimeData.asset";
    private const string SEPARATE = "Bomb/Operating Time/Escape/1. 脱出タイマーを別にする";
    private const string CONTINUE = "Bomb/Operating Time/Escape/2. 稼働時間を使い続ける";

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(SEPARATE)]
    private static void UseSeparateTimer()
    {
        SetRule(OperatingTimeEscapeRule.SeparateTimer);
    }

    [MenuItem(CONTINUE)]
    private static void ContinueOperatingTime()
    {
        SetRule(OperatingTimeEscapeRule.ContinueOperatingTime);
    }

    [MenuItem(SEPARATE, true)]
    [MenuItem(CONTINUE, true)]
    private static bool ValidateRules()
    {
        var data = AssetDatabase.LoadAssetAtPath<OperatingTimeData>(PATH);
        bool separate = data == null || data.EscapeRule == OperatingTimeEscapeRule.SeparateTimer;
        Menu.SetChecked(SEPARATE, separate);
        Menu.SetChecked(CONTINUE, !separate);
        return true;
    }

    private static void SetRule(OperatingTimeEscapeRule rule)
    {
        var data = GetOrCreateData();
        Undo.RecordObject(data, TITLE);
        data.SetEscapeRule(rule);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        ValidateRules();
        string message = rule == OperatingTimeEscapeRule.SeparateTimer
            ? "脱出タイマーを別にしました。"
            : "脱出中も稼働時間を使う設定にしました。";
        EditorUtility.DisplayDialog(TITLE, message, "OK");
    }

    [MenuItem("Bomb/Operating Time/Select Data")]
    private static void SelectData()
    {
        Selection.activeObject = GetOrCreateData();
        EditorGUIUtility.PingObject(Selection.activeObject);
        EditorUtility.DisplayDialog(TITLE, "SO_OperatingTimeData を選択しました。", "OK");
    }

    [MenuItem("Bomb/Setup/Operating Time (Open Scene)")]
    private static void SetupScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject systems = null;
        TimerUI legacy = null;
        BombEvent bombEvent = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (systems == null && root.name.Contains("SYSTEMS"))
            {
                systems = root;
            }

            if (legacy == null) legacy = root.GetComponentInChildren<TimerUI>(true);
            if (bombEvent == null) bombEvent = root.GetComponentInChildren<BombEvent>(true);
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(TITLE);
        if (systems == null)
        {
            systems = new GameObject("=== SYSTEMS ===");
            Undo.RegisterCreatedObjectUndo(systems, TITLE);
        }

        Transform child = systems.transform.Find("GameTimer");
        if (child == null)
        {
            child = new GameObject("GameTimer").transform;
            Undo.RegisterCreatedObjectUndo(child.gameObject, TITLE);
            Undo.SetTransformParent(child, systems.transform, TITLE);
        }

        bool isNewTimer = !child.TryGetComponent(out GameTimer timer);

        if (isNewTimer)
        {
            timer = Undo.AddComponent<GameTimer>(child.gameObject);
        }

        // 値を写すのは GameTimer を新しく付けたときだけ。再実行で、あとから調整した値を戻さないため
        if (isNewTimer)
        {
            Undo.RecordObject(timer, TITLE);

            if (legacy != null)
            {
                timer.Configure(legacy.LegacyLimitTime, legacy.LegacyBombLimitTime, legacy.LegacyGameOverDelay);
            }
            else
            {
                timer.Configure(180f, 40f, 0f);
            }
        }

        if (legacy != null && legacy.TryGetComponent(out OperatingTime old) && old.transform != child)
        {
            Undo.DestroyObjectImmediate(old);
        }

        var timerSettings = new SerializedObject(timer);
        timerSettings.FindProperty("_bombEvent").objectReferenceValue = bombEvent;
        timerSettings.ApplyModifiedProperties();

        if (!child.TryGetComponent(out OperatingTime operatingTime))
        {
            operatingTime = Undo.AddComponent<OperatingTime>(child.gameObject);
        }

        var settings = new SerializedObject(operatingTime);
        settings.FindProperty("_data").objectReferenceValue = GetOrCreateData();
        settings.FindProperty("_gameTimer").objectReferenceValue = timer;
        settings.FindProperty("_bombEvent").objectReferenceValue = bombEvent;
        settings.ApplyModifiedProperties();
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorUtility.DisplayDialog(TITLE,
            $"{scene.name} の {systems.name} / GameTimer に GameTimer と OperatingTime を設定しました。\n" +
            "Timer のオブジェクトは消してもよいです。シーンを保存してください。", "OK");
    }

    private static OperatingTimeData GetOrCreateData()
    {
        var data = AssetDatabase.LoadAssetAtPath<OperatingTimeData>(PATH);
        if (data != null) return data;

        if (!AssetDatabase.IsValidFolder(FOLDER))
        {
            AssetDatabase.CreateFolder("Assets/_Project", "ScriptableObjects");
        }

        data = ScriptableObject.CreateInstance<OperatingTimeData>();
        AssetDatabase.CreateAsset(data, PATH);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        return data;
    }
}
