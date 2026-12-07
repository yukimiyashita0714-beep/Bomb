using System.Collections.Generic;
using System.Linq;
using System.Text;
using Bomb.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sc_Ship の敵・メインターゲット・サブターゲットをプレハブにするエディタ拡張。
/// ・敵 (EnemyTurret) は、すでにある P_Enemy_Turret のプレハブのインスタンスに変える (新しいプレハブは作らない)
/// ・メインターゲットは P_Ship_MainTarget、サブターゲットは P_Ship_SubTarget として保存し、シーンの物をそのインスタンスにつなぐ
/// シーンの物はそのまま残してつなぐだけなので、ほかの物からの参照 (カメラ、BombEvent、ResultUI など) は切れない。
/// 位置や値がプレハブと違うところは、インスタンスの上書き (Override) として残る。
/// すでにプレハブのインスタンスになっている物は飛ばすので、何度実行しても同じ結果になる。メニューからなら Ctrl+Z で元に戻せる。
/// Unity を閉じた状態なら、バッチモードで RunBatch を呼べば Sc_Ship を開いて変換し、保存まで行う。
/// </summary>
public static class ShipPrefabSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string DIALOG_TITLE = "Ship Targets And Enemies Prefabs";
    private const string UNDO_NAME = "Make Ship Targets And Enemies Prefabs";

    private const string SHIP_SCENE_PATH = "Assets/_Project/Scenes/Sc_Ship.unity";
    private const string PREFAB_FOLDER = "Assets/_Project/Prefabs/Ship";
    private const string ENEMY_PREFAB_PATH = "Assets/_Project/Prefabs/P_Enemy_Turret.prefab";
    private const string MAIN_TARGET_PREFAB_PATH = PREFAB_FOLDER + "/P_Ship_MainTarget.prefab";
    private const string SUB_TARGET_PREFAB_PATH = PREFAB_FOLDER + "/P_Ship_SubTarget.prefab";

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// バッチモード用。Sc_Ship を開いて変換し、シーンを保存する。
    /// 例: Unity.exe -batchmode -quit -projectPath . -executeMethod ShipPrefabSetupMenu.RunBatch -logFile Logs/ShipPrefab.log
    /// </summary>
    public static void RunBatch()
    {
        Scene scene = EditorSceneManager.OpenScene(SHIP_SCENE_PATH, OpenSceneMode.Single);
        StringBuilder report = new StringBuilder();

        Convert(scene, report, InteractionMode.AutomatedAction);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[{nameof(ShipPrefabSetupMenu)}] 完了\n{report}");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>メニューは外した (一度きりの作業で実行済み・押すと作り直してしまう等のため)。必要なら [MenuItem("Bomb/Setup/Ship Map/Make Targets And Enemies Prefabs (Open Scene)")] を戻す。</summary>
    private static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (!EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                $"{scene.name} の敵・メインターゲット・サブターゲットをプレハブにする。\n" +
                $"・敵 → {ENEMY_PREFAB_PATH} のインスタンス\n" +
                $"・メイン → {MAIN_TARGET_PREFAB_PATH}\n" +
                $"・サブ → {SUB_TARGET_PREFAB_PATH}\n\n" +
                "Ctrl+Z で元に戻せる。実行する？",
                "実行",
                "やめる"))
        {
            return;
        }

        StringBuilder report = new StringBuilder();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(UNDO_NAME);
        int undoGroup = Undo.GetCurrentGroup();

        Convert(scene, report, InteractionMode.UserAction);

        Undo.CollapseUndoOperations(undoGroup);

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        report.AppendLine($"・{scene.name} を変更した。保存 (Ctrl+S) を忘れずに。");

        Debug.Log($"[{nameof(ShipPrefabSetupMenu)}]\n{report}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), "OK");
    }

    private static void Convert(Scene scene, StringBuilder report, InteractionMode mode)
    {
        ConvertEnemies(scene, report, mode);
        ConvertTargets(scene, report, mode);
    }

    /// <summary>プレハブになっていない敵を、P_Enemy_Turret のインスタンスに変える。</summary>
    private static void ConvertEnemies(Scene scene, StringBuilder report, InteractionMode mode)
    {
        GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ENEMY_PREFAB_PATH);

        if (enemyPrefab == null)
        {
            report.AppendLine($"・{ENEMY_PREFAB_PATH} が無いので、敵はそのままにした。");
            return;
        }

        List<GameObject> enemies = FindInScene<EnemyTurret>(scene)
            .Select(enemy => enemy.gameObject)
            .Distinct()
            .ToList();

        int convertedCount = 0;
        int skippedCount = 0;

        foreach (GameObject enemy in enemies)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(enemy))
            {
                skippedCount++;
                continue;
            }

            ConvertToInstance(enemy, enemyPrefab, mode);
            convertedCount++;
        }

        report.AppendLine($"・敵: {convertedCount} 体を P_Enemy_Turret のインスタンスにした (もともとプレハブだった {skippedCount} 体は飛ばした)。");
    }

    /// <summary>メインとサブのターゲットを、それぞれのプレハブのインスタンスにする。プレハブが無ければ最初の1つから作る。</summary>
    private static void ConvertTargets(Scene scene, StringBuilder report, InteractionMode mode)
    {
        // 1つの物に MainTarget が2つ付いていることがあるので、物ごとに1つにまとめる。
        List<MainTarget> targets = FindInScene<MainTarget>(scene)
            .GroupBy(target => target.gameObject)
            .Select(group => group.First())
            .ToList();

        if (targets.Count == 0)
        {
            report.AppendLine("・MainTarget がシーンに無い。");
            return;
        }

        EnsureFolder(PREFAB_FOLDER);

        foreach (MainTarget target in targets)
        {
            string path = target.MainBomb ? MAIN_TARGET_PREFAB_PATH : SUB_TARGET_PREFAB_PATH;
            string kind = target.MainBomb ? "メインターゲット" : "サブターゲット";
            GameObject targetObject = target.gameObject;

            if (PrefabUtility.IsPartOfPrefabInstance(targetObject))
            {
                report.AppendLine($"・{kind} {targetObject.name}: もうプレハブなので飛ばした。");
                continue;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab == null)
            {
                PrefabUtility.SaveAsPrefabAssetAndConnect(targetObject, path, mode, out bool isSuccess);
                report.AppendLine(isSuccess
                    ? $"・{kind} {targetObject.name}: {path} を作ってつないだ。"
                    : $"・{kind} {targetObject.name}: {path} を作れなかった。Console を確認する。");
                continue;
            }

            ConvertToInstance(targetObject, prefab, mode);
            report.AppendLine($"・{kind} {targetObject.name}: 既存の {path} のインスタンスにした。");
        }
    }

    /// <summary>
    /// ふつうの GameObject を、指定したプレハブのインスタンスに変える。
    /// 名前と位置、プレハブと違う値は上書きとして残し、プレハブに無い子や部品は追加として残す。
    /// </summary>
    private static void ConvertToInstance(GameObject target, GameObject prefab, InteractionMode mode)
    {
        ConvertToPrefabInstanceSettings settings = new ConvertToPrefabInstanceSettings
        {
            objectMatchMode = ObjectMatchMode.ByHierarchy,
            componentsNotMatchedBecomesOverride = true,
            gameObjectsNotMatchedBecomesOverride = true,
            recordPropertyOverridesOfMatches = true,
            changeRootNameToAssetName = false,
        };

        PrefabUtility.ConvertToPrefabInstance(target, prefab, settings, mode);
    }

    /// <summary>シーンの中の T を、非表示の物も含めて全部探す。</summary>
    private static IEnumerable<T> FindInScene<T>(Scene scene) where T : Component
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
    }

    /// <summary>フォルダが無ければ、親から順に作る。</summary>
    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
        {
            return;
        }

        int slash = folder.LastIndexOf('/');
        string parent = folder.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
    }
}
