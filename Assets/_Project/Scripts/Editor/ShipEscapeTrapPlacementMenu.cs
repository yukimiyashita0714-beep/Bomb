using System.Collections.Generic;
using System.Linq;
using System.Text;
using Bomb.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sc_Ship の真ん中 (サブターゲットがあった足場のあたり) を、逃げるときの罠の場所に作り替えるエディタ拡張。
/// ・P_Map_Ship から、真ん中の足場 (Catwalk) と、そこへ上る坂 (CatwalkRamp)、足場の柱や手すり (名前が Catwalk で始まる物) を消す
/// ・Sc_Ship から、足場の上のサブターゲットを消す
/// ・足場の上に立っていた敵 (高さ 4m) を床へ下ろす
/// ・足場があった部屋に閉じ込めの罠 (P_Gimmick_Lockdown)、その北の部屋の真ん中に緊急隔壁 (P_Gimmick_EmergencyBulkhead) を置く
/// シーンの変更はメニューからなら Ctrl+Z で戻せる (マップのプレハブの変更は Git で戻す)。
/// 罠がもう置いてあれば置き直さないので、何度実行しても同じ結果になる。
/// Unity を閉じた状態なら、バッチモードで RunBatch を呼べば Sc_Ship を開いて同じことをし、保存まで行う。
/// </summary>
public static class ShipEscapeTrapPlacementMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string DIALOG_TITLE = "Place Escape Traps";
    private const string UNDO_NAME = "Place Escape Traps";

    private const string SHIP_SCENE_PATH = "Assets/_Project/Scenes/Sc_Ship.unity";
    private const string MAP_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Ship.prefab";
    private const string BULKHEAD_PREFAB_PATH = "Assets/_Project/Prefabs/Gimmicks/P_Gimmick_EmergencyBulkhead.prefab";
    private const string LOCKDOWN_PREFAB_PATH = "Assets/_Project/Prefabs/Gimmicks/P_Gimmick_Lockdown.prefab";

    private const string STRUCTURES_GROUP_NAME = "Structures";
    private const string CATWALK_NAME_PREFIX = "Catwalk";
    private const string ENVIRONMENT_ROOT_NAME = "=== ENVIRONMENT ===";
    private const string GAMEPLAY_ROOT_NAME = "Gameplay";

    /// <summary>足場があった範囲 (x, z)。ShipMapLayout.CatwalkRect と坂 (CatwalkRampRect) を合わせた範囲。</summary>
    private static readonly Rect CatwalkArea = Rect.MinMaxRect(33f, 42f, 47f, 70f);

    /// <summary>この高さより上にいる敵は、足場の上に立っていたとみなして床へ下ろす (m)。</summary>
    private const float ON_CATWALK_MIN_HEIGHT = 2f;

    /// <summary>閉じ込めの罠の位置と範囲。足場の坂があった部屋 (x32〜48, z40〜56) の真ん中で、仕切り壁から 2m あける。</summary>
    private static readonly Vector3 LockdownPosition = new Vector3(40f, 0f, 48f);
    private static readonly Vector3 LockdownZoneSize = new Vector3(12f, 4f, 12f);

    /// <summary>
    /// 緊急隔壁の位置と大きさ。北の部屋 (x32〜48, z56〜72) の真ん中を横切る。部屋の幅 16m・高さ 8m をふさぐ。
    /// メインターゲット (北の高台) から南の出口へ逃げるときに通る列なので、閉まると壊すか、横の列へ回り道することになる。
    /// </summary>
    private static readonly Vector3 BulkheadPosition = new Vector3(40f, 0f, 64f);
    private static readonly Vector3 BulkheadWallSize = new Vector3(16f, 8f, 0.6f);

    /// <summary>カウントダウンの文字の位置 (隔壁から見て、逃げてくる北側の手前、天井より下)。</summary>
    private static readonly Vector3 BulkheadTextLocalPosition = new Vector3(0f, 6f, 1.2f);
    private static readonly Vector3 BulkheadLightLocalPosition = new Vector3(0f, 7f, 1.5f);

    private const float OPEN_DEPTH_MARGIN = 0.2f;

    private const string SUB_TARGET_PREFAB_PATH = "Assets/_Project/Prefabs/Ship/P_Ship_SubTarget.prefab";

    /// <summary>
    /// サブターゲットの位置。上から見て右下 (南東) の金庫室 (x64〜80, z24〜40) と、左上 (北西) の金庫室 (x0〜16, z72〜88) の真ん中の床。
    /// メインターゲットの高台 (x32〜48, z107〜121) からは離れている。金庫室は厚い壁で囲まれているので、壁を壊して入る。
    /// </summary>
    private static readonly Vector3[] SubTargetPositions =
    {
        new Vector3(72f, 0f, 32f),
        new Vector3(8f, 0f, 80f),
    };

    private static readonly string[] SubTargetNames = { "SubTarget_BottomRight", "SubTarget_TopLeft" };

    /// <summary>メインターゲットから写す、シーンの物への参照。</summary>
    private static readonly string[] SharedSceneReferenceNames = { "_bombEvent", "_explosionArea", "_resultUI" };

    /// <summary>この距離 (m) より近くにサブがあれば、もう置いてあるとみなす。</summary>
    private const float SUB_TARGET_SAME_PLACE_DISTANCE = 3f;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// バッチモード用。Sc_Ship を開いて作り替え、保存する。
    /// 例: Unity.exe -batchmode -quit -projectPath . -executeMethod ShipEscapeTrapPlacementMenu.RunBatch -logFile Logs/PlaceTraps.log
    /// </summary>
    public static void RunBatch()
    {
        StringBuilder report = new StringBuilder();

        if (!RemoveCatwalkFromMap(report))
        {
            Debug.LogError($"[{nameof(ShipEscapeTrapPlacementMenu)}] 失敗\n{report}");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(SHIP_SCENE_PATH, OpenSceneMode.Single);
        EditScene(scene, report);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[{nameof(ShipEscapeTrapPlacementMenu)}] 完了\n{report}");
    }

    /// <summary>
    /// バッチモード用。Sc_Ship を開いて、サブターゲット2つ (右下と左上の金庫室) を置き、保存する。
    /// 例: Unity.exe -batchmode -quit -projectPath . -executeMethod ShipEscapeTrapPlacementMenu.RunBatchSubTargets -logFile Logs/PlaceSubTargets.log
    /// </summary>
    public static void RunBatchSubTargets()
    {
        StringBuilder report = new StringBuilder();
        Scene scene = EditorSceneManager.OpenScene(SHIP_SCENE_PATH, OpenSceneMode.Single);

        PlaceSubTargets(scene, report);

        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[{nameof(ShipEscapeTrapPlacementMenu)}] サブターゲット完了\n{report}");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>メニューは外した (一度きりの作業で実行済み・押すと作り直してしまう等のため)。必要なら [MenuItem("Bomb/Setup/Ship Map/Place Escape Traps In Center (Remove Catwalk And Sub Target)")] を戻す。</summary>
    private static void SetupFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (scene.path != SHIP_SCENE_PATH)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Sc_Ship を開いてから実行する。", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
                DIALOG_TITLE,
                "真ん中の足場・坂・サブターゲットを消して、閉じ込めの罠と緊急隔壁を置く。\n" +
                "足場と坂は P_Map_Ship (マップのプレハブ) から消す。実行する？",
                "実行",
                "やめる"))
        {
            return;
        }

        // マップのプレハブを書き換えると、開いているシーンのマップも読み直されるので、先にシーンを保存しておく。
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        StringBuilder report = new StringBuilder();

        if (RemoveCatwalkFromMap(report))
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UNDO_NAME);
            int undoGroup = Undo.GetCurrentGroup();

            EditScene(scene, report);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            report.AppendLine($"・{scene.name} を変更した。保存 (Ctrl+S) を忘れずに。");
        }

        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), "OK");
    }

    /// <summary>P_Map_Ship の Structures から、名前が Catwalk で始まる物 (足場・坂・柱・手すり) を消す。</summary>
    private static bool RemoveCatwalkFromMap(StringBuilder report)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MAP_PREFAB_PATH) == null)
        {
            report.AppendLine($"・{MAP_PREFAB_PATH} が無い。");
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(MAP_PREFAB_PATH);

        try
        {
            Transform structures = root.transform.Find(STRUCTURES_GROUP_NAME);

            if (structures == null)
            {
                report.AppendLine($"・P_Map_Ship の中に {STRUCTURES_GROUP_NAME} が無い。");
                return false;
            }

            List<Transform> catwalkParts = structures.Cast<Transform>()
                .Where(child => child.name.StartsWith(CATWALK_NAME_PREFIX))
                .ToList();

            if (catwalkParts.Count == 0)
            {
                report.AppendLine("・マップに足場 (Catwalk) はもう無い。");
                return true;
            }

            foreach (Transform part in catwalkParts)
            {
                report.AppendLine($"・マップから消した: {part.name} (位置 {part.position})");
                Object.DestroyImmediate(part.gameObject);
            }

            PrefabUtility.SaveAsPrefabAsset(root, MAP_PREFAB_PATH);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void EditScene(Scene scene, StringBuilder report)
    {
        RemoveSubTargets(scene, report);
        LowerEnemiesOnCatwalk(scene, report);

        Transform gameplay = FindGameplayRoot(scene);

        if (gameplay == null)
        {
            report.AppendLine($"・{ENVIRONMENT_ROOT_NAME}/{GAMEPLAY_ROOT_NAME} が見つからないので、罠は置かなかった。");
            return;
        }

        PlaceLockdown(gameplay, report);
        PlaceBulkhead(gameplay, report);
    }

    /// <summary>足場の上のサブターゲット (メインでない MainTarget) を消す。</summary>
    private static void RemoveSubTargets(Scene scene, StringBuilder report)
    {
        List<GameObject> subTargets = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<MainTarget>(true))
            .Where(target => !target.MainBomb && IsInCatwalkArea(target.transform.position))
            .Select(target => PrefabUtility.GetOutermostPrefabInstanceRoot(target.gameObject) ?? target.gameObject)
            .Distinct()
            .ToList();

        if (subTargets.Count == 0)
        {
            report.AppendLine("・真ん中のサブターゲットはもう無い。");
            return;
        }

        foreach (GameObject subTarget in subTargets)
        {
            report.AppendLine($"・シーンから消した: サブターゲット {subTarget.name} (位置 {subTarget.transform.position})");
            Undo.DestroyObjectImmediate(subTarget);
        }
    }

    /// <summary>足場の上 (高さ 4m) に立っていた敵を、同じ位置の床 (高さ 0m) へ下ろす。</summary>
    private static void LowerEnemiesOnCatwalk(Scene scene, StringBuilder report)
    {
        IEnumerable<Transform> enemies = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<EnemyTurret>(true))
            .Select(enemy => enemy.transform)
            .Where(enemy => enemy.position.y > ON_CATWALK_MIN_HEIGHT && IsInCatwalkArea(enemy.position));

        foreach (Transform enemy in enemies)
        {
            Undo.RecordObject(enemy, UNDO_NAME);
            Vector3 position = enemy.position;
            report.AppendLine($"・足場の上にいた敵 {enemy.name} を床へ下ろした (高さ {position.y:0.0} → 0)");
            position.y = 0f;
            enemy.position = position;
        }
    }

    /// <summary>足場の坂があった部屋の真ん中に、閉じ込めの罠を置く。</summary>
    private static void PlaceLockdown(Transform gameplay, StringBuilder report)
    {
        if (FindPlaced<LockdownZone>(gameplay))
        {
            report.AppendLine("・閉じ込めの罠はもう置いてあるので、置き直さなかった。");
            return;
        }

        GameObject instance = InstantiateTrap(LOCKDOWN_PREFAB_PATH, gameplay, LockdownPosition, report);

        if (instance == null)
        {
            return;
        }

        BoxCollider zone = instance.GetComponent<BoxCollider>();
        zone.size = LockdownZoneSize;
        zone.center = new Vector3(0f, LockdownZoneSize.y * 0.5f, 0f);

        // 範囲の大きさに合わせて、壁を範囲のふちへ並べ直す (Inspector の右クリックメニューと同じ処理)。
        LockdownZone lockdown = instance.GetComponent<LockdownZone>();
        typeof(LockdownZone)
            .GetMethod("FitWallsToZone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.Invoke(lockdown, null);

        report.AppendLine($"・閉じ込めの罠を置いた: 位置 {LockdownPosition}、範囲 {LockdownZoneSize.x}×{LockdownZoneSize.z}m");
    }

    /// <summary>北の部屋の真ん中を横切るように、緊急隔壁を置く。</summary>
    private static void PlaceBulkhead(Transform gameplay, StringBuilder report)
    {
        if (FindPlaced<EmergencyBulkhead>(gameplay))
        {
            report.AppendLine("・緊急隔壁はもう置いてあるので、置き直さなかった。");
            return;
        }

        GameObject instance = InstantiateTrap(BULKHEAD_PREFAB_PATH, gameplay, BulkheadPosition, report);

        if (instance == null)
        {
            return;
        }

        HardWall wall = instance.GetComponentInChildren<HardWall>(true);

        if (wall != null)
        {
            wall.transform.localPosition = new Vector3(0f, BulkheadWallSize.y * 0.5f, 0f);
            wall.transform.localScale = BulkheadWallSize;

            SerializedObject serializedWall = new SerializedObject(wall);
            serializedWall.FindProperty("_openOffset").vector3Value = Vector3.up * (BulkheadWallSize.y + OPEN_DEPTH_MARGIN);
            serializedWall.ApplyModifiedProperties();
        }

        Transform text = instance.transform.Find("CountdownText");

        if (text != null)
        {
            text.localPosition = BulkheadTextLocalPosition;
        }

        Transform alarm = instance.transform.Find("AlarmLight");

        if (alarm != null)
        {
            alarm.localPosition = BulkheadLightLocalPosition;
        }

        report.AppendLine($"・緊急隔壁を置いた: 位置 {BulkheadPosition}、大きさ 幅{BulkheadWallSize.x}m × 高さ{BulkheadWallSize.y}m (部屋の幅いっぱい)");
    }

    /// <summary>メニューは外した (一度きりの作業で実行済み・押すと作り直してしまう等のため)。必要なら [MenuItem("Bomb/Setup/Ship Map/Place Sub Targets (Bottom Right And Top Left Vaults)")] を戻す。</summary>
    private static void PlaceSubTargetsFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (scene.path != SHIP_SCENE_PATH)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Sc_Ship を開いてから実行する。", "OK");
            return;
        }

        StringBuilder report = new StringBuilder();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(UNDO_NAME);
        int undoGroup = Undo.GetCurrentGroup();

        PlaceSubTargets(scene, report);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine($"・{scene.name} を変更した。保存 (Ctrl+S) を忘れずに。");
        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), "OK");
    }

    /// <summary>
    /// サブターゲットを、右下 (南東) と左上 (北西) の金庫室の真ん中に置く。
    /// プレハブはシーンの物 (BombEvent・ExplosionArea・ResultUI) を持てないので、メインターゲットが持っている参照を写す。
    /// その場所の近くに、もうサブターゲットがあれば置かない。
    /// </summary>
    private static void PlaceSubTargets(Scene scene, StringBuilder report)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SUB_TARGET_PREFAB_PATH);
        Transform gameplay = FindGameplayRoot(scene);
        List<MainTarget> targets = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<MainTarget>(true))
            .ToList();
        MainTarget mainTarget = targets.FirstOrDefault(target => target.MainBomb);

        if (prefab == null || gameplay == null || mainTarget == null)
        {
            report.AppendLine($"・{SUB_TARGET_PREFAB_PATH}、Gameplay、メインターゲットのどれかが見つからないので、サブは置かなかった。");
            return;
        }

        SerializedObject mainSerialized = new SerializedObject(mainTarget);

        for (int i = 0; i < SubTargetPositions.Length; i++)
        {
            Vector3 position = SubTargetPositions[i];
            bool exists = targets.Any(target => !target.MainBomb && Vector3.Distance(target.transform.position, position) < SUB_TARGET_SAME_PLACE_DISTANCE);

            if (exists)
            {
                report.AppendLine($"・{position} の近くにはもうサブターゲットがあるので、置かなかった。");
                continue;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gameplay);
            instance.name = SubTargetNames[i];
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.identity;
            Undo.RegisterCreatedObjectUndo(instance, UNDO_NAME);

            // メインターゲットと同じシーンの物を使う (プレハブには入れられないので、インスタンスの上書きとして入れる)。
            MainTarget subTarget = instance.GetComponentInChildren<MainTarget>(true);
            SerializedObject subSerialized = new SerializedObject(subTarget);

            foreach (string propertyName in SharedSceneReferenceNames)
            {
                SerializedProperty source = mainSerialized.FindProperty(propertyName);
                SerializedProperty destination = subSerialized.FindProperty(propertyName);

                if (source != null && destination != null)
                {
                    destination.objectReferenceValue = source.objectReferenceValue;
                }
            }

            subSerialized.ApplyModifiedProperties();
            report.AppendLine($"・サブターゲット {instance.name} を置いた: 位置 {position}");
        }
    }

    private static GameObject InstantiateTrap(string prefabPath, Transform parent, Vector3 position, StringBuilder report)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

        if (prefab == null)
        {
            report.AppendLine($"・{prefabPath} が無い。先に Bomb > Setup > Gimmicks > Create Escape Trap Prefabs を実行する。");
            return null;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.transform.position = position;
        instance.transform.rotation = Quaternion.identity;
        Undo.RegisterCreatedObjectUndo(instance, UNDO_NAME);
        return instance;
    }

    private static bool FindPlaced<T>(Transform gameplay) where T : Component
    {
        return gameplay.GetComponentsInChildren<T>(true).Length > 0;
    }

    private static bool IsInCatwalkArea(Vector3 position)
    {
        return CatwalkArea.Contains(new Vector2(position.x, position.z));
    }

    private static Transform FindGameplayRoot(Scene scene)
    {
        GameObject environment = scene.GetRootGameObjects().FirstOrDefault(root => root.name == ENVIRONMENT_ROOT_NAME);
        return environment != null ? environment.transform.Find(GAMEPLAY_ROOT_NAME) : null;
    }
}
