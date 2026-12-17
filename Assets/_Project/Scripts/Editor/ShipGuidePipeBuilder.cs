using System.Collections.Generic;
using System.Linq;
using System.Text;
using Bomb.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 船マップの床に、行き先を教える「水色に光る配管」を通すエディタ拡張。
/// ・入り口 (ドック南の出口) から、サブターゲットそれぞれへ1本ずつ
/// ・サブターゲットそれぞれから、メインターゲットへ1本ずつ
/// 道筋は床の上を縦・横だけで曲がる (A* で、曲がる回数が少なく、壁から少し離れた道を選ぶ)。壊せる壁の下はくぐる。
/// 足場・高台の上のターゲットへは、坂を上って台の上まで伸ばす。配管が重ならないよう、1本ずつ横にずらす。
/// ターゲットは今開いているシーンから探すので、サブターゲットの数が変わっても押し直せば合う。
/// 配管はシーンの「--- GUIDE_PIPES ---」の下に作る。押し直すと前の配管を消して作り直す。
/// 見た目だけなので当たり判定は付けない。
/// </summary>
public static class ShipGuidePipeBuilder
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_ROOT = "Bomb/Setup/Ship Map/Guide Pipes/";
    private const string MENU_PATH_BUILD = MENU_ROOT + "Build Guide Pipes (Open Scene)";
    private const string MENU_PATH_REMOVE = MENU_ROOT + "Remove Guide Pipes (Open Scene)";
    private const string DIALOG_TITLE = "Ship Guide Pipes";

    private const string MAP_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Ship.prefab";
    private const string ROOT_NAME = "--- GUIDE_PIPES ---";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/MapAsset";
    internal const string PIPE_MATERIAL_PATH = MATERIAL_FOLDER + "/M_GuidePipe.mat";
    internal const string RING_MATERIAL_PATH = MATERIAL_FOLDER + "/M_GuidePipe_Ring.mat";

    /// <summary>配管の太さ (半径 m)。</summary>
    private const float PIPE_RADIUS = 0.18f;

    /// <summary>配管どうしの横の間隔 (m)。</summary>
    private const float LANE_SPACING = 0.5f;

    /// <summary>継ぎ目の輪の間隔 (m)。</summary>
    private const float RING_SPACING = 4f;

    /// <summary>継ぎ目の輪の太さ (配管の半径に対する倍率) と厚み (m)。</summary>
    private const float RING_RADIUS_RATIO = 1.35f;
    private const float RING_THICKNESS = 0.12f;

    /// <summary>配管をターゲットのどれだけ手前で止めるか (m)。</summary>
    private const float STOP_DISTANCE = 1.2f;

    /// <summary>坂の下の端から、どれだけ手前の床で坂へ曲がるか (m)。</summary>
    private const float RAMP_APPROACH_DISTANCE = 1f;

    /// <summary>床の高さ (マップの原点から m)。床に当たり判定があれば、光線で調べた高さを優先する。</summary>
    private const float FLOOR_HEIGHT = 0f;

    /// <summary>光線で調べた床の高さを使ってよい、想定の高さとのずれ (m)。</summary>
    private const float FLOOR_SNAP_TOLERANCE = 0.6f;

    /// <summary>配管の光の強さ (うっすら)。</summary>
    internal const float PIPE_EMISSION = 0.6f;

    internal static readonly Color PipeColor = new Color(0.45f, 0.82f, 1f, 1f);
    internal static readonly Color RingColor = new Color(0.22f, 0.24f, 0.28f, 1f);

    // ------------------------------------------
    // Path Search
    // ------------------------------------------

    /// <summary>道を探すます目の大きさ (m)。壁の線はこの倍数の位置にあるので、ます目の点は壁の線の上か、そこから 1m ずつ離れた所になる。</summary>
    private const float CELL_SIZE = 1f;

    /// <summary>曲がるときに足す手間。大きいほど曲がる回数が減る。</summary>
    private const float TURN_COST = 10f;

    /// <summary>壁の近くを通るときに足す手間。壁から少し離れた所を通らせる。</summary>
    private const float NEAR_WALL_COST = 0.5f;
    private const float NEAR_WALL_DISTANCE = 1.2f;

    /// <summary>壁の下をくぐるときに足す手間。用もないのに壁を行ったり来たりしないようにする。</summary>
    private const float CROSS_WALL_COST = 4f;
    private const float CROSS_WALL_DISTANCE = 0.1f;

    /// <summary>外壁からこれより近い点は通らない (m)。</summary>
    private const float EXTERIOR_CLEARANCE = 0.99f;

    /// <summary>柱からこれより近い点は通らない (m)。</summary>
    private const float PILLAR_CLEARANCE = 0.99f;

    /// <summary>足場・高台・坂の範囲を、これだけ広げた所は床の道として通らない (m)。</summary>
    private const float STRUCTURE_CLEARANCE = 0.5f;

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(1, 0),
        new Vector2Int(-1, 0),
        new Vector2Int(0, 1),
        new Vector2Int(0, -1),
    };

    /// <summary>上がれる台 (足場・高台)。坂は z の小さい側が床、大きい側が台の高さ。</summary>
    private readonly struct Elevated
    {
        public readonly Rect Top;
        public readonly Rect Ramp;
        public readonly float Height;

        public Elevated(Rect top, Rect ramp, float height)
        {
            Top = top;
            Ramp = ramp;
            Height = height;
        }
    }

    /// <summary>壁の線と柱の位置 (ShipMapLayout から1回だけ作って使い回す)。</summary>
    private static List<ShipMapLayout.WallLine> _wallLines;
    private static List<Vector2> _pillarPoints;

    private static readonly Elevated[] ElevatedAreas =
    {
        new Elevated(ShipMapLayout.CatwalkRect, ShipMapLayout.CatwalkRampRect, ShipMapLayout.CATWALK_HEIGHT),
        new Elevated(ShipMapLayout.PlatformRect, ShipMapLayout.RampRect, ShipMapLayout.PLATFORM_HEIGHT),
    };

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
            ShowReport($"開いているシーンに {MAP_PREFAB_PATH} が無いので、何もしなかった。");
            return;
        }

        FindTargets(out MainTarget main, out List<MainTarget> subs, report);

        if (main == null)
        {
            ShowReport("開いているシーンにメインターゲット (_mainBomb が ON の MainTarget) が無いので、何もしなかった。");
            return;
        }

        RemoveExisting();

        Material pipeMaterial = GetOrCreateMaterial(PIPE_MATERIAL_PATH, PipeColor, PIPE_EMISSION, 0.3f, 0.75f, report);
        Material ringMaterial = GetOrCreateMaterial(RING_MATERIAL_PATH, RingColor, 0f, 0.8f, 0.5f, report);

        GameObject root = new GameObject(ROOT_NAME);
        Undo.RegisterCreatedObjectUndo(root, "Build Guide Pipes");
        root.transform.SetPositionAndRotation(map.position, map.rotation);

        Vector3 entrance = ShipMapLayout.Exit;
        Vector3 mainPoint = map.InverseTransformPoint(main.transform.position);
        int routeCount = subs.Count * 2;
        int lane = 0;

        Physics.SyncTransforms();

        for (int i = 0; i < subs.Count; i++)
        {
            Vector3 subPoint = map.InverseTransformPoint(subs[i].transform.position);
            string number = (i + 1).ToString("00");
            BuildRoute(root.transform, map, $"Pipe_Entrance_To_Sub{number}", entrance, false, subPoint, true, GetLaneOffset(lane++, routeCount), pipeMaterial, ringMaterial, report);
            BuildRoute(root.transform, map, $"Pipe_Sub{number}_To_Main", subPoint, true, mainPoint, true, GetLaneOffset(lane++, routeCount), pipeMaterial, ringMaterial, report);
        }

        if (subs.Count == 0)
        {
            BuildRoute(root.transform, map, "Pipe_Entrance_To_Main", entrance, false, mainPoint, true, 0f, pipeMaterial, ringMaterial, report);
            report.AppendLine("・サブターゲットが無かったので、入り口からメインへ1本だけ通した。");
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
        int removed = RemoveExisting();
        ShowReport(removed > 0 ? "配管を消した。シーンを保存してください。" : "配管は無かった。");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    // ------------------------------------------
    // Scene
    // ------------------------------------------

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

    private static void FindTargets(out MainTarget main, out List<MainTarget> subs, StringBuilder report)
    {
        main = null;
        subs = new List<MainTarget>();

        MainTarget[] targets = Object.FindObjectsByType<MainTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .OrderBy(target => target.name)
            .ToArray();

        foreach (MainTarget target in targets)
        {
            bool isMain = new SerializedObject(target).FindProperty("_mainBomb").boolValue;

            if (isMain && main == null)
            {
                main = target;
            }
            else
            {
                if (isMain)
                {
                    report.AppendLine($"・メインターゲットが2つ以上あった。{target.name} はサブとして扱った。");
                }

                subs.Add(target);
            }
        }
    }

    private static int RemoveExisting()
    {
        int removed = 0;

        foreach (Transform transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (transform != null && transform.parent == null && transform.name == ROOT_NAME)
            {
                Undo.DestroyObjectImmediate(transform.gameObject);
                removed++;
            }
        }

        return removed;
    }

    // ------------------------------------------
    // Route
    // ------------------------------------------

    /// <summary>
    /// from から to まで1本通す。from / to が台の上なら、坂の下までの床の道と、坂から台の上の道をつなぐ。
    /// startsAtTarget / endsAtTarget が true の端は、ターゲットの少し手前で止める。
    /// </summary>
    private static void BuildRoute(
        Transform root,
        Transform map,
        string name,
        Vector3 from,
        bool startsAtTarget,
        Vector3 to,
        bool endsAtTarget,
        float laneOffset,
        Material pipeMaterial,
        Material ringMaterial,
        StringBuilder report)
    {
        List<Vector3> head = startsAtTarget ? GetApproach(from) : new List<Vector3> { new Vector3(from.x, FLOOR_HEIGHT, from.z) };
        List<Vector3> tail = endsAtTarget ? GetApproach(to) : new List<Vector3> { new Vector3(to.x, FLOOR_HEIGHT, to.z) };

        // GetApproach は「床 → ターゲット」の順なので、出発側は逆にする。
        if (startsAtTarget)
        {
            head.Reverse();
        }

        List<Vector3> floorPath = FindFloorPath(head[head.Count - 1], tail[0]);

        if (floorPath == null)
        {
            report.AppendLine($"・{name}: 床の道が見つからなかったので、まっすぐつないだ (確認してください)。");
            floorPath = new List<Vector3> { head[head.Count - 1], tail[0] };
        }

        List<Vector3> points = new List<Vector3>(head);
        points.AddRange(floorPath);
        points.AddRange(tail);
        points = Simplify(points);

        if (startsAtTarget)
        {
            points = TrimStart(points, STOP_DISTANCE);
        }

        if (endsAtTarget)
        {
            points.Reverse();
            points = TrimStart(points, STOP_DISTANCE);
            points.Reverse();
        }

        points = OffsetLane(points, laneOffset);
        int snapped = SnapToFloor(points, map);

        GameObject route = new GameObject(name);
        route.transform.SetParent(root, false);
        BuildPipeMeshes(route.transform, points, pipeMaterial, ringMaterial);

        float length = 0f;

        for (int i = 1; i < points.Count; i++)
        {
            length += Vector3.Distance(points[i - 1], points[i]);
        }

        report.AppendLine($"・{name}: 長さ {length:0.0}m、曲がり {Mathf.Max(0, points.Count - 2)} か所 (床の高さを当たり判定で合わせた点 {snapped}/{points.Count})");
    }

    /// <summary>
    /// 床からターゲットまでの「最後の道」を、床 → ターゲットの順で返す。
    /// 台の上のターゲットなら、坂の下の手前の床 → 坂の下 → 坂の上 → (台の上で曲がって) → ターゲット。床のターゲットなら、ターゲットだけ。
    /// </summary>
    private static List<Vector3> GetApproach(Vector3 target)
    {
        foreach (Elevated area in ElevatedAreas)
        {
            Rect top = Expand(area.Top, STRUCTURE_CLEARANCE);
            Rect ramp = Expand(area.Ramp, STRUCTURE_CLEARANCE);
            Vector2 flat = new Vector2(target.x, target.z);

            if (target.y < area.Height * 0.5f || !(top.Contains(flat) || ramp.Contains(flat)))
            {
                continue;
            }

            float x = Mathf.Round(area.Ramp.center.x / CELL_SIZE) * CELL_SIZE;
            float h = area.Height;
            List<Vector3> points = new List<Vector3>
            {
                new Vector3(x, FLOOR_HEIGHT, area.Ramp.yMin - RAMP_APPROACH_DISTANCE),
                new Vector3(x, FLOOR_HEIGHT, area.Ramp.yMin),
                new Vector3(x, FLOOR_HEIGHT + h, area.Ramp.yMax),
            };

            // 台の上: 坂の上からまっすぐ北へ進み、ターゲットの横の位置で東西に曲がる。
            if (Mathf.Abs(target.x - x) > 0.3f && target.z > area.Ramp.yMax)
            {
                points.Add(new Vector3(x, FLOOR_HEIGHT + h, target.z));
            }

            points.Add(new Vector3(target.x, FLOOR_HEIGHT + h, target.z));
            return points;
        }

        return new List<Vector3> { new Vector3(target.x, FLOOR_HEIGHT, target.z) };
    }

    /// <summary>道の最初から distance だけ削る (ターゲットにぶつからないよう手前で止める)。</summary>
    internal static List<Vector3> TrimStart(List<Vector3> points, float distance)
    {
        List<Vector3> result = new List<Vector3>(points);

        while (result.Count >= 2)
        {
            float length = Vector3.Distance(result[0], result[1]);

            if (length > distance + 0.05f)
            {
                result[0] = Vector3.MoveTowards(result[0], result[1], distance);
                return result;
            }

            // 短い区間は丸ごと削り、残りを次の区間から削る。
            distance -= length;
            result.RemoveAt(0);

            if (distance <= 0f)
            {
                return result;
            }
        }

        return result;
    }

    // ------------------------------------------
    // Floor Path (A*)
    // ------------------------------------------

    /// <summary>
    /// 床の上を縦・横だけで進む道を探す。外壁の外・柱・足場や高台の下は通らない。壊せる壁はくぐってよい。
    /// 「向き」も状態に入れて、曲がるたびに手間を足すので、なるべく曲がらない道になる。
    /// </summary>
    private static List<Vector3> FindFloorPath(Vector3 from, Vector3 to)
    {
        GetGridSize(out int width, out int depth);
        Vector2Int start = ToCell(from);
        Vector2Int goal = ToCell(to);

        bool[,] walkable = new bool[width, depth];
        float[,] extraCost = new float[width, depth];

        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < depth; z++)
            {
                Vector2 point = ToPoint(new Vector2Int(x, z));
                walkable[x, z] = IsWalkable(point);
                extraCost[x, z] = GetWallCost(point);
            }
        }

        // 始まりと終わりは、台のそば (坂の下の手前) でも通れるようにする。
        if (!IsInside(start, width, depth) || !IsInside(goal, width, depth))
        {
            return null;
        }

        walkable[start.x, start.y] = true;
        walkable[goal.x, goal.y] = true;

        int stateCount = width * depth * Directions.Length;
        float[] cost = Enumerable.Repeat(float.MaxValue, stateCount).ToArray();
        int[] previous = Enumerable.Repeat(-1, stateCount).ToArray();
        SortedSet<(float priority, int state)> open = new SortedSet<(float priority, int state)>();

        for (int d = 0; d < Directions.Length; d++)
        {
            int state = ToState(start, d, width, depth);
            cost[state] = 0f;
            open.Add((Heuristic(start, goal), state));
        }

        int goalState = -1;

        while (open.Count > 0)
        {
            var (_, current) = open.Min;
            open.Remove(open.Min);
            FromState(current, width, depth, out Vector2Int cell, out int direction);

            if (cell == goal)
            {
                goalState = current;
                break;
            }

            for (int d = 0; d < Directions.Length; d++)
            {
                Vector2Int next = cell + Directions[d];

                if (!IsInside(next, width, depth) || !walkable[next.x, next.y])
                {
                    continue;
                }

                float stepCost = CELL_SIZE + extraCost[next.x, next.y] + (d != direction ? TURN_COST : 0f);
                int nextState = ToState(next, d, width, depth);
                float nextCost = cost[current] + stepCost;

                if (nextCost >= cost[nextState])
                {
                    continue;
                }

                if (cost[nextState] < float.MaxValue)
                {
                    open.Remove((cost[nextState] + Heuristic(next, goal), nextState));
                }

                cost[nextState] = nextCost;
                previous[nextState] = current;
                open.Add((nextCost + Heuristic(next, goal), nextState));
            }
        }

        if (goalState < 0)
        {
            return null;
        }

        List<Vector3> path = new List<Vector3>();

        for (int state = goalState; state >= 0; state = previous[state])
        {
            FromState(state, width, depth, out Vector2Int cell, out int _);
            Vector2 point = ToPoint(cell);
            path.Add(new Vector3(point.x, FLOOR_HEIGHT, point.y));
        }

        path.Reverse();
        return path;
    }

    private static void GetGridSize(out int width, out int depth)
    {
        float maxX = ShipMapLayout.Areas.Max(area => area.Rect.xMax);
        float maxZ = ShipMapLayout.Areas.Max(area => area.Rect.yMax);
        width = Mathf.CeilToInt(maxX / CELL_SIZE) + 1;
        depth = Mathf.CeilToInt(maxZ / CELL_SIZE) + 1;
    }

    private static Vector2Int ToCell(Vector3 point)
    {
        return new Vector2Int(Mathf.RoundToInt(point.x / CELL_SIZE), Mathf.RoundToInt(point.z / CELL_SIZE));
    }

    private static Vector2 ToPoint(Vector2Int cell)
    {
        return new Vector2(cell.x * CELL_SIZE, cell.y * CELL_SIZE);
    }

    private static bool IsInside(Vector2Int cell, int width, int depth)
    {
        return cell.x >= 0 && cell.y >= 0 && cell.x < width && cell.y < depth;
    }

    private static int ToState(Vector2Int cell, int direction, int width, int depth)
    {
        return (cell.y * width + cell.x) * Directions.Length + direction;
    }

    private static void FromState(int state, int width, int depth, out Vector2Int cell, out int direction)
    {
        direction = state % Directions.Length;
        int index = state / Directions.Length;
        cell = new Vector2Int(index % width, index / width);
    }

    private static float Heuristic(Vector2Int from, Vector2Int to)
    {
        return (Mathf.Abs(from.x - to.x) + Mathf.Abs(from.y - to.y)) * CELL_SIZE;
    }

    private static bool IsWalkable(Vector2 point)
    {
        if (!ShipMapLayout.Areas.Any(area => IsOnEdge(area.Rect, point)))
        {
            return false;
        }

        foreach (ShipMapLayout.WallLine line in ShipMapLayout.OuterWalls)
        {
            if (line.Kind == ShipMapLayout.WallKind.Exterior && DistanceToSegment(point, line.Start, line.End) < EXTERIOR_CLEARANCE)
            {
                return false;
            }
        }

        foreach (Vector2 pillar in GetPillarPoints())
        {
            if (Vector2.Distance(point, pillar) < PILLAR_CLEARANCE)
            {
                return false;
            }
        }

        foreach (Elevated area in ElevatedAreas)
        {
            if (Expand(area.Top, STRUCTURE_CLEARANCE).Contains(point) || Expand(area.Ramp, STRUCTURE_CLEARANCE).Contains(point))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>壁の線の上 (くぐる所) なら CROSS_WALL_COST、壁の近くなら NEAR_WALL_COST、離れていれば 0。</summary>
    private static float GetWallCost(Vector2 point)
    {
        float nearest = float.MaxValue;

        foreach (ShipMapLayout.WallLine line in GetAllWallLines())
        {
            nearest = Mathf.Min(nearest, DistanceToSegment(point, line.Start, line.End));
        }

        if (nearest < CROSS_WALL_DISTANCE)
        {
            return CROSS_WALL_COST + NEAR_WALL_COST;
        }

        return nearest < NEAR_WALL_DISTANCE ? NEAR_WALL_COST : 0f;
    }

    private static List<ShipMapLayout.WallLine> GetAllWallLines()
    {
        if (_wallLines == null)
        {
            _wallLines = new List<ShipMapLayout.WallLine>(ShipMapLayout.OuterWalls);
            _wallLines.AddRange(ShipMapLayout.GetPartitionWalls());
        }

        return _wallLines;
    }

    private static List<Vector2> GetPillarPoints()
    {
        if (_pillarPoints == null)
        {
            _pillarPoints = ShipMapLayout.GetPillarPoints();
        }

        return _pillarPoints;
    }

    private static bool IsOnEdge(Rect rect, Vector2 point)
    {
        return point.x >= rect.xMin && point.x <= rect.xMax && point.y >= rect.yMin && point.y <= rect.yMax;
    }

    private static Rect Expand(Rect rect, float amount)
    {
        return Rect.MinMaxRect(rect.xMin - amount, rect.yMin - amount, rect.xMax + amount, rect.yMax + amount);
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(point, a + ab * t);
    }

    // ------------------------------------------
    // Polyline
    // ------------------------------------------

    /// <summary>同じ点や、まっすぐ並んだ途中の点を消して、曲がり角だけにする。</summary>
    internal static List<Vector3> Simplify(List<Vector3> points)
    {
        List<Vector3> unique = new List<Vector3>();

        foreach (Vector3 point in points)
        {
            if (unique.Count == 0 || Vector3.Distance(unique[unique.Count - 1], point) > 0.01f)
            {
                unique.Add(point);
            }
        }

        List<Vector3> result = new List<Vector3>();

        for (int i = 0; i < unique.Count; i++)
        {
            if (i > 0 && i < unique.Count - 1)
            {
                Vector3 before = (unique[i] - unique[i - 1]).normalized;
                Vector3 after = (unique[i + 1] - unique[i]).normalized;

                if (Vector3.Dot(before, after) > 0.999f)
                {
                    continue;
                }
            }

            result.Add(unique[i]);
        }

        return result;
    }

    /// <summary>
    /// 道全体を横に offset だけずらす (配管が重ならないように)。
    /// ずらす向きは進む向きに関係なく「東か北へ進むときの左」にそろえるので、同じ道を逆に進む配管とも重ならない。
    /// 角では、前の区間と次の区間のずれを足すと、ずらした2本の線の交わる点になる。
    /// </summary>
    private static List<Vector3> OffsetLane(List<Vector3> points, float offset)
    {
        if (Mathf.Approximately(offset, 0f) || points.Count < 2)
        {
            return points;
        }

        List<Vector3> result = new List<Vector3>();

        for (int i = 0; i < points.Count; i++)
        {
            Vector3 before = i > 0 ? GetSideOffset(points[i - 1], points[i], offset) : Vector3.zero;
            Vector3 after = i < points.Count - 1 ? GetSideOffset(points[i], points[i + 1], offset) : Vector3.zero;
            Vector3 shift;

            if (i == 0)
            {
                shift = after;
            }
            else if (i == points.Count - 1)
            {
                shift = before;
            }
            else if (Vector3.Dot(before.normalized, after.normalized) > 0.99f || before == Vector3.zero || after == Vector3.zero)
            {
                shift = before != Vector3.zero ? before : after;
            }
            else
            {
                shift = before + after;
            }

            result.Add(points[i] + shift);
        }

        return result;
    }

    private static Vector3 GetSideOffset(Vector3 from, Vector3 to, float offset)
    {
        Vector3 flat = to - from;
        flat.y = 0f;

        if (flat.sqrMagnitude < 0.0001f)
        {
            return Vector3.zero;
        }

        flat.Normalize();

        // 進む向きを東 (+x) か北 (+z) の向きにそろえる。
        if (flat.x < -0.5f || flat.z < -0.5f)
        {
            flat = -flat;
        }

        return new Vector3(-flat.z, 0f, flat.x) * offset;
    }

    private static float GetLaneOffset(int lane, int laneCount)
    {
        return (lane - (laneCount - 1) * 0.5f) * LANE_SPACING;
    }

    /// <summary>各点の下へ光線を飛ばし、床 (台の上・坂を含む) の高さに合わせる。想定の高さから離れすぎた当たりは使わない。戻り値は合わせた点の数。</summary>
    internal static int SnapToFloor(List<Vector3> points, Transform map)
    {
        int snapped = 0;

        for (int i = 0; i < points.Count; i++)
        {
            Vector3 world = map.TransformPoint(points[i]);
            Ray ray = new Ray(world + Vector3.up * 1.5f, Vector3.down);
            RaycastHit[] hits = Physics.RaycastAll(ray, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            float bestY = points[i].y;

            foreach (RaycastHit hit in hits)
            {
                float localY = map.InverseTransformPoint(hit.point).y;
                float difference = Mathf.Abs(localY - points[i].y);

                if (difference <= FLOOR_SNAP_TOLERANCE && difference < best)
                {
                    best = difference;
                    bestY = localY;
                }
            }

            if (best < float.MaxValue)
            {
                points[i] = new Vector3(points[i].x, bestY, points[i].z);
                snapped++;
            }
        }

        return snapped;
    }

    // ------------------------------------------
    // Meshes
    // ------------------------------------------

    /// <summary>折れ線に沿って、円柱の配管・角の球・継ぎ目の輪を並べる。座標は親 (マップの原点) から。</summary>
    internal static void BuildPipeMeshes(Transform parent, List<Vector3> points, Material pipeMaterial, Material ringMaterial)
    {
        Vector3 lift = Vector3.up * PIPE_RADIUS;

        for (int i = 1; i < points.Count; i++)
        {
            Vector3 a = points[i - 1] + lift;
            Vector3 b = points[i] + lift;
            Vector3 direction = b - a;
            float length = direction.magnitude;

            if (length < 0.01f)
            {
                continue;
            }

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction / length);
            CreatePart(parent, PrimitiveType.Cylinder, $"Segment_{i:00}", (a + b) * 0.5f, rotation, new Vector3(PIPE_RADIUS * 2f, length * 0.5f, PIPE_RADIUS * 2f), pipeMaterial);

            // 継ぎ目の輪: 区間の両端と、RING_SPACING ごと。
            int ringCount = Mathf.Max(1, Mathf.RoundToInt(length / RING_SPACING));

            for (int r = 0; r <= ringCount; r++)
            {
                Vector3 position = Vector3.Lerp(a, b, (float)r / ringCount);
                CreatePart(parent, PrimitiveType.Cylinder, $"Ring_{i:00}_{r:00}", position, rotation, new Vector3(PIPE_RADIUS * 2f * RING_RADIUS_RATIO, RING_THICKNESS * 0.5f, PIPE_RADIUS * 2f * RING_RADIUS_RATIO), ringMaterial);
            }

            if (i < points.Count - 1)
            {
                CreatePart(parent, PrimitiveType.Sphere, $"Joint_{i:00}", b, Quaternion.identity, Vector3.one * PIPE_RADIUS * 2f, pipeMaterial);
            }
        }
    }

    private static void CreatePart(Transform parent, PrimitiveType type, string name, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = localRotation;
        part.transform.localScale = localScale;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic);
    }

    internal static Material GetOrCreateMaterial(string path, Color color, float emission, float metallic, float smoothness, StringBuilder report)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");

        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        material = new Material(shader);
        material.SetColor("_BaseColor", color);
        material.SetColor("_Color", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);

        if (emission > 0f)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", color * emission);
        }

        AssetDatabase.CreateAsset(material, path);
        report.AppendLine($"・{path} を作った (色・光の強さはこのマテリアルで変えられる)。");
        return material;
    }

    private static void ShowReport(string text)
    {
        Debug.Log($"[{DIALOG_TITLE}]\n{text}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, text, "OK");
    }
}
