using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// タイトル (Sc_Title) に、「START」のあとに出すステージ選択 (TUTORIAL / SHIP / BACK) を組むエディタ拡張。
/// 見た目は今の「START」ボタンを複製して作るので、タイトルと同じ見た目になる。
/// 「START」は TitleUI.OnOpenStageSelect につなぎ直し、各ステージのボタンは TitleUI.OnStartStage にシーン名を渡す。
/// あわせて Sc_tutorial を Build Settings に入れる (入っていないと読み込めない)。
/// 何度押しても同じ結果になる (前に作ったステージ選択は消して作り直す)。
/// </summary>
public static class StageSelectSetupMenu
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/UI/Stage Select";
    private const string DIALOG_TITLE = "Stage Select Setup";

    private const string TITLE_SCENE_PATH = "Assets/_Project/Scenes/Sc_Title.unity";
    private const string STAGE_SELECT_NAME = "StageSelect";
    private const string START_BUTTON_NAME = "StartButton";

    /// <summary>ボタンに出す文字と、進むシーン。上から順に並べる。</summary>
    private static readonly (string Label, string ObjectName, string SceneName, string ScenePath)[] Stages =
    {
        ("Stage1", "TutorialButton", "Sc_tutorial", "Assets/_Project/Scenes/Sc_tutorial.unity"),
        ("Stage2", "ShipButton", "Sc_Ship", "Assets/_Project/Scenes/Sc_Ship.unity"),
        ("Stage3", "1-3Button", "Sc_Hangar", "Assets/_Project/Scenes/Sc_Hangar.unity"),
    };

    private const string BACK_LABEL = "BACK";
    private const string BACK_OBJECT_NAME = "BackButton";

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    public static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();

        if (scene.path != TITLE_SCENE_PATH)
        {
            scene = EditorSceneManager.OpenScene(TITLE_SCENE_PATH, OpenSceneMode.Single);
        }

        StringBuilder report = new StringBuilder();
        TitleUI titleUI = Object.FindFirstObjectByType<TitleUI>(FindObjectsInactive.Include);
        Button startButton = FindButton(START_BUTTON_NAME);

        if (titleUI == null || startButton == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Sc_Title に TitleUI か StartButton が見つかりません。", "OK");
            return;
        }

        Transform titleButtonsRoot = startButton.transform.parent;
        Transform canvasChild = titleButtonsRoot.parent;

        // 前に作ったステージ選択を消す。
        Transform old = canvasChild.Find(STAGE_SELECT_NAME);

        if (old != null)
        {
            Object.DestroyImmediate(old.gameObject);
        }

        // タイトルのボタンの親を複製して、中身をステージのボタンに入れ替える (並べ方・見た目をそのまま使う)。
        GameObject stageSelect = Object.Instantiate(titleButtonsRoot.gameObject, canvasChild);
        stageSelect.name = STAGE_SELECT_NAME;
        stageSelect.transform.SetSiblingIndex(titleButtonsRoot.GetSiblingIndex() + 1);

        Button template = null;
        List<Transform> toRemove = new List<Transform>();

        foreach (Transform child in stageSelect.transform)
        {
            if (template == null && child.name == START_BUTTON_NAME)
            {
                template = child.GetComponent<Button>();
                continue;
            }

            toRemove.Add(child);
        }

        foreach (Transform child in toRemove)
        {
            Object.DestroyImmediate(child.gameObject);
        }

        if (template == null)
        {
            Object.DestroyImmediate(stageSelect);
            EditorUtility.DisplayDialog(DIALOG_TITLE, "StartButton を複製できませんでした。", "OK");
            return;
        }

        List<Button> buttons = new List<Button>();

        foreach ((string Label, string ObjectName, string SceneName, string ScenePath) stage in Stages)
        {
            Button button = CreateButton(template, stage.ObjectName, stage.Label);
            UnityEventTools.AddStringPersistentListener(button.onClick, titleUI.OnStartStage, stage.SceneName);
            buttons.Add(button);
            AddToBuildSettings(stage.ScenePath, report);
        }

        Button backButton = CreateButton(template, BACK_OBJECT_NAME, BACK_LABEL);
        UnityEventTools.AddPersistentListener(backButton.onClick, titleUI.OnCloseStageSelect);
        buttons.Add(backButton);

        Object.DestroyImmediate(template.gameObject);
        SetVerticalNavigation(buttons);

        // 「START」はステージ選択を開くようにつなぎ直す。
        ClearPersistentListeners(startButton);
        UnityEventTools.AddPersistentListener(startButton.onClick, titleUI.OnOpenStageSelect);

        SerializedObject serializedTitle = new SerializedObject(titleUI);
        serializedTitle.FindProperty("_titleButtonsRoot").objectReferenceValue = titleButtonsRoot.gameObject;
        serializedTitle.FindProperty("_stageSelectRoot").objectReferenceValue = stageSelect;
        serializedTitle.FindProperty("_firstStageButton").objectReferenceValue = buttons[0].gameObject;
        serializedTitle.ApplyModifiedProperties();

        stageSelect.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        report.Insert(0, "Sc_Title に StageSelect (TUTORIAL / SHIP / BACK) を作り、START をステージ選択を開くようにつなぎ直しました。\n");
        Debug.Log($"[{nameof(StageSelectSetupMenu)}] {report}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), "OK");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private static Button FindButton(string objectName)
    {
        foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (button.name == objectName)
            {
                return button;
            }
        }

        return null;
    }

    /// <summary>ひな形のボタンを複製して、名前と文字を変え、押したときの処理を空にする。</summary>
    private static Button CreateButton(Button template, string objectName, string label)
    {
        GameObject clone = Object.Instantiate(template.gameObject, template.transform.parent);
        clone.name = objectName;

        foreach (TMP_Text text in clone.GetComponentsInChildren<TMP_Text>(true))
        {
            text.text = label;
        }

        Button button = clone.GetComponent<Button>();
        ClearPersistentListeners(button);
        return button;
    }

    private static void ClearPersistentListeners(Button button)
    {
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        }
    }

    /// <summary>上下キー・スティックで、並べた順に行き来できるようにする (端は反対側へ回る)。</summary>
    private static void SetVerticalNavigation(List<Button> buttons)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            Navigation navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i - 1 + buttons.Count) % buttons.Count],
                selectOnDown = buttons[(i + 1) % buttons.Count],
            };

            buttons[i].navigation = navigation;
        }
    }

    private static void AddToBuildSettings(string scenePath, StringBuilder report)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        foreach (EditorBuildSettingsScene buildScene in scenes)
        {
            if (buildScene.path == scenePath)
            {
                if (!buildScene.enabled)
                {
                    buildScene.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    report.AppendLine($"Build Settings: {scenePath} を有効にしました。");
                }

                return;
            }
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        report.AppendLine($"Build Settings: {scenePath} を追加しました。");
    }
}
