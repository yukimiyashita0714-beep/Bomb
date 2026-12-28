using System.Collections.Generic;
using System.Linq;
using Bomb.Battle;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// ステージ3 (巨大ロボの格納庫) を作るエディタ拡張。
/// ・P_Map_Hangar: 天井・坂・足場・ロボ・明かりをここで作り、壁と床は StageLookSetupMenu.RebuildHangar に任せる。
/// ・Sc_Hangar: Sc_Ship を複製して、マップを差し替え、ターゲット・敵・仕掛け・道しるべの配管を置き直す。
/// ・Sc_Title のステージ選択に 1-3 のボタンを足す。
/// 進み方: ドック → 吹き抜け → 左右どちらかの棟 → 坂で2階 → 橋 → ロボの胸の前の足場 (メインターゲット) → 飛び降りてドックへ脱出。
/// </summary>
public static class HangarMapBuilder
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>2階の床の高さ、棟の天井の高さ、吹き抜けの天井の高さ (m)。壁は 4m きざみで積む。</summary>
    public const float UPPER_FLOOR = 8f;
    public const float WING_HEIGHT = 16f;
    public const float HALL_HEIGHT = 20f;

    private const string MENU_PATH = "Bomb/Setup/Hangar Map/Build (P_Map_Hangar + Sc_Hangar)";
    private const string DIALOG_TITLE = "Hangar Map";
    private const string MAP_PATH = "Assets/_Project/Prefabs/P_Map_Hangar.prefab";
    private const string SHIP_MAP_PATH = "Assets/_Project/Prefabs/P_Map_Ship.prefab";
    private const string SCENE_PATH = "Assets/_Project/Scenes/Sc_Hangar.unity";
    private const string SHIP_SCENE_PATH = "Assets/_Project/Scenes/Sc_Ship.unity";
    private const string TITLE_SCENE_PATH = "Assets/_Project/Scenes/Sc_Title.unity";
    private const string FACTORY_FOLDER = "Assets/_Project/Materials/MapAsset/Factory";
    private const string GUIDE_ROOT_NAME = "--- GUIDE_PIPES ---";
    /// <summary>CameraDirector の Stage の HangarScene の番号。</summary>
    private const int CAMERA_STAGE = 3;

    private const string STAGE_LABEL = "1-3";
    private const string STAGE_BUTTON_NAME = "1-3Button";

    private const float SLAB_THICKNESS = 0.45f;
    private const float RAMP_THICKNESS = 0.4f;
    private const float PILLAR_SIZE = 0.9f;
    private const float RAIL_HEIGHT = 0.9f;

    /// <summary>坂。西は北へ、東は南へ上がる。</summary>
    private static readonly Rect WestRamp = Rect.MinMaxRect(2f, 60f, 8f, 76f);
    private static readonly Rect EastRamp = Rect.MinMaxRect(72f, 68f, 78f, 84f);

    /// <summary>坂の上の、2階の床を開けてある所。</summary>
    private static readonly Rect WestHole = Rect.MinMaxRect(0f, 60f, 8f, 76f);
    private static readonly Rect EastHole = Rect.MinMaxRect(72f, 68f, 80f, 84f);

    /// <summary>ロボの胸の前の足場と、左右の棟からの橋 (2階の高さ)。</summary>
    private static readonly Rect Platform = Rect.MinMaxRect(32f, 48f, 48f, 64f);
    private static readonly Rect WestBridge = Rect.MinMaxRect(16f, 54f, 32f, 60f);
    private static readonly Rect EastBridge = Rect.MinMaxRect(48f, 54f, 64f, 60f);

    private static readonly Vector3 RobotPosition = new Vector3(40f, 0f, 71f);
    private static readonly Vector3 MainTargetFloor = new Vector3(40f, UPPER_FLOOR, 56.5f);
    private static readonly Vector3 LockdownPosition = new Vector3(40f, 0f, 36f);

    /// <summary>Sc_Ship でのターゲットの足元と、移す先。</summary>
    private static readonly Vector3 ShipMainTargetFloor = new Vector3(40f, 4f, 114f);
    private static readonly Dictionary<string, (Vector3 From, Vector3 To)> SubTargetMoves = new Dictionary<string, (Vector3, Vector3)>
    {
        { "SubTarget_BottomLeft", (new Vector3(8f, 0f, 32f), new Vector3(8f, 0f, 32f)) },
        { "SubTarget_TopRight", (new Vector3(72f, 0f, 80f), new Vector3(72f, 0f, 96f)) },
        { "SubTarget_TopLeft", (new Vector3(8f, 0f, 80f), new Vector3(8f, UPPER_FLOOR, 96f)) },
        { "SubTarget_BottomRight", (new Vector3(72f, 0f, 32f), new Vector3(72f, UPPER_FLOOR, 32f)) },
    };

    /// <summary>爆弾を仕掛ける前の敵。</summary>
    private static readonly Vector3[] BeforeEnemies =
    {
        new Vector3(27f, 0f, 50f), new Vector3(53f, 0f, 50f), new Vector3(24f, 0f, 84f), new Vector3(56f, 0f, 84f),
        new Vector3(40f, 0f, 96f), new Vector3(12.5f, 0f, 49f), new Vector3(70f, 0f, 50f), new Vector3(12f, 0f, 96f),
        new Vector3(12f, UPPER_FLOOR, 46f), new Vector3(68f, UPPER_FLOOR, 76f), new Vector3(72f, UPPER_FLOOR, 98f), new Vector3(35f, UPPER_FLOOR, 50.5f),
    };

    /// <summary>爆弾を仕掛けたあとの敵。出口までの道に置く。</summary>
    private static readonly Vector3[] AfterEnemies =
    {
        new Vector3(26f, 0f, 36f), new Vector3(54f, 0f, 36f), new Vector3(20f, 0f, 60f), new Vector3(60f, 0f, 60f),
        new Vector3(29f, 0f, 27f), new Vector3(51f, 0f, 27f), new Vector3(30f, 0f, 14f), new Vector3(50f, 0f, 13f),
        new Vector3(40f, 0f, 44f),
    };

    private static readonly Vector3[] WestGuide =
    {
        new Vector3(39.5f, 0f, 4f), new Vector3(39.5f, 0f, 28f), new Vector3(22f, 0f, 28f), new Vector3(22f, 0f, 58f),
        new Vector3(5f, 0f, 58f), new Vector3(5f, 0f, 60f), new Vector3(5f, UPPER_FLOOR, 76f), new Vector3(5f, UPPER_FLOOR, 78f),
        new Vector3(12f, UPPER_FLOOR, 78f), new Vector3(12f, UPPER_FLOOR, 57f), new Vector3(35f, UPPER_FLOOR, 57f),
    };

    private static readonly Vector3[] EastGuide =
    {
        new Vector3(40.5f, 0f, 4f), new Vector3(40.5f, 0f, 28f), new Vector3(58f, 0f, 28f), new Vector3(58f, 0f, 86f),
        new Vector3(75f, 0f, 86f), new Vector3(75f, 0f, 84f), new Vector3(75f, UPPER_FLOOR, 68f), new Vector3(75f, UPPER_FLOOR, 66f),
        new Vector3(68f, UPPER_FLOOR, 66f), new Vector3(68f, UPPER_FLOOR, 57f), new Vector3(45f, UPPER_FLOOR, 57f),
    };


    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>マップのプレハブを作り直す。</summary>
    public static string BuildMap()
    {
        FactoryLookBuilder.Prepare();
        GameObject root = new GameObject("P_Map_Hangar");

        try
        {
            GameObject ship = AssetDatabase.LoadAssetAtPath<GameObject>(SHIP_MAP_PATH);
            BuildCeilings(root.transform, ship);
            BuildExitDoor(root.transform, ship);
            BuildStructures(CreateGroup(root.transform, "Structures"));
            BuildTowers(CreateGroup(root.transform, "Towers"));
            HangarRobotBuilder.Build(CreateGroup(root.transform, "RobotRoot"), RobotPosition);
            BuildLights(CreateGroup(root.transform, "Lights"));
            PrefabUtility.SaveAsPrefabAsset(root, MAP_PATH);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        string report = StageLookSetupMenu.RebuildHangar();
        RemoveMachinesOverHoles();
        return report;
    }

    /// <summary>Sc_Ship を複製して Sc_Hangar を作り直す。</summary>
    public static string BuildScene()
    {
        AssetDatabase.DeleteAsset(SCENE_PATH);

        if (!AssetDatabase.CopyAsset(SHIP_SCENE_PATH, SCENE_PATH))
        {
            throw new System.InvalidOperationException($"[{nameof(HangarMapBuilder)}] {SHIP_SCENE_PATH} を複製できない。");
        }

        Scene scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        Transform oldMap = FindRequired(scene, "P_Map_Ship");
        Transform environment = oldMap.parent;
        Object.DestroyImmediate(oldMap.gameObject);

        GameObject map = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MAP_PATH), environment);
        map.transform.SetAsFirstSibling();

        PlaceTargets(scene);
        PlaceEnemies(FindRequired(scene, EnemyPhaseSwitcher.BEFORE_ROOT_NAME), BeforeEnemies);
        PlaceEnemies(FindRequired(scene, EnemyPhaseSwitcher.AFTER_ROOT_NAME), AfterEnemies);
        FlyingEnemySetupMenu.PlaceInScene(scene);
        PlaceGimmicks(scene);
        SetupFinalExplosion(scene);
        SetupPlantCamera(scene);
        BuildGuidePipes(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuildSettings();
        return "Sc_Hangar を作った。";
    }

    /// <summary>Sc_Title のステージ選択に、Sc_Ship のボタンを複製して Sc_Hangar のボタンを足す。すでにあれば何もしない。</summary>
    public static string AddToStageSelect()
    {
        Scene scene = EditorSceneManager.OpenScene(TITLE_SCENE_PATH, OpenSceneMode.Single);

        if (Find(scene, STAGE_BUTTON_NAME) != null)
        {
            return "ステージ選択には、もう Sc_Hangar のボタンがある。";
        }

        Button ship = FindAll<Button>(scene).First(button => StartsStage(button, "Sc_Ship"));
        Button hangar = Object.Instantiate(ship.gameObject, ship.transform.parent).GetComponent<Button>();
        hangar.name = STAGE_BUTTON_NAME;
        hangar.transform.SetSiblingIndex(ship.transform.GetSiblingIndex() + 1);

        foreach (TMP_Text text in hangar.GetComponentsInChildren<TMP_Text>(true))
        {
            text.text = STAGE_LABEL;
        }

        // ボタンが1つ増えるので、一番下の BACK が画面から出ないように、並びを1段ぶん上げる。
        RectTransform panel = (RectTransform)ship.transform.parent;
        float spacing = panel.TryGetComponent(out VerticalLayoutGroup layout) ? layout.spacing : 0f;
        panel.anchoredPosition += Vector2.up * (((RectTransform)ship.transform).rect.height + spacing);

        TitleUI titleUI = Object.FindFirstObjectByType<TitleUI>(FindObjectsInactive.Include);

        for (int i = hangar.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(hangar.onClick, i);
        }

        UnityEventTools.AddStringPersistentListener(hangar.onClick, titleUI.OnStartStage, "Sc_Hangar");

        // 上下キー・十字キーの移動先に、Ship と、その下のボタンの間として入れる。
        Navigation shipNavigation = ship.navigation;
        Selectable below = shipNavigation.selectOnDown;
        shipNavigation.selectOnDown = hangar;
        ship.navigation = shipNavigation;
        hangar.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = ship, selectOnDown = below };

        if (below != null)
        {
            Navigation belowNavigation = below.navigation;
            belowNavigation.selectOnUp = hangar;
            below.navigation = belowNavigation;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "ステージ選択に Sc_Hangar のボタンを足した。";
    }


    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    private static void Run()
    {
        bool isConfirmed = EditorUtility.DisplayDialog(
            DIALOG_TITLE, "P_Map_Hangar と Sc_Hangar を作り直す。\n(どちらも、手で足した変更は消える)", "作り直す", "やめる");

        if (!isConfirmed || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{BuildMap()}\n{BuildScene()}", "OK");
    }

    // ------------------------------------------
    // Map
    // ------------------------------------------

    /// <summary>天井は Ship の天井の板 (4m 四方) を写して並べる。</summary>
    private static void BuildCeilings(Transform root, GameObject ship)
    {
        Transform group = CreateGroup(root, "Ceilings");
        Transform source = ship.transform.Find("Ceilings").GetChild(0);
        Bounds bounds = GetBounds(source.Cast<Transform>().Where(child => child.name != "Backing").Append(source));
        Vector3 offset = source.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

        PlaceCeiling(group, source, offset, bounds.size, Rect.MinMaxRect(24f, 0f, 56f, 24f), UPPER_FLOOR);
        PlaceCeiling(group, source, offset, bounds.size, Rect.MinMaxRect(16f, 24f, 64f, 104f), HALL_HEIGHT);
        PlaceCeiling(group, source, offset, bounds.size, Rect.MinMaxRect(0f, 24f, 16f, 104f), WING_HEIGHT);
        PlaceCeiling(group, source, offset, bounds.size, Rect.MinMaxRect(64f, 24f, 80f, 104f), WING_HEIGHT);
    }

    private static void PlaceCeiling(Transform group, Transform source, Vector3 offset, Vector3 size, Rect rect, float height)
    {
        int countX = Mathf.RoundToInt(rect.width / size.x);
        int countZ = Mathf.RoundToInt(rect.height / size.z);

        for (int x = 0; x < countX; x++)
        {
            for (int z = 0; z < countZ; z++)
            {
                Transform tile = Object.Instantiate(source.gameObject, group).transform;
                tile.name = $"Ceiling_{rect.xMin + size.x * x:0}_{rect.yMin + size.z * z:0}";
                tile.SetPositionAndRotation(
                    new Vector3(rect.xMin + size.x * (x + 0.5f), height, rect.yMin + size.z * (z + 0.5f)) + offset, source.rotation);
            }
        }
    }

    /// <summary>出口の扉は Ship と同じ位置なので、そのまま写す。</summary>
    private static void BuildExitDoor(Transform root, GameObject ship)
    {
        Transform source = ship.transform.Find("Doors/Door_Z0_37-43");
        Transform door = Object.Instantiate(source.gameObject, CreateGroup(root, "Doors")).transform;
        door.name = source.name;
        door.SetPositionAndRotation(source.position, source.rotation);
    }

    private static void BuildStructures(Transform group)
    {
        BuildRamp(group, "Ramp_West", WestRamp, true);
        BuildRamp(group, "Ramp_East", EastRamp, false);

        // 足場は、飛び散るように 4 枚に分ける。
        for (int i = 0; i < 4; i++)
        {
            Vector2 center = new Vector2(Platform.center.x + (i % 2 == 0 ? -4f : 4f), Platform.center.y + (i < 2 ? -4f : 4f));
            AddDeck(group, $"Platform_{i + 1}", center, new Vector2(8f, 8f));
        }

        foreach (Rect bridge in new[] { WestBridge, EastBridge })
        {
            for (int i = 0; i < 2; i++)
            {
                AddDeck(group, $"Bridge_{bridge.xMin:0}_{i + 1}", new Vector2(bridge.xMin + 4f + 8f * i, bridge.center.y), new Vector2(8f, bridge.height));
            }

            foreach (float z in new[] { bridge.yMin + 0.1f, bridge.yMax - 0.1f })
            {
                AddRail(group, new Vector3(bridge.center.x, UPPER_FLOOR, z), new Vector3(bridge.width, RAIL_HEIGHT, 0.12f));
            }
        }

        // 足場の手すり。南側は、脱出のときに飛び降りられるように開けておく。
        AddRail(group, new Vector3(40f, UPPER_FLOOR, Platform.yMax - 0.1f), new Vector3(16f, RAIL_HEIGHT, 0.12f));

        foreach (float x in new[] { Platform.xMin + 0.1f, Platform.xMax - 0.1f })
        {
            AddRail(group, new Vector3(x, UPPER_FLOOR, 62f), new Vector3(0.12f, RAIL_HEIGHT, 4f));
            AddRail(group, new Vector3(x, UPPER_FLOOR, 51f), new Vector3(0.12f, RAIL_HEIGHT, 6f));
        }

        AddBox(group, "JumpEdge", new Vector3(40f, UPPER_FLOOR + 0.02f, Platform.yMin + 0.3f), new Vector3(16f, 0.04f, 0.5f), "Door");

        // 坂の穴に落ちないように、2階の縁に手すりを付ける。
        AddRail(group, new Vector3(WestHole.xMax + 0.1f, UPPER_FLOOR, 67f), new Vector3(0.12f, RAIL_HEIGHT, 14f));
        AddRail(group, new Vector3(4f, UPPER_FLOOR, WestHole.yMin - 0.1f), new Vector3(7f, RAIL_HEIGHT, 0.12f));
        AddRail(group, new Vector3(EastHole.xMin - 0.1f, UPPER_FLOOR, 77f), new Vector3(0.12f, RAIL_HEIGHT, 14f));
        AddRail(group, new Vector3(76f, UPPER_FLOOR, EastHole.yMax + 0.1f), new Vector3(7f, RAIL_HEIGHT, 0.12f));

        float pillarHeight = UPPER_FLOOR - SLAB_THICKNESS;

        foreach (float x in new[] { Platform.xMin + 1f, Platform.xMax - 1f })
        {
            foreach (float z in new[] { Platform.yMin + 1f, Platform.yMax - 1f })
            {
                AddBox(group, "Pillar", new Vector3(x, pillarHeight * 0.5f, z), new Vector3(PILLAR_SIZE, pillarHeight, PILLAR_SIZE), "DoorFrame");
            }
        }

        // 弾よけ。金属の台は壊れず、木箱の色の箱は壊せる。
        foreach (Vector3 point in new[] { new Vector3(28f, 0f, 44f), new Vector3(52f, 0f, 44f), new Vector3(28f, 0f, 80f), new Vector3(52f, 0f, 80f), new Vector3(40f, 0f, 88f) })
        {
            AddBox(group, "Cover", point + Vector3.up * 0.75f, new Vector3(5f, 1.5f, 1.2f), "Cover");
        }

        foreach (Vector3 point in new[]
        {
            new Vector3(30f, 0f, 6f), new Vector3(19f, 0f, 36f), new Vector3(61f, 0f, 36f), new Vector3(34f, 0f, 93f), new Vector3(36.2f, 0f, 93f),
            new Vector3(47f, 0f, 94f), new Vector3(19f, 0f, 98f), new Vector3(61f, 0f, 98f), new Vector3(70f, UPPER_FLOOR, 46f), new Vector3(10f, UPPER_FLOOR, 84f),
        })
        {
            GameObject crate = CreateCube("Crate", group, point + Vector3.up, Vector3.one * 2f, "Crate");
            StageLookSetupMenu.MakeDecorationBreakable(crate.transform.parent.gameObject);
        }
    }

    private static void BuildRamp(Transform group, string name, Rect rect, bool isRisingNorth)
    {
        float slope = Mathf.Sqrt(UPPER_FLOOR * UPPER_FLOOR + rect.height * rect.height);
        float angle = Mathf.Atan2(UPPER_FLOOR, rect.height) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.Euler(isRisingNorth ? -angle : angle, 0f, 0f);
        Vector3 surface = new Vector3(rect.center.x, UPPER_FLOOR * 0.5f, rect.center.y);

        GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ramp.name = name;
        ramp.transform.SetParent(group, false);
        ramp.transform.localRotation = rotation;
        ramp.transform.localPosition = surface + rotation * (Vector3.down * (RAMP_THICKNESS * 0.5f));
        ramp.transform.localScale = new Vector3(rect.width, RAMP_THICKNESS, slope);
        ramp.GetComponent<MeshRenderer>().sharedMaterial = LoadFactory("Cover");
        ramp.layer = LayerMask.NameToLayer("Ground");
    }

    private static void AddDeck(Transform group, string name, Vector2 center, Vector2 size)
    {
        AddBox(group, name, new Vector3(center.x, UPPER_FLOOR - SLAB_THICKNESS * 0.5f, center.y), new Vector3(size.x, SLAB_THICKNESS, size.y), "Wall");
    }

    private static void AddRail(Transform group, Vector3 bottom, Vector3 size)
    {
        // 上の棒と、細い水色の線
        GameObject unit = new GameObject("Rail");
        unit.transform.SetParent(group, false);
        unit.transform.localPosition = bottom;
        bool isAlongX = size.x > size.z;
        float length = Mathf.Max(size.x, size.z);
        AddCubeTo(unit.transform, new Vector3(0f, size.y - 0.06f, 0f), new Vector3(size.x, 0.12f, size.z), "DoorFrame");
        AddCubeTo(unit.transform, new Vector3(0f, size.y * 0.5f, 0f), isAlongX ? new Vector3(size.x, 0.05f, 0.05f) : new Vector3(0.05f, 0.05f, size.z), "Energy");
        int posts = Mathf.Max(2, Mathf.RoundToInt(length / 2f) + 1);

        for (int i = 0; i < posts; i++)
        {
            float along = Mathf.Lerp(-length * 0.5f + 0.06f, length * 0.5f - 0.06f, i / (posts - 1f));
            AddCubeTo(unit.transform, isAlongX ? new Vector3(along, size.y * 0.5f, 0f) : new Vector3(0f, size.y * 0.5f, along), new Vector3(0.12f, size.y, 0.12f), "DoorFrame");
        }

        StageLookSetupMenu.MakeExplodable(unit);
    }

    /// <summary>ロボの左右に立つ整備用の塔。肩へ腕を伸ばしてロボを支える。</summary>
    private static void BuildTowers(Transform group)
    {
        foreach (float side in new[] { -1f, 1f })
        {
            float x = RobotPosition.x + 9.5f * side;

            for (int level = 0; level < 4; level++)
            {
                GameObject unit = new GameObject($"Tower_{(side < 0f ? "West" : "East")}_{level + 1}");
                unit.transform.SetParent(group, false);
                unit.transform.localPosition = new Vector3(x, 4f * level, RobotPosition.z);
                AddCubeTo(unit.transform, new Vector3(0f, 2f, 0f), new Vector3(1.7f, 4f, 1.7f), "Wall");
                AddCubeTo(unit.transform, new Vector3(0f, 3.85f, 0f), new Vector3(3f, 0.3f, 3f), "DoorFrame");
                AddCubeTo(unit.transform, new Vector3(0f, 2f, -0.88f), new Vector3(0.3f, 3f, 0.05f), "Energy");

                foreach (float postX in new[] { -1.3f, 1.3f })
                {
                    foreach (float postZ in new[] { -1.3f, 1.3f })
                    {
                        AddCubeTo(unit.transform, new Vector3(postX, 2f, postZ), new Vector3(0.22f, 4f, 0.22f), "Pipe");
                    }
                }

                StageLookSetupMenu.MakeExplodable(unit);
            }

            // 肩をつかむ腕と、腰の高さの作業台
            GameObject arm = new GameObject($"TowerArm_{(side < 0f ? "West" : "East")}");
            arm.transform.SetParent(group, false);
            arm.transform.localPosition = new Vector3(x - 2.9f * side, 13.4f, RobotPosition.z);
            AddCubeTo(arm.transform, Vector3.zero, new Vector3(3.4f, 0.5f, 0.7f), "Door");
            AddCubeTo(arm.transform, new Vector3(-1.5f * side, 0f, 0f), new Vector3(0.4f, 1.6f, 1.8f), "DoorFrame");
            StageLookSetupMenu.MakeExplodable(arm);
        }
    }

    private static void BuildLights(Transform group)
    {
        Color hall = new Color(0.72f, 0.92f, 1f);
        Color room = new Color(0.9f, 0.96f, 1f);

        foreach (float x in new[] { 26f, 54f })
        {
            foreach (float z in new[] { 34f, 56f, 78f, 97f })
            {
                AddLight(group, "Li_Hall", new Vector3(x, 15f, z), hall, 7f, 26f);
            }
        }

        // ロボの正面と足元を照らす。
        AddLight(group, "Li_Robot_Front", new Vector3(40f, 16.5f, 60f), Color.white, 9f, 20f);
        AddLight(group, "Li_Robot_Legs", new Vector3(40f, 4f, 62f), new Color(0.3f, 0.85f, 1f), 5f, 14f);

        foreach (float x in new[] { 8f, 72f })
        {
            foreach (float z in new[] { 32f, 48f, 64f, 80f, 96f })
            {
                AddLight(group, "Li_Wing_Lower", new Vector3(x, 6f, z), room, 2.2f, 14f);
                AddLight(group, "Li_Wing_Upper", new Vector3(x, UPPER_FLOOR + 6f, z), room, 2.4f, 14f);
            }
        }

        AddLight(group, "Li_Dock", new Vector3(40f, 6f, 12f), room, 2.8f, 24f);
        AddLight(group, "Li_Door_Exit", new Vector3(40f, 5f, 1f), new Color(0.3f, 0.55f, 1f), 2.5f, 8f);
    }

    private static void AddLight(Transform group, string name, Vector3 position, Color color, float intensity, float range)
    {
        Light light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(group, false);
        light.transform.localPosition = position;
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }

    /// <summary>爆弾を設置したときに逃げ道を映すカメラを、格納庫用の道筋に切り替える。</summary>
    private static void SetupPlantCamera(Scene scene)
    {
        foreach (CameraDirector director in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CameraDirector>(true)))
        {
            SerializedObject serialized = new SerializedObject(director);
            serialized.FindProperty("_stage").enumValueIndex = CAMERA_STAGE;
            serialized.FindProperty("_isPlantAnimationEnabled").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    /// <summary>2階の床が無い所 (坂の上) に付いた機械は、宙に浮くので外す。</summary>
    private static void RemoveMachinesOverHoles()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(MAP_PATH);

        try
        {
            foreach (Transform unit in root.transform.Find("Decorations").Cast<Transform>().ToList())
            {
                Vector2 point = new Vector2(Mathf.Clamp(unit.position.x, 0.5f, 79.5f), unit.position.z);
                bool isOverHole = WestHole.Contains(point) || EastHole.Contains(point);

                if (unit.name.StartsWith("Machine_") && unit.position.y > UPPER_FLOOR - 1f && isOverHole)
                {
                    Object.DestroyImmediate(unit.gameObject);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, MAP_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ------------------------------------------
    // Scene
    // ------------------------------------------

    private static void PlaceTargets(Scene scene)
    {
        foreach (MainTarget target in FindAll<MainTarget>(scene))
        {
            if (new SerializedObject(target).FindProperty("_mainBomb").boolValue)
            {
                target.transform.position += MainTargetFloor - ShipMainTargetFloor;
            }
            else if (SubTargetMoves.TryGetValue(target.name, out (Vector3 From, Vector3 To) move))
            {
                target.transform.position += move.To - move.From;
            }
            else
            {
                Debug.LogWarning($"[{nameof(HangarMapBuilder)}] 置き場所を決めていないターゲット: {target.name}", target);
            }
        }
    }

    private static void PlaceEnemies(Transform root, Vector3[] positions)
    {
        // 飛ぶ敵は FlyingEnemySetupMenu が置くので、ここでは数えず、動かしも消しもしない。
        List<Transform> enemies = root.Cast<Transform>()
            .Where(child => child.GetComponentInChildren<EnemyHealth>(true) != null && child.GetComponent<FlyingEnemyMover>() == null)
            .ToList();

        if (enemies.Count < positions.Length)
        {
            Debug.LogWarning($"[{nameof(HangarMapBuilder)}] {root.name} の敵が足りない: {enemies.Count} / {positions.Length}");
        }

        for (int i = 0; i < enemies.Count; i++)
        {
            if (i >= positions.Length)
            {
                Object.DestroyImmediate(enemies[i].gameObject);
                continue;
            }

            enemies[i].name = $"P_Enemy_Turret_{root.name}_{i + 1:00}";

            // Sc_Ship の敵はどれも床 (y=0) の上に置いてあるので、足元の高さのずれはそのまま使う。
            Vector3 look = new Vector3(40f, 0f, 6f) - positions[i];
            look.y = 0f;
            enemies[i].SetPositionAndRotation(positions[i] + Vector3.up * enemies[i].position.y, Quaternion.LookRotation(look, Vector3.up));
        }
    }

    private static void PlaceGimmicks(Scene scene)
    {
        FindRequired(scene, "P_Gimmick_Lockdown").position = LockdownPosition;

        // Ship の間取りに合わせた物は使わない。
        Transform gameplay = FindRequired(scene, "Gameplay");

        foreach (Transform child in gameplay.Cast<Transform>().ToList())
        {
            bool isOtherGimmick = child.name.StartsWith("P_Gimmick_") && child.name != "P_Gimmick_Lockdown";

            if (isOtherGimmick || child.name == "PatrolRoutes")
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }
    }

    private static void SetupFinalExplosion(Scene scene)
    {
        SerializedObject director = new SerializedObject(FindAll<FinalExplosionDirector>(scene).First());
        director.FindProperty("_mainAreaCenter").vector3Value = new Vector3(40f, 10f, 72f);
        director.FindProperty("_mainAreaSize").vector3Value = new Vector3(49.6f, 24f, 66f);
        director.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildGuidePipes(Scene scene)
    {
        Transform root = FindRequired(scene, GUIDE_ROOT_NAME);

        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(root.GetChild(i).gameObject);
        }

        Material pipe = AssetDatabase.LoadAssetAtPath<Material>(ShipGuidePipeBuilder.PIPE_MATERIAL_PATH);
        Material ring = AssetDatabase.LoadAssetAtPath<Material>(ShipGuidePipeBuilder.RING_MATERIAL_PATH);

        foreach ((string Name, Vector3[] Points) route in new[] { ("Pipe_West_To_Main", WestGuide), ("Pipe_East_To_Main", EastGuide) })
        {
            Transform parent = CreateGroup(root, route.Name);
            ShipGuidePipeBuilder.BuildPipeMeshes(parent, route.Points.ToList(), pipe, ring);
        }
    }

    /// <summary>押したときに sceneName のステージを始めるボタンか。ボタンの名前は変わることがあるので使わない。</summary>
    private static bool StartsStage(Button button, string sceneName)
    {
        SerializedProperty calls = new SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");

        for (int i = 0; i < calls.arraySize; i++)
        {
            if (calls.GetArrayElementAtIndex(i).FindPropertyRelative("m_Arguments.m_StringArgument").stringValue == sceneName)
            {
                return true;
            }
        }

        return false;
    }

    private static void AddToBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();

        if (scenes.All(scene => scene.path != SCENE_PATH))
        {
            scenes.Add(new EditorBuildSettingsScene(SCENE_PATH, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }

    // ------------------------------------------
    // Helpers
    // ------------------------------------------

    private static Transform CreateGroup(Transform parent, string name)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static void AddBox(Transform group, string name, Vector3 center, Vector3 size, string material)
    {
        StageLookSetupMenu.MakeExplodable(CreateCube(name, group, center, size, material).transform.parent.gameObject);
    }

    private static GameObject CreateCube(string name, Transform group, Vector3 center, Vector3 size, string material)
    {
        Transform unit = CreateGroup(group, name);
        unit.localPosition = center;
        return AddCubeTo(unit, Vector3.zero, size, material);
    }

    private static GameObject AddCubeTo(Transform unit, Vector3 center, Vector3 size, string material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        cube.name = $"Box_{material}";
        cube.transform.SetParent(unit, false);
        cube.transform.localPosition = center;
        cube.transform.localScale = size;
        cube.GetComponent<MeshRenderer>().sharedMaterial = LoadFactory(material);
        return cube;
    }

    private static Material LoadFactory(string key)
    {
        return AssetDatabase.LoadAssetAtPath<Material>($"{FACTORY_FOLDER}/M_Factory_{key}.mat");
    }

    private static Bounds GetBounds(IEnumerable<Transform> targets)
    {
        Renderer[] renderers = targets.SelectMany(target => target.GetComponents<Renderer>()).ToArray();
        Bounds bounds = renderers[0].bounds;

        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        return bounds;
    }

    private static List<T> FindAll<T>(Scene scene) where T : Component
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToList();
    }

    private static Transform Find(Scene scene, string name)
    {
        return FindAll<Transform>(scene).FirstOrDefault(transform => transform.name == name);
    }

    private static Transform FindRequired(Scene scene, string name)
    {
        Transform found = Find(scene, name);

        if (found == null)
        {
            throw new System.InvalidOperationException($"[{nameof(HangarMapBuilder)}] {scene.name} に {name} が無い。");
        }

        return found;
    }
}
