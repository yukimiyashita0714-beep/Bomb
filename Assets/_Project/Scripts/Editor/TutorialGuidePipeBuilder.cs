using System.Collections.Generic;
using System.Linq;
using System.Text;
using Bomb.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// チュートリアルマップの床に、行き先を教える「水色に光る配管」を通すエディタ拡張。
/// 次のステージ (船マップ, <see cref="ShipGuidePipeBuilder"/>) と同じルールにする。
/// ・入り口 (EXIT) から、サブターゲットそれぞれへ1本ずつ
/// ・サブターゲットそれぞれから、メインターゲットへ1本ずつ
/// ・サブターゲットが無いときは、入り口からメインへ1本だけ
/// チュートリアルはほぼ一直線のマップなので、道は「縦に進んで、ターゲットの少し手前で横に曲がる」形で作る。壁の下はくぐる。
/// 配管の見た目 (太さ・継ぎ目・マテリアル) は船マップと同じものを使う。
/// 配管はシーンの「--- GUIDE_PIPES ---」の下に作る。押し直すと前の配管を消して作り直す。
/// 見た目だけなので当たり判定は付けない。
/// </summary>
public static class TutorialGuidePipeBuilder
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_ROOT = "Bomb/Tutorial/Guide Pipes/";
    private const string MENU_PATH_BUILD = MENU_ROOT + "Build Guide Pipes (Open Scene)";
    private const string MENU_PATH_REMOVE = MENU_ROOT + "Remove Guide Pipes (Open Scene)";
    private const string DIALOG_TITLE = "Tutorial Guide Pipes";

    private const string MAP_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Tutorial.prefab";
    private const string ROOT_NAME = "--- GUIDE_PIPES ---";

    /// <summary>床の高さ (マップの原点から m)。床に当たり判定があれば、光線で調べた高さを優先する。</summary>
    private const float FLOOR_HEIGHT = 0f;

    /// <summary>ターゲットの何 m 手前で、縦の道から横に曲がるか。</summary>
    private const float TURN_BEFORE_TARGET = 3f;

    /// <summary>配管をターゲットのどれだけ手前で止めるか (m)。チュートリアルのメインは大きく置いてあるので、船マップより手前で止める。</summary>
    private const float STOP_DISTANCE = 2f;

    /// <summary>配管どうしの横の間隔 (m)。</summary>
    private const float LANE_SPACING = 0.5f;

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    [MenuItem(MENU_PATH_BUILD)]
    public static void BuildGuidePipes()
    {
        StringBuilder report = new StringBuilder();
        Transform map = FindMapInScene();

        if (map == null)
        {
            ShowReport($"開いているシーンに {MAP_PREFAB_PATH} が無いので、何もしなかった。Sc_tutorial を開いてから押してください。");
            return;
        }

        Scene scene = map.gameObject.scene;
        ExplosionArea exit = Object.FindObjectsByType<ExplosionArea>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(area => area.gameObject.scene == scene);

        if (exit == null)
        {
            ShowReport("開いているシーンに EXIT (ExplosionArea) が無いので、何もしなかった。");
            return;
        }

        FindTargets(scene, out MainTarget main, out List<MainTarget> subs, report);

        if (main == null)
        {
            ShowReport("開いているシーンにメインターゲット (_mainBomb が ON の MainTarget) が無いので、何もしなかった。");
            return;
        }

        RemoveExisting(scene);

        Material pipeMaterial = ShipGuidePipeBuilder.GetOrCreateMaterial(
            ShipGuidePipeBuilder.PIPE_MATERIAL_PATH, ShipGuidePipeBuilder.PipeColor, ShipGuidePipeBuilder.PIPE_EMISSION, 0.3f, 0.75f, report);
        Material ringMaterial = ShipGuidePipeBuilder.GetOrCreateMaterial(
            ShipGuidePipeBuilder.RING_MATERIAL_PATH, ShipGuidePipeBuilder.RingColor, 0f, 0.8f, 0.5f, report);

        GameObject root = new GameObject(ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Build Tutorial Guide Pipes");
        root.transform.SetPositionAndRotation(map.position, map.rotation);

        Vector3 entrance = ToFloor(map.InverseTransformPoint(exit.transform.position));
        Vector3 mainPoint = ToFloor(map.InverseTransformPoint(main.transform.position));
        int routeCount = Mathf.Max(1, subs.Count * 2);
        int lane = 0;

        Physics.SyncTransforms();

        for (int i = 0; i < subs.Count; i++)
        {
            Vector3 subPoint = ToFloor(map.InverseTransformPoint(subs[i].transform.position));
            string number = (i + 1).ToString("00");
            BuildRoute(root.transform, map, $"Pipe_Entrance_To_Sub{number}", entrance, false, subPoint, GetLaneOffset(lane++, routeCount), pipeMaterial, ringMaterial, report);
            BuildRoute(root.transform, map, $"Pipe_Sub{number}_To_Main", subPoint, true, mainPoint, GetLaneOffset(lane++, routeCount), pipeMaterial, ringMaterial, report);
        }

        if (subs.Count == 0)
        {
            BuildRoute(root.transform, map, "Pipe_Entrance_To_Main", entrance, false, mainPoint, 0f, pipeMaterial, ringMaterial, report);
            report.AppendLine("・サブターゲットが無かったので、入り口 (EXIT) からメインへ1本だけ通した。");
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;

        report.Insert(0, $"・サブターゲット {subs.Count} 個に合わせて、配管を {root.transform.childCount} 本作った ({ROOT_NAME} の下)。\n・シーンを保存してください。\n");
        ShowReport(report.ToString());
    }

    [MenuItem(MENU_PATH_REMOVE)]
    public static void RemoveGuidePipes()
    {
        Transform map = FindMapInScene();

        if (map == null)
        {
            ShowReport($"開いているシーンに {MAP_PREFAB_PATH} が無いので、何もしなかった。");
            return;
        }

        int removed = RemoveExisting(map.gameObject.scene);
        ShowReport(removed > 0 ? "配管を消した。シーンを保存してください。" : "配管は無かった。");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private static Transform FindMapInScene()
    {
        foreach (Transform transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(transform.gameObject))
            {
                continue;
            }

            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(transform.gameObject) == MAP_PREFAB_PATH)
            {
                return transform;
            }
        }

        return null;
    }

    private static void FindTargets(Scene scene, out MainTarget main, out List<MainTarget> subs, StringBuilder report)
    {
        main = null;
        subs = new List<MainTarget>();

        MainTarget[] targets = Object.FindObjectsByType<MainTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(target => target.gameObject.scene == scene)
            .OrderBy(target => target.name)
            .ToArray();

        foreach (MainTarget target in targets)
        {
            bool isMain = new SerializedObject(target).FindProperty("_mainBomb").boolValue;

            if (isMain && main == null)
            {
                main = target;
                continue;
            }

            if (isMain)
            {
                report.AppendLine($"・メインターゲットが2つ以上あった。{target.name} はサブとして扱った。");
            }

            subs.Add(target);
        }
    }

    /// <summary>チュートリアルのシーンの配管だけを消す。同時に開いている船マップの配管には触らない。</summary>
    private static int RemoveExisting(Scene scene)
    {
        int removed = 0;

        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == ROOT_NAME)
            {
                Undo.DestroyObjectImmediate(rootObject);
                removed++;
            }
        }

        return removed;
    }

    /// <summary>
    /// from から to まで1本通す。縦 (z) にまっすぐ進み、ターゲットの少し手前で横 (x) に曲がって、最後にターゲットへ向かう。
    /// to (と startsAtTarget のときの from) はターゲットなので、少し手前で止める。
    /// </summary>
    private static void BuildRoute(
        Transform root,
        Transform map,
        string name,
        Vector3 from,
        bool startsAtTarget,
        Vector3 to,
        float laneOffset,
        Material pipeMaterial,
        Material ringMaterial,
        StringBuilder report)
    {
        float direction = Mathf.Sign(to.z - from.z);

        if (Mathf.Approximately(direction, 0f))
        {
            direction = 1f;
        }

        // 横に曲がる位置。ターゲットの手前で、出発点を越えないようにする。
        float turnZ = to.z - direction * TURN_BEFORE_TARGET;

        if ((turnZ - from.z) * direction < 0f)
        {
            turnZ = from.z;
        }

        // 配管が重ならないよう、縦の区間は横 (x) に、横の区間は縦 (z) に同じだけずらす。
        float laneX = laneOffset;
        float laneZ = turnZ + laneOffset;

        List<Vector3> points = new List<Vector3>
        {
            new Vector3(from.x + laneX, FLOOR_HEIGHT, from.z),
            new Vector3(from.x + laneX, FLOOR_HEIGHT, laneZ),
            new Vector3(to.x + laneX, FLOOR_HEIGHT, laneZ),
            new Vector3(to.x + laneX, FLOOR_HEIGHT, to.z),
        };

        points = ShipGuidePipeBuilder.Simplify(points);

        if (startsAtTarget)
        {
            points = ShipGuidePipeBuilder.TrimStart(points, STOP_DISTANCE);
        }

        points.Reverse();
        points = ShipGuidePipeBuilder.TrimStart(points, STOP_DISTANCE);
        points.Reverse();

        int snapped = ShipGuidePipeBuilder.SnapToFloor(points, map);

        GameObject route = new GameObject(name);
        route.transform.SetParent(root, false);
        ShipGuidePipeBuilder.BuildPipeMeshes(route.transform, points, pipeMaterial, ringMaterial);

        float length = 0f;

        for (int i = 1; i < points.Count; i++)
        {
            length += Vector3.Distance(points[i - 1], points[i]);
        }

        report.AppendLine($"・{name}: 長さ {length:F1}m、曲がり角 {Mathf.Max(0, points.Count - 2)} か所、床に合わせた点 {snapped}/{points.Count}。");
    }

    private static Vector3 ToFloor(Vector3 point)
    {
        return new Vector3(point.x, FLOOR_HEIGHT, point.z);
    }

    private static float GetLaneOffset(int lane, int laneCount)
    {
        return (lane - (laneCount - 1) * 0.5f) * LANE_SPACING;
    }

    private static void ShowReport(string text)
    {
        Debug.Log($"[{DIALOG_TITLE}]\n{text}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, text, "OK");
    }
}
