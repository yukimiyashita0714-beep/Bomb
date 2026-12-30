using Bomb.Battle;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ステージ (P_Map_Tutorial / P_Map_Ship) の壁と床を、部屋の中から見て違和感が無いように並べ直すエディタ拡張。
/// ・外壁: 模様のある厚い板1種類にそろえ、表を部屋の中へ向ける。裏の面を壁の線に合わせるので、床・天井との間にすき間が出ない。
/// ・部屋を分ける壁: 板を背中合わせに2枚置き、どちらの部屋からも表が見えるようにする。壊れるときは2枚で1つの壁として壊れる。
/// ・床: 部屋ごとに、縁の付いた板を角と壁ぎわに合わせ、真ん中は縁の無い板にする。
/// ・天井: 板はそのままで、継ぎ目から外が見えないように裏に板を足す (最後の爆発では天井板と一緒に飛ぶ)。
/// ・見た目: FactoryLookBuilder で SF の工場の柄と飾りを付ける。
/// シャッター・照明・敵などには触らない。何度実行しても同じ結果になる (前の壁と床を消して作り直す)。
/// 壁や床に手で足した変更は消えるので注意。
/// </summary>
public static class StageLookSetupMenu
{
    // ==========================================
    // Types
    // ==========================================

    /// <summary>壁の種類。使う板と、壊れ方が決まる。</summary>
    private enum WallKind
    {
        /// <summary>外壁。グレネードでは壊れず、最後の爆発で飛ぶ。</summary>
        Exterior,

        /// <summary>部屋の仕切り。2m の板で、壊せる。</summary>
        Partition,

        /// <summary>構造の壁・金庫室の壁。4m の板で、壊せる。</summary>
        Bulkhead,

        /// <summary>シャッターの上など、両側から見えるが壊れない壁。</summary>
        SolidDivider,
    }

    /// <summary>まっすぐな壁1本 (x か z のどちらかが一定)。</summary>
    private readonly struct Wall
    {
        public readonly WallKind Kind;
        public readonly bool IsXLine;
        public readonly float Line;
        public readonly float Min;
        public readonly float Max;
        public readonly float Bottom;
        public readonly float Top;

        /// <summary>表を向ける向き (線に直角な軸の + か -)。両面の壁では使わない。</summary>
        public readonly float Facing;

        public Wall(WallKind kind, bool isXLine, float line, float min, float max, float bottom, float top, float facing = 1f)
        {
            Kind = kind;
            IsXLine = isXLine;
            Line = line;
            Min = min;
            Max = max;
            Bottom = bottom;
            Top = top;
            Facing = facing;
        }

        public bool IsBreakable => Kind == WallKind.Partition || Kind == WallKind.Bulkhead;
        public bool IsDoubleSided => Kind != WallKind.Exterior;
        public Vector3 Normal => (IsXLine ? Vector3.right : Vector3.forward) * Facing;

        public Vector3 GetPoint(float along, float height)
        {
            return IsXLine ? new Vector3(Line, height, along) : new Vector3(along, height, Line);
        }
    }

    /// <summary>扉の枠が入る場所。ここには壁を置かない。</summary>
    private readonly struct Opening
    {
        public readonly bool IsXLine;
        public readonly float Line;
        public readonly float Center;

        public Opening(bool isXLine, float line, float center)
        {
            IsXLine = isXLine;
            Line = line;
            Center = center;
        }
    }

    /// <summary>1つのステージの並べ方。</summary>
    private class Stage
    {
        public string PrefabPath;

        /// <summary>壊せる壁の色違いマテリアルの名前の終わり。</summary>
        public string BreakableSuffix;

        /// <summary>壁の飾りを入れるグループ。壁とは別に壊せるように、壁の子にはしない。</summary>
        public Transform Decorations;

        public readonly List<Wall> Walls = new List<Wall>();
        public readonly List<Opening> Openings = new List<Opening>();

        /// <summary>Walls のうち、上が天井に付いていない壁。下の板が壊れたら上の板も一緒に崩れるようにする。</summary>
        public readonly List<Wall> FreeStandingWalls = new List<Wall>();
        public readonly List<Rect> Rooms = new List<Rect>();

        /// <summary>2階の床。最後の爆発で飛ぶように、1枚ずつ分けて作る。</summary>
        public readonly List<Rect> UpperRooms = new List<Rect>();

        /// <summary>2階の床の高さ。0 なら2階は無い。この高さから始まる外壁には、1階と同じように飾りを付ける。</summary>
        public float UpperFloorHeight;
    }

    /// <summary>部品のモデルと、根元から見た見た目の範囲 (倍率 1)。</summary>
    private class Part
    {
        public GameObject Model;
        public Bounds Bounds;
    }

    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH_TUTORIAL = "Bomb/Setup/Stage Look/Rebuild Walls And Floors (P_Map_Tutorial)";
    private const string MENU_PATH_SHIP = "Bomb/Setup/Stage Look/Rebuild Walls And Floors (P_Map_Ship)";
    private const string MENU_PATH_HANGAR = "Bomb/Setup/Stage Look/Rebuild Walls And Floors (P_Map_Hangar)";
    private const string DIALOG_TITLE = "Stage Look";
    private const string TUTORIAL_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Tutorial.prefab";
    private const string SHIP_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Ship.prefab";
    private const string HANGAR_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Hangar.prefab";
    private const string BLOCK_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_DestructibleBlockData.asset";
    private const string WALL_DEBRIS_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_WallDebrisData.asset";
    private const string MATERIAL_FOLDER_PATH = "Assets/_Project/Materials/MapAsset";
    private const string UNDERLAY_MATERIAL_PATH = "Assets/_Project/Materials/MapAsset/M_StageUnderlay.mat";
    private const string BACKDROP_MATERIAL_PATH = "Assets/_Project/Materials/Explosion/M_ExplosionBackdrop.mat";
    private const string ROOF_COVER_MATERIAL_PATH = "Assets/_Project/Materials/MapAsset/M_StageRoofCover.mat";
    private const string FBX_ROOT = "Assets/Asset/Modular_Spaceship_Level/FBX";
    private const string SOLID_SUFFIX = "_Solid";

    private const string EXTERIOR_GROUP = "Walls_Exterior";
    private const string BREAKABLE_GROUP = "Walls_Breakable";
    private const string FLOOR_GROUP = "Floors";
    private const string UPPER_FLOOR_GROUP = "Floors_Upper";
    private const string PROP_GROUP = "WallProps";
    private const string DECORATION_GROUP = "Decorations";
    private const string CEILING_GROUP = "Ceilings";
    private const string BACKING_NAME = "Backing";

    private const string LARGE_PANEL = "Walls/Module_Ss_wall_2xK_thick1";
    private const string SMALL_PANEL = "Walls/Module_Ss_wall_1X_E1";
    private const string FLOOR_PREFIX = "Floor/Module_Ss_floor_S2x_";
    private const int FLOOR_PLAIN = 9;

    /// <summary>縁の付いた床板の番号。[南北 (0 = 南, 1 = 中, 2 = 北), 東西 (0 = 西, 1 = 中, 2 = 東)]。</summary>
    private static readonly int[,] FloorNumbers = { { 3, 2, 1 }, { 5, FLOOR_PLAIN, 4 }, { 8, 7, 6 } };

    private const float ASSET_SCALE = 2f;
    private const float LARGE_STEP = 4f;
    private const float SMALL_STEP = 2f;
    private const float TILE_SIZE = 4f;

    /// <summary>背中合わせの壁は、1枚ずつを少し薄くする (元の倍率 2 に対する厚みの倍率)。</summary>
    private const float LARGE_DIVIDER_DEPTH = 1.2f;
    private const float SMALL_DIVIDER_DEPTH = 1f;

    /// <summary>隣の板と重ねる長さ (m)。継ぎ目から光が漏れないように。</summary>
    private const float PANEL_OVERLAP = 0.01f;

    /// <summary>一番上の段は、天井板の裏へ少し食い込ませて天井ぎわをふさぐ (m)。</summary>
    private const float CEILING_OVERLAP = 0.15f;

    /// <summary>外壁の板の裏に付ける、継ぎ目をふさぐ板の厚さと、板からはみ出す長さ (m)。</summary>
    private const float WALL_BACKING_THICKNESS = 0.04f;
    private const float WALL_BACKING_MARGIN = 0.1f;

    /// <summary>これより細い板は作らず、隣の板に足す (m)。</summary>
    private const float MIN_PANEL_LENGTH = 0.6f;

    private const float DOOR_HALF_WIDTH = 2f;
    private const float DOOR_HEIGHT = 4f;

    /// <summary>床板を壁の線からこれだけ内側に置き、縁の模様が壁の下に隠れないようにする (m)。</summary>
    private const float FLOOR_INSET = 0.12f;

    /// <summary>2階の床板の下に敷く板の、上の面の深さと厚み (m)。</summary>
    private const float UPPER_SLAB_TOP = 0.1f;
    private const float UPPER_SLAB_THICKNESS = 0.35f;
    private const float SILL_HEIGHT = 0.1f;

    /// <summary>床板は網目で下が透けるので、すぐ下に暗い板を敷く。その上の面の高さと、部屋の外へはみ出す長さ (m)。</summary>
    private const float UNDERLAY_TOP = -0.12f;
    private const float UNDERLAY_MARGIN = 0.1f;

    /// <summary>天井板の継ぎ目をふさぐ板の、天井の下の面からの高さと、天井板からはみ出す長さ (m)。</summary>
    private const float CEILING_BACKING_HEIGHT = 0.34f;
    private const float CEILING_BACKING_MARGIN = 0.4f;
    private const float CEILING_BACKING_THICKNESS = 0.02f;

    /// <summary>これより縦に長い小物 (画面など) は、壁の平らな所に収まるようにこの高さへ置く (m)。</summary>
    private const float TALL_PROP_SIZE = 1f;
    private const string DISPLAY_MATERIAL = "_mat_Display3";
    private const float TALL_PROP_HEIGHT = 1.35f;
    private const float PROP_MARGIN = 0.02f;
    private const float MIN_BOX_SIZE = 0.05f;

    private static readonly Dictionary<string, Part> PartCache = new Dictionary<string, Part>();
    private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>チュートリアルの壁と床を並べ直して保存する。</summary>
    public static string RebuildTutorial()
    {
        return Rebuild(CreateTutorialStage());
    }

    /// <summary>Ship の壁と床を並べ直して保存する。</summary>
    public static string RebuildShip()
    {
        return Rebuild(CreateShipStage());
    }

    /// <summary>ステージ3 (格納庫) の壁と床を作り直す。天井や足場、動力炉は HangarMapBuilder が作る。</summary>
    public static string RebuildHangar()
    {
        string report = Rebuild(CreateHangarStage());
        HangarMapBuilder.FinishRebuild();
        return report;
    }

    /// <summary>
    /// 今の P_Map_Hangar に、中の仕切り (AddHangarInnerWalls の壁) だけを足す。もうあれば作り直す。
    /// ほかの壁や床、手で足した変更は残る。
    /// </summary>
    public static string AddHangarWalls()
    {
        PartCache.Clear();
        MaterialCache.Clear();
        FactoryLookBuilder.Prepare();
        Stage stage = new Stage { PrefabPath = HANGAR_PREFAB_PATH, BreakableSuffix = "_Worn", UpperFloorHeight = HangarMapBuilder.UPPER_FLOOR };
        AddHangarInnerWalls(stage);
        GameObject root = PrefabUtility.LoadPrefabContents(HANGAR_PREFAB_PATH);

        try
        {
            Transform breakable = root.transform.Find(BREAKABLE_GROUP);
            int panelCount = 0;

            foreach (Wall wall in stage.Walls)
            {
                foreach (Transform old in FindPanels(breakable, wall))
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                panelCount += BuildWall(wall, breakable, stage);
            }

            LinkWallRows(breakable, stage);
            FactoryLookBuilder.ApplyMaterials(breakable.gameObject);
            PrefabUtility.SaveAsPrefabAsset(root, HANGAR_PREFAB_PATH);
            return $"P_Map_Hangar: 仕切り {stage.Walls.Count} 本、板 {panelCount} 枚";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH_HANGAR)]
    private static void RunHangar()
    {
        ConfirmAndRun("P_Map_Hangar", RebuildHangar);
    }

    [MenuItem(MENU_PATH_TUTORIAL)]
    private static void RunTutorial()
    {
        ConfirmAndRun("P_Map_Tutorial", RebuildTutorial);
    }

    [MenuItem(MENU_PATH_SHIP)]
    private static void RunShip()
    {
        ConfirmAndRun("P_Map_Ship", RebuildShip);
    }

    private static void ConfirmAndRun(string mapName, System.Func<string> rebuild)
    {
        if (EditorUtility.DisplayDialog(DIALOG_TITLE, $"{mapName} の壁と床を作り直す。\n(壁と床に手で足した変更は消える)", "作り直す", "やめる"))
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, rebuild(), "OK");
        }
    }

    // ------------------------------------------
    // Layout
    // ------------------------------------------

    private static Stage CreateTutorialStage()
    {
        // 通路の左右の壁の線。シャッター (x34〜46.6) の両端に合わせる。
        const float CorridorMin = 33.85f;
        const float CorridorMax = 46.6f;

        Stage stage = new Stage { PrefabPath = TUTORIAL_PREFAB_PATH, BreakableSuffix = "_Breakable" };

        // スタートの部屋
        stage.Walls.Add(new Wall(WallKind.Exterior, true, 24f, 0f, 24f, 0f, 8f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, true, 56f, 0f, 24f, 0f, 8f, -1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 0f, 24f, 56f, 0f, 8f, 1f));
        stage.Walls.Add(new Wall(WallKind.Bulkhead, false, 24f, 24f, 56f, 0f, 8f));

        // 壁を壊す部屋
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 24f, 0f, 24f, 0f, 8f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 24f, 56f, 80f, 0f, 8f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, true, 0f, 24f, 72f, 0f, 8f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, true, 80f, 24f, 72f, 0f, 8f, -1f));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 40f, 0f, 80f, 0f, 8f));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 56f, 0f, 80f, 0f, 8f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 72f, 0f, CorridorMin, 0f, 8f, -1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 72f, CorridorMax, 80f, 0f, 8f, -1f));

        // 通路。入口と出口は、シャッターの上だけ壊れない壁でふさぐ。
        stage.Walls.Add(new Wall(WallKind.SolidDivider, false, 72f, CorridorMin, CorridorMax, 4f, 8f));
        stage.Walls.Add(new Wall(WallKind.Exterior, true, CorridorMin, 72f, 108f, 0f, 8f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, true, CorridorMax, 72f, 108f, 0f, 8f, -1f));
        stage.Walls.Add(new Wall(WallKind.SolidDivider, false, 108f, CorridorMin, CorridorMax, 4f, 8f));

        // メインターゲットの部屋
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 108f, CorridorMin, CorridorMax, 8f, 12f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 108f, 20f, CorridorMin, 0f, 12f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 108f, CorridorMax, 60f, 0f, 12f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, true, 20f, 108f, 140f, 0f, 12f, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, true, 60f, 108f, 140f, 0f, 12f, -1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 140f, 20f, 60f, 0f, 12f, -1f));

        stage.Openings.Add(new Opening(false, 0f, 40f));
        stage.Openings.Add(new Opening(false, 24f, 28f));

        stage.Rooms.Add(Rect.MinMaxRect(24f, 0f, 56f, 24f));
        stage.Rooms.Add(Rect.MinMaxRect(0f, 24f, 80f, 40f));
        stage.Rooms.Add(Rect.MinMaxRect(0f, 40f, 80f, 56f));
        stage.Rooms.Add(Rect.MinMaxRect(0f, 56f, 80f, 72f));
        stage.Rooms.Add(Rect.MinMaxRect(CorridorMin, 72f, CorridorMax, 108f));
        stage.Rooms.Add(Rect.MinMaxRect(20f, 108f, 60f, 140f));
        return stage;
    }

    /// <summary>ステージ3 (格納庫) の壁と部屋。数字は HangarMapBuilder の配置とそろえる。</summary>
    private static Stage CreateHangarStage()
    {
        const float Upper = HangarMapBuilder.UPPER_FLOOR;
        const float Wing = HangarMapBuilder.WING_HEIGHT;
        const float Hall = HangarMapBuilder.HALL_HEIGHT;

        Stage stage = new Stage { PrefabPath = HANGAR_PREFAB_PATH, BreakableSuffix = "_Worn", UpperFloorHeight = Upper };

        // ドック (スタートと出口)
        stage.Walls.Add(new Wall(WallKind.Exterior, true, 24f, 0f, 24f, 0f, Upper, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, true, 56f, 0f, 24f, 0f, Upper, -1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 0f, 24f, 56f, 0f, Upper, 1f));
        stage.Walls.Add(new Wall(WallKind.Bulkhead, false, 24f, 24f, 56f, 0f, Upper));

        // 吹き抜けの南と北
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 24f, 24f, 56f, Upper, Hall, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 24f, 16f, 24f, 0f, Hall, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 24f, 56f, 64f, 0f, Hall, 1f));
        stage.Walls.Add(new Wall(WallKind.Exterior, false, 104f, 16f, 64f, 0f, Hall, -1f));

        // 吹き抜けと左右の棟の境目。棟の屋根より上は壊れない。
        foreach (float x in new[] { 16f, 64f })
        {
            stage.Walls.Add(new Wall(WallKind.Bulkhead, true, x, 24f, 104f, 0f, Upper));
            stage.Walls.Add(new Wall(WallKind.Bulkhead, true, x, 24f, 104f, Upper, Wing));
            stage.Walls.Add(new Wall(WallKind.Exterior, true, x, 24f, 104f, Wing, Hall, x < 40f ? 1f : -1f));
        }

        // 左右の棟。1階と2階で分ける。
        foreach (float bottom in new[] { 0f, Upper })
        {
            float top = bottom + Upper;
            stage.Walls.Add(new Wall(WallKind.Exterior, true, 0f, 24f, 104f, bottom, top, 1f));
            stage.Walls.Add(new Wall(WallKind.Exterior, true, 80f, 24f, 104f, bottom, top, -1f));

            foreach (float min in new[] { 0f, 64f })
            {
                stage.Walls.Add(new Wall(WallKind.Exterior, false, 24f, min, min + 16f, bottom, top, 1f));
                stage.Walls.Add(new Wall(WallKind.Exterior, false, 104f, min, min + 16f, bottom, top, -1f));
                stage.Walls.Add(new Wall(WallKind.Partition, false, 40f, min, min + 16f, bottom, top));
            }
        }

        stage.Walls.Add(new Wall(WallKind.Partition, false, 56f, 0f, 16f, 0f, Upper));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 88f, 0f, 16f, 0f, Upper));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 60f, 64f, 80f, 0f, Upper));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 88f, 0f, 16f, Upper, Wing));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 88f, 64f, 80f, Upper, Wing));

        AddHangarInnerWalls(stage);

        stage.Openings.Add(new Opening(false, 0f, 40f));

        stage.Rooms.Add(Rect.MinMaxRect(24f, 0f, 56f, 24f));
        stage.Rooms.Add(Rect.MinMaxRect(16f, 24f, 64f, 104f));
        stage.Rooms.Add(Rect.MinMaxRect(0f, 24f, 16f, 40f));
        stage.Rooms.Add(Rect.MinMaxRect(0f, 40f, 16f, 56f));
        stage.Rooms.Add(Rect.MinMaxRect(0f, 56f, 16f, 88f));
        stage.Rooms.Add(Rect.MinMaxRect(0f, 88f, 16f, 104f));
        stage.Rooms.Add(Rect.MinMaxRect(64f, 24f, 80f, 40f));
        stage.Rooms.Add(Rect.MinMaxRect(64f, 40f, 80f, 60f));
        stage.Rooms.Add(Rect.MinMaxRect(64f, 60f, 80f, 104f));

        // 2階の床。坂の上 (HangarMapBuilder の WestHole / EastHole) は開けておく。
        stage.UpperRooms.Add(Rect.MinMaxRect(0f, 24f, 16f, 40f));
        stage.UpperRooms.Add(Rect.MinMaxRect(0f, 40f, 16f, 60f));
        stage.UpperRooms.Add(Rect.MinMaxRect(8f, 60f, 16f, 76f));
        stage.UpperRooms.Add(Rect.MinMaxRect(0f, 76f, 16f, 88f));
        stage.UpperRooms.Add(Rect.MinMaxRect(0f, 88f, 16f, 104f));
        stage.UpperRooms.Add(Rect.MinMaxRect(64f, 24f, 80f, 40f));
        stage.UpperRooms.Add(Rect.MinMaxRect(64f, 40f, 80f, 68f));
        stage.UpperRooms.Add(Rect.MinMaxRect(64f, 68f, 72f, 84f));
        stage.UpperRooms.Add(Rect.MinMaxRect(64f, 84f, 80f, 88f));
        stage.UpperRooms.Add(Rect.MinMaxRect(64f, 88f, 80f, 104f));
        return stage;
    }

    /// <summary>
    /// ステージ3の中の仕切り。どれも壊せる。真ん中の x 34〜46 は、爆弾を仕掛けたあとに出口へ走る道なので空ける。
    /// </summary>
    private static void AddHangarInnerWalls(Stage stage)
    {
        const float Upper = HangarMapBuilder.UPPER_FLOOR;
        const float Wing = HangarMapBuilder.WING_HEIGHT;

        // 吹き抜け。高さは2階の床にそろえ、足場や橋からは向こうが見えるようにする。
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, false, 32f, 16f, 32f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, false, 32f, 48f, 64f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, true, 32f, 32f, 44f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, true, 48f, 32f, 44f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, false, 64f, 16f, 32f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, false, 64f, 48f, 64f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, true, 32f, 76f, 84f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, true, 48f, 76f, 84f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, false, 90f, 16f, 36f, 0f, Upper));
        stage.FreeStandingWalls.Add(new Wall(WallKind.Bulkhead, false, 90f, 44f, 64f, 0f, Upper));
        stage.Walls.AddRange(stage.FreeStandingWalls);

        // ドックの左右
        stage.Walls.Add(new Wall(WallKind.Partition, false, 8f, 24f, 34f, 0f, Upper));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 8f, 46f, 56f, 0f, Upper));

        // 左右の棟
        stage.Walls.Add(new Wall(WallKind.Partition, false, 80f, 0f, 16f, 0f, Upper));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 92f, 64f, 80f, 0f, Upper));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 80f, 0f, 16f, Upper, Wing));
        stage.Walls.Add(new Wall(WallKind.Partition, false, 60f, 64f, 80f, Upper, Wing));
    }

    /// <summary>Ship の壁の線と扉は ShipMapLayout のものをそのまま使う。</summary>
    private static Stage CreateShipStage()
    {
        Stage stage = new Stage { PrefabPath = SHIP_PREFAB_PATH, BreakableSuffix = "_Worn" };

        foreach (ShipMapLayout.WallLine line in ShipMapLayout.OuterWalls.Concat(ShipMapLayout.GetPartitionWalls()))
        {
            bool isXLine = Mathf.Approximately(line.Start.x, line.End.x);
            float position = isXLine ? line.Start.x : line.Start.y;
            float min = isXLine ? Mathf.Min(line.Start.y, line.End.y) : Mathf.Min(line.Start.x, line.End.x);
            float max = isXLine ? Mathf.Max(line.Start.y, line.End.y) : Mathf.Max(line.Start.x, line.End.x);
            WallKind kind = line.Kind == ShipMapLayout.WallKind.Exterior ? WallKind.Exterior
                : line.Kind == ShipMapLayout.WallKind.Partition ? WallKind.Partition : WallKind.Bulkhead;

            // 線の + 側に部屋があれば表を + へ、無ければ - へ向ける。
            float middle = (min + max) * 0.5f;
            Vector2 probe = isXLine ? new Vector2(position + 1f, middle) : new Vector2(middle, position + 1f);
            float facing = ShipMapLayout.Areas.Any(area => area.Rect.Contains(probe)) ? 1f : -1f;
            stage.Walls.Add(new Wall(kind, isXLine, position, min, max, 0f, line.Height, facing));
        }

        foreach (ShipMapLayout.Door door in ShipMapLayout.Doors)
        {
            stage.Openings.Add(new Opening(door.IsOnXLine, door.LinePosition, (door.Min + door.Max) * 0.5f));
        }

        for (float x = ShipMapLayout.ROOMS_MIN_X; x < ShipMapLayout.ROOMS_MAX_X; x += ShipMapLayout.ROOM_SIZE)
        {
            for (float z = ShipMapLayout.ROOMS_MIN_Z; z < ShipMapLayout.ROOMS_MAX_Z; z += ShipMapLayout.ROOM_SIZE)
            {
                stage.Rooms.Add(new Rect(x, z, ShipMapLayout.ROOM_SIZE, ShipMapLayout.ROOM_SIZE));
            }
        }

        // リアクター室とドック
        stage.Rooms.Add(ShipMapLayout.Areas[0].Rect);
        stage.Rooms.Add(ShipMapLayout.Areas[2].Rect);
        return stage;
    }

    // ------------------------------------------
    // Build
    // ------------------------------------------

    private static string Rebuild(Stage stage)
    {
        PartCache.Clear();
        MaterialCache.Clear();
        FactoryLookBuilder.Prepare();
        GameObject root = PrefabUtility.LoadPrefabContents(stage.PrefabPath);

        try
        {
            Transform exterior = ClearGroup(root.transform, EXTERIOR_GROUP);
            stage.Decorations = ClearGroup(root.transform, DECORATION_GROUP);
            Transform breakable = ClearGroup(root.transform, BREAKABLE_GROUP);
            Transform floors = ClearGroup(root.transform, FLOOR_GROUP);
            int panelCount = 0;

            foreach (Wall wall in stage.Walls)
            {
                panelCount += BuildWall(wall, wall.IsBreakable ? breakable : exterior, stage);

                // 2階の壁の下は、2階の床の板がつながっているので敷居はいらない。
                if (wall.IsDoubleSided && !(stage.UpperFloorHeight > 0f && wall.Bottom > 0f))
                {
                    BuildSill(wall, floors);
                }
            }

            LinkWallRows(breakable, stage);

            foreach (Rect room in stage.Rooms)
            {
                BuildFloor(room, floors);
            }

            if (stage.UpperRooms.Count > 0)
            {
                Transform upperFloors = ClearGroup(root.transform, UPPER_FLOOR_GROUP);

                foreach (Rect room in stage.UpperRooms)
                {
                    BuildUpperFloor(room, stage.UpperFloorHeight, upperFloors);
                }
            }

            CoverCeilingSeams(root.transform.Find(CEILING_GROUP));
            int propCount = AttachProps(root.transform.Find(PROP_GROUP), stage);
            MakePropsBreakable(root.transform.Find(PROP_GROUP));
            FactoryLookBuilder.ApplyMaterials(root);

            // 扉や飛んでいく壁に、柄を貼り付かせる。
            if (!root.TryGetComponent(out FactoryPatternAnchor _))
            {
                root.AddComponent<FactoryPatternAnchor>();
            }

            SetupBackdrop(root);
            PrefabUtility.SaveAsPrefabAsset(root, stage.PrefabPath);
            return $"{root.name}: 壁の板 {panelCount} 枚、床の部屋 {stage.Rooms.Count} 部屋、付け直した小物 {propCount} 個";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>グループの中身だけを消す。グループ自体は残すので、シーンでの設定は消えない。</summary>
    private static Transform ClearGroup(Transform root, string groupName)
    {
        Transform group = root.Find(groupName);

        if (group == null)
        {
            group = new GameObject(groupName).transform;
            group.SetParent(root, false);
        }

        for (int i = group.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(group.GetChild(i).gameObject);
        }

        return group;
    }

    /// <summary>壁1本を、縦横のそろった板で埋める。扉の枠の所は空ける。</summary>
    private static int BuildWall(Wall wall, Transform parent, Stage stage)
    {
        float step = wall.Kind == WallKind.Partition ? SMALL_STEP : LARGE_STEP;
        int rows = Mathf.Max(1, Mathf.RoundToInt((wall.Top - wall.Bottom) / step));
        float rowHeight = (wall.Top - wall.Bottom) / rows;
        List<float> cuts = GetCuts(wall, step);
        int count = 0;

        for (int row = 0; row < rows; row++)
        {
            float bottom = wall.Bottom + rowHeight * row;
            float height = row == rows - 1 ? rowHeight + CEILING_OVERLAP : rowHeight;

            for (int i = 0; i < cuts.Count - 1; i++)
            {
                foreach (Vector2 range in CutOpenings(new Vector2(cuts[i], cuts[i + 1]), wall, bottom, stage.Openings))
                {
                    BuildPanel(wall, parent, range.x, range.y, bottom, height, stage);
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>wall から作った板を探す。</summary>
    private static List<Transform> FindPanels(Transform parent, Wall wall)
    {
        string prefix = $"Wall_{wall.Kind}_{(wall.IsXLine ? "X" : "Z")}{wall.Line:0}_";

        return parent.Cast<Transform>().Where(panel =>
        {
            float along = wall.IsXLine ? panel.localPosition.z : panel.localPosition.x;
            float height = panel.localPosition.y;
            return panel.name.StartsWith(prefix) && along > wall.Min && along < wall.Max
                && height > wall.Bottom - 0.1f && height < wall.Top - 0.1f;
        }).ToList();
    }

    /// <summary>天井に付いていない壁は、下の板が壊れたときに上の板だけが宙に残らないよう、すぐ下の板を支えにする。</summary>
    private static void LinkWallRows(Transform parent, Stage stage)
    {
        foreach (Wall wall in stage.FreeStandingWalls)
        {
            foreach (IGrouping<float, Transform> column in FindPanels(parent, wall)
                .GroupBy(panel => Mathf.Round(wall.IsXLine ? panel.localPosition.z * 10f : panel.localPosition.x * 10f)))
            {
                List<Transform> panels = column.OrderBy(panel => panel.localPosition.y).ToList();

                for (int i = 1; i < panels.Count; i++)
                {
                    SerializedObject upper = new SerializedObject(panels[i].GetComponent<DestructibleBlock>());
                    SerializedProperty supports = upper.FindProperty("_supports");
                    supports.arraySize = 1;
                    supports.GetArrayElementAtIndex(0).objectReferenceValue = panels[i - 1].GetComponent<DestructibleBlock>();
                    upper.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }
    }

    /// <summary>板の継ぎ目の位置。どの壁でも同じ升目 (step の倍数) にそろえる。シャッターの上は同じ幅に割る。</summary>
    private static List<float> GetCuts(Wall wall, float step)
    {
        List<float> cuts = new List<float> { wall.Min };

        if (wall.Kind == WallKind.SolidDivider || (wall.Kind == WallKind.Exterior && wall.Bottom > 0f))
        {
            int count = Mathf.Max(1, Mathf.RoundToInt((wall.Max - wall.Min) / step));

            for (int i = 1; i < count; i++)
            {
                cuts.Add(Mathf.Lerp(wall.Min, wall.Max, (float)i / count));
            }
        }
        else
        {
            for (float cut = Mathf.Ceil(wall.Min / step) * step; cut < wall.Max; cut += step)
            {
                if (cut - wall.Min >= MIN_PANEL_LENGTH && wall.Max - cut >= MIN_PANEL_LENGTH)
                {
                    cuts.Add(cut);
                }
            }
        }

        cuts.Add(wall.Max);
        return cuts;
    }

    private static List<Vector2> CutOpenings(Vector2 range, Wall wall, float bottom, List<Opening> openings)
    {
        List<Vector2> ranges = new List<Vector2> { range };

        if (bottom >= DOOR_HEIGHT - 0.1f)
        {
            return ranges;
        }

        foreach (Opening opening in openings)
        {
            if (opening.IsXLine != wall.IsXLine || !Mathf.Approximately(opening.Line, wall.Line))
            {
                continue;
            }

            float min = opening.Center - DOOR_HALF_WIDTH;
            float max = opening.Center + DOOR_HALF_WIDTH;
            List<Vector2> remaining = new List<Vector2>();

            foreach (Vector2 current in ranges)
            {
                if (current.y <= min || current.x >= max)
                {
                    remaining.Add(current);
                    continue;
                }

                if (min - current.x > MIN_BOX_SIZE)
                {
                    remaining.Add(new Vector2(current.x, min));
                }

                if (current.y - max > MIN_BOX_SIZE)
                {
                    remaining.Add(new Vector2(max, current.y));
                }
            }

            ranges = remaining;
        }

        return ranges;
    }

    /// <summary>板1枚 (両面の壁なら背中合わせの2枚で1つ) を作る。根元は板の足元の真ん中で、+Z が表の向き。</summary>
    private static void BuildPanel(Wall wall, Transform parent, float from, float to, float bottom, float height, Stage stage)
    {
        bool isSmall = wall.Kind == WallKind.Partition;
        Part part = GetPart(isSmall ? SMALL_PANEL : LARGE_PANEL);
        float depthScale = !wall.IsDoubleSided ? ASSET_SCALE : isSmall ? SMALL_DIVIDER_DEPTH : LARGE_DIVIDER_DEPTH;

        GameObject unit = new GameObject($"Wall_{wall.Kind}_{(wall.IsXLine ? "X" : "Z")}{wall.Line:0}_{from:0}_{bottom:0}");
        unit.transform.SetParent(parent, false);
        unit.transform.localPosition = wall.GetPoint((from + to) * 0.5f, bottom);
        unit.transform.localRotation = Quaternion.LookRotation(wall.Normal, Vector3.up);

        // 部品は -X が表、Z が横。
        Vector3 scale = new Vector3(
            depthScale,
            (height + PANEL_OVERLAP) / part.Bounds.size.y,
            (to - from + PANEL_OVERLAP) / part.Bounds.size.z);
        string suffix = wall.Kind == WallKind.Exterior ? SOLID_SUFFIX : stage.BreakableSuffix;
        PlaceFace(part, unit.transform, scale, 1f, suffix);

        if (wall.IsDoubleSided)
        {
            PlaceFace(part, unit.transform, scale, -1f, suffix);
        }
        else
        {
            AddWallBacking(unit.transform, to - from, height, FindMaterial("_mat_wall_whi3", suffix));
        }

        float depth = part.Bounds.size.x * depthScale;
        Bounds box = new Bounds(
            new Vector3(0f, height * 0.5f, wall.IsDoubleSided ? 0f : depth * 0.5f),
            new Vector3(to - from, height, wall.IsDoubleSided ? depth * 2f : depth));
        SetupPhysics(unit, wall, box);

        // 当たり判定を付けたあとに飾る (先に付けると、支えの判定に飾りの当たり判定が使われてしまう)。
        if (wall.Kind == WallKind.Exterior)
        {
            float along = (from + to) * 0.5f;
            bool isNearDoor = stage.Openings.Any(opening => opening.IsXLine == wall.IsXLine
                && Mathf.Approximately(opening.Line, wall.Line)
                && Mathf.Abs(opening.Center - along) < FactoryLookBuilder.DOOR_CLEARANCE);
            
            // 2階の外壁は、2階の床からの高さで飾る。
            bool isUpper = stage.UpperFloorHeight > 0f && Mathf.Approximately(wall.Bottom, stage.UpperFloorHeight)
                && wall.Top <= stage.UpperFloorHeight * 2f + 0.1f;
            float decorationBottom = isUpper ? bottom - wall.Bottom : bottom;
            FactoryLookBuilder.DecoratePanel(unit.transform, stage.Decorations, along, decorationBottom, to - from, depth, isNearDoor);
        }
    }

    /// <summary>板を1枚、裏の面が親の原点の面に来るように置く。side が 1 なら表を +Z、-1 なら -Z へ向ける。</summary>
    private static void PlaceFace(Part part, Transform parent, Vector3 scale, float side, string suffix)
    {
        GameObject face = (GameObject)PrefabUtility.InstantiatePrefab(part.Model, parent);
        face.transform.localRotation = Quaternion.Euler(0f, 90f * side, 0f);
        face.transform.localScale = scale;
        Vector3 backCenter = new Vector3(part.Bounds.max.x, part.Bounds.min.y, part.Bounds.center.z);
        face.transform.localPosition = -(face.transform.localRotation * Vector3.Scale(scale, backCenter));
        ReplaceMaterials(face, suffix);
    }

    /// <summary>外壁の板のすぐ外側に、少し大きい板を付けて継ぎ目から外が見えないようにする。壁の子なので、最後の爆発では一緒に飛ぶ。</summary>
    private static void AddWallBacking(Transform parent, float length, float height, Material material)
    {
        GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(backing.GetComponent<Collider>());
        backing.name = BACKING_NAME;
        backing.transform.SetParent(parent, false);
        backing.transform.localPosition = new Vector3(0f, height * 0.5f, -WALL_BACKING_THICKNESS * 0.75f);
        backing.transform.localScale = new Vector3(length + WALL_BACKING_MARGIN * 2f, height + WALL_BACKING_MARGIN * 2f, WALL_BACKING_THICKNESS);
        backing.GetComponent<Renderer>().sharedMaterial = material;
    }

    /// <summary>当たり判定と壊れる仕組みを付ける。設定は ShipMapBuilder が付けていたものと同じ。</summary>
    private static void SetupPhysics(GameObject unit, Wall wall, Bounds box)
    {
        if (wall.IsBreakable)
        {
            // 壊せる壁は箱の当たり判定にする (薄いメッシュだと速いグレネードがすり抜けるため)。
            foreach (Collider collider in unit.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }

            GameObject solid = new GameObject("Collider");
            solid.transform.SetParent(unit.transform, false);
            BoxCollider solidCollider = solid.AddComponent<BoxCollider>();
            solidCollider.center = box.center;
            solidCollider.size = box.size;
        }
        else
        {
            AddMissingColliders(unit);
        }

        SetLayer(unit, wall.IsBreakable ? "DestructibleObject" : "OuterWall");

        if (wall.Kind == WallKind.SolidDivider)
        {
            return;
        }

        AddBlock(unit, box);
    }

    /// <summary>
    /// グレネードでは壊れず、最後の爆発でだけ飛ぶ物にする (外壁と同じ扱い)。見た目の範囲を箱の当たり判定にする。
    /// すでに当たり判定が付いている物は、それをそのまま使う。
    /// </summary>
    internal static void MakeExplodable(GameObject unit)
    {
        Bounds box = GetLocalBounds(unit);

        if (unit.GetComponentInChildren<Collider>(true) == null)
        {
            AddBoxCollider(unit, box);
        }

        SetLayer(unit, "OuterWall");
        AddBlock(unit, box);
    }

    /// <summary>
    /// 飾り1つを、中の壊せる壁と同じ仕組みで壊せるようにする。見た目の範囲を箱の当たり判定にする。
    /// 90 度きざみの向きで置いたものに使う。
    /// </summary>
    internal static void MakeDecorationBreakable(GameObject unit)
    {
        // 破片になるとき当たり判定をまとめて入れ直すので、モデルに付いていたものは残さない。
        foreach (Collider collider in unit.GetComponentsInChildren<Collider>(true))
        {
            Object.DestroyImmediate(collider);
        }

        Bounds box = GetLocalBounds(unit);
        AddBoxCollider(unit, box);
        SetLayer(unit, "DestructibleObject");
        AddBlock(unit, box);
    }

    /// <summary>見た目の範囲を、unit から見た箱で返す。90 度きざみの向きで置いたものに使う。</summary>
    private static Bounds GetLocalBounds(GameObject unit)
    {
        Bounds world = GetWorldBounds(unit.GetComponentsInChildren<Renderer>(true));
        Quaternion toLocal = Quaternion.Inverse(unit.transform.rotation);
        Vector3 size = toLocal * world.size;
        Vector3 scale = unit.transform.lossyScale;
        return new Bounds(
            unit.transform.InverseTransformPoint(world.center),
            new Vector3(Mathf.Abs(size.x / scale.x), Mathf.Abs(size.y / scale.y), Mathf.Abs(size.z / scale.z)));
    }

    private static void AddBoxCollider(GameObject unit, Bounds box)
    {
        GameObject solid = new GameObject("Collider");
        solid.transform.SetParent(unit.transform, false);
        BoxCollider solidCollider = solid.AddComponent<BoxCollider>();
        solidCollider.center = box.center;
        solidCollider.size = box.size;
    }

    /// <summary>前からある壁の小物 (照明や画面) も壊せるようにする。すでに壊せるものはそのまま。</summary>
    private static void MakePropsBreakable(Transform group)
    {
        if (group == null)
        {
            return;
        }

        foreach (Transform prop in group)
        {
            if (prop.GetComponentInChildren<Renderer>(true) != null && !prop.TryGetComponent(out DestructibleBlock _))
            {
                MakeDecorationBreakable(prop.gameObject);
            }
        }
    }

    private static void AddBlock(GameObject unit, Bounds box)
    {
        if (!unit.TryGetComponent(out Rigidbody body))
        {
            body = unit.AddComponent<Rigidbody>();
        }

        body.isKinematic = true;
        body.useGravity = true;

        // 最後の爆発で外壁の支えを調べる処理は、最初に見つかった当たり判定を使う。
        // 普段は無効のこの箱が先に見つからないよう、一番後ろの子に付ける。
        GameObject debris = new GameObject("DebrisCollider");
        debris.transform.SetParent(unit.transform, false);
        debris.layer = unit.layer;
        BoxCollider debrisCollider = debris.AddComponent<BoxCollider>();
        debrisCollider.center = box.center;
        debrisCollider.size = Vector3.Max(box.size, Vector3.one * MIN_BOX_SIZE);
        debrisCollider.enabled = false;

        SerializedObject block = new SerializedObject(unit.AddComponent<DestructibleBlock>());
        block.FindProperty("_data").objectReferenceValue = LoadRequired<Object>(BLOCK_DATA_PATH);
        block.FindProperty("_isFallingAsDebris").boolValue = true;
        block.FindProperty("_debrisCollider").objectReferenceValue = debrisCollider;
        block.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject spawner = new SerializedObject(unit.AddComponent<WallDebrisSpawner>());
        spawner.FindProperty("_data").objectReferenceValue = LoadRequired<Object>(WALL_DEBRIS_DATA_PATH);
        spawner.FindProperty("_volume").objectReferenceValue = debrisCollider;
        spawner.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>部屋1つの床。角と壁ぎわに縁の付いた板、真ん中に縁の無い板を置き、下に暗い板を敷く。</summary>
    private static void BuildFloor(Rect room, Transform parent)
    {
        int countX = Mathf.Max(2, Mathf.RoundToInt(room.width / TILE_SIZE));
        int countZ = Mathf.Max(2, Mathf.RoundToInt(room.height / TILE_SIZE));
        float tileX = (room.width - FLOOR_INSET * 2f) / countX;
        float tileZ = (room.height - FLOOR_INSET * 2f) / countZ;

        for (int x = 0; x < countX; x++)
        {
            for (int z = 0; z < countZ; z++)
            {
                int column = x == 0 ? 0 : x == countX - 1 ? 2 : 1;
                int row = z == 0 ? 0 : z == countZ - 1 ? 2 : 1;
                Part part = GetPart(FLOOR_PREFIX + FloorNumbers[row, column]);
                Vector3 scale = new Vector3(tileX / part.Bounds.size.x, ASSET_SCALE, tileZ / part.Bounds.size.z);

                GameObject tile = (GameObject)PrefabUtility.InstantiatePrefab(part.Model, parent);
                tile.transform.localRotation = Quaternion.identity;
                tile.transform.localScale = scale;
                Vector3 topCenter = new Vector3(part.Bounds.center.x, part.Bounds.max.y, part.Bounds.center.z);
                Vector3 target = new Vector3(
                    room.xMin + FLOOR_INSET + tileX * (x + 0.5f),
                    0f,
                    room.yMin + FLOOR_INSET + tileZ * (z + 0.5f));
                tile.transform.localPosition = target - Vector3.Scale(scale, topCenter);
                ReplaceMaterials(tile, string.Empty);
                AddMissingColliders(tile);
                SetupStaticGround(tile);
            }
        }

        GameObject underlay = CreateBox(
            "Underlay",
            parent,
            new Vector3(room.center.x, UNDERLAY_TOP - SILL_HEIGHT * 0.5f, room.center.y),
            new Vector3(room.width + UNDERLAY_MARGIN * 2f, SILL_HEIGHT, room.height + UNDERLAY_MARGIN * 2f),
            GetUnderlayMaterial());
        Object.DestroyImmediate(underlay.GetComponent<Collider>());
    }

    /// <summary>
    /// 2階の床。1枚ごとに、上は1階と同じ床板、下は1階の天井になる板にする。
    /// グレネードでは壊れず、最後の爆発でだけ飛ぶ。
    /// </summary>
    private static void BuildUpperFloor(Rect room, float height, Transform parent)
    {
        int countX = Mathf.Max(1, Mathf.RoundToInt(room.width / TILE_SIZE));
        int countZ = Mathf.Max(1, Mathf.RoundToInt(room.height / TILE_SIZE));
        float tileX = room.width / countX;
        float tileZ = room.height / countZ;
        Part part = GetPart(FLOOR_PREFIX + FLOOR_PLAIN);
        Vector3 scale = new Vector3(tileX / part.Bounds.size.x, ASSET_SCALE, tileZ / part.Bounds.size.z);
        Vector3 topCenter = new Vector3(part.Bounds.center.x, part.Bounds.max.y, part.Bounds.center.z);

        for (int x = 0; x < countX; x++)
        {
            for (int z = 0; z < countZ; z++)
            {
                GameObject unit = new GameObject($"UpperFloor_{room.xMin + tileX * x:0}_{room.yMin + tileZ * z:0}");
                unit.transform.SetParent(parent, false);
                unit.transform.localPosition = new Vector3(room.xMin + tileX * (x + 0.5f), height, room.yMin + tileZ * (z + 0.5f));

                GameObject tile = (GameObject)PrefabUtility.InstantiatePrefab(part.Model, unit.transform);
                tile.transform.localRotation = Quaternion.identity;
                tile.transform.localScale = scale;
                tile.transform.localPosition = -Vector3.Scale(scale, topCenter);
                ReplaceMaterials(tile, string.Empty);

                GameObject slab = CreateBox(
                    "Slab",
                    unit.transform,
                    new Vector3(0f, -(UPPER_SLAB_TOP + UPPER_SLAB_THICKNESS * 0.5f), 0f),
                    new Vector3(tileX, UPPER_SLAB_THICKNESS, tileZ),
                    FactoryLookBuilder.GetCeilingMaterial());

                foreach (Collider collider in unit.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(collider);
                }

                foreach (Transform child in unit.GetComponentsInChildren<Transform>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
                }

                // 足元は床板の上の面にぴったり合わせる。
                GameObject solid = new GameObject("Collider");
                solid.transform.SetParent(unit.transform, false);
                BoxCollider box = solid.AddComponent<BoxCollider>();
                float thickness = UPPER_SLAB_TOP + UPPER_SLAB_THICKNESS;
                box.center = new Vector3(0f, -thickness * 0.5f, 0f);
                box.size = new Vector3(tileX, thickness, tileZ);
                MakeExplodable(unit);
            }
        }
    }

    /// <summary>部屋を分ける壁の下の敷居。壁が壊れたあとも、床板と床板の間にすき間が見えないようにする。</summary>
    private static void BuildSill(Wall wall, Transform parent)
    {
        const float SillTop = -0.002f;
        float length = wall.Max - wall.Min;
        float width = FLOOR_INSET * 2f + PANEL_OVERLAP * 2f;
        CreateBox(
            "Sill",
            parent,
            wall.GetPoint((wall.Min + wall.Max) * 0.5f, SillTop - SILL_HEIGHT * 0.5f),
            wall.IsXLine ? new Vector3(width, SILL_HEIGHT, length) : new Vector3(length, SILL_HEIGHT, width),
            FindMaterial("_mat_Floor_me01A", string.Empty));
    }

    /// <summary>天井板1枚ごとに、裏へ少し大きい板を付けて継ぎ目をふさぐ。天井板の子なので、最後の爆発では一緒に飛ぶ。</summary>
    private static void CoverCeilingSeams(Transform group)
    {
        if (group == null)
        {
            return;
        }

        foreach (Transform tile in group)
        {
            Transform previous = tile.Find(BACKING_NAME);

            if (previous != null)
            {
                Object.DestroyImmediate(previous.gameObject);
            }

            Renderer[] renderers = tile.GetComponentsInChildren<Renderer>(true);

            if (renderers.Length == 0)
            {
                continue;
            }

            Bounds bounds = GetWorldBounds(renderers);
            GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(backing.GetComponent<Collider>());
            backing.name = BACKING_NAME;
            backing.layer = tile.gameObject.layer;
            backing.GetComponent<Renderer>().sharedMaterial = GetRoofCoverMaterial();
            backing.transform.position = new Vector3(bounds.center.x, bounds.min.y + CEILING_BACKING_HEIGHT, bounds.center.z);
            backing.transform.localScale = new Vector3(
                bounds.size.x + CEILING_BACKING_MARGIN * 2f,
                CEILING_BACKING_THICKNESS,
                bounds.size.z + CEILING_BACKING_MARGIN * 2f);
            backing.transform.SetParent(tile, true);
        }
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 center, Vector3 size, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = center;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        SetupStaticGround(box);
        return box;
    }

    // ------------------------------------------
    // Wall Props
    // ------------------------------------------

    /// <summary>外壁の小物 (照明・画面など) を、新しい壁の表面に付け直す。横の位置は変えない。</summary>
    private static int AttachProps(Transform group, Stage stage)
    {
        if (group == null)
        {
            return 0;
        }

        Mesh panelMesh = GetPart(LARGE_PANEL).Model.GetComponentInChildren<MeshFilter>().sharedMesh;
        Transform panelMeshTransform = GetPart(LARGE_PANEL).Model.GetComponentInChildren<MeshFilter>().transform;
        int count = 0;

        foreach (Transform prop in group)
        {
            Renderer[] renderers = prop.GetComponentsInChildren<Renderer>(true);

            if (renderers.Length == 0)
            {
                continue;
            }

            Bounds bounds = GetWorldBounds(renderers);

            if (!TryFindWall(bounds.center, stage.Walls, out Wall wall))
            {
                Debug.LogWarning($"[{nameof(StageLookSetupMenu)}] 近くに外壁が無いので、小物をそのままにした: {prop.name} {bounds.center}");
                continue;
            }

            if (bounds.size.y > TALL_PROP_SIZE)
            {
                // 画面が壁の方を向いているものは、壁に沿った横の軸で半回転させて表と上下を直す。
                if (IsDisplayTowardWall(renderers, bounds.center, wall.Normal))
                {
                    prop.rotation = Quaternion.AngleAxis(180f, Vector3.Cross(Vector3.up, wall.Normal)) * prop.rotation;
                    bounds = GetWorldBounds(renderers);
                }

                prop.position += Vector3.up * (TALL_PROP_HEIGHT - bounds.center.y);
                bounds = GetWorldBounds(renderers);
            }

            float surface = 0f;

            for (int i = 0; i <= 4; i++)
            {
                float height = Mathf.Lerp(bounds.min.y, bounds.max.y, i / 4f);
                surface = Mathf.Max(surface, GetPanelDepth(panelMesh, panelMeshTransform, Mathf.Repeat(height, LARGE_STEP) / LARGE_STEP));
            }

            // 小物の壁側の面を、壁の表面に合わせる。
            Vector3 normal = wall.Normal;
            float halfDepth = Mathf.Abs(Vector3.Dot(bounds.extents, normal));
            float current = Vector3.Dot(bounds.center - wall.GetPoint(0f, 0f), normal);
            prop.position += normal * (surface + PROP_MARGIN + halfDepth - current);
            count++;
        }

        return count;
    }

    /// <summary>画面の面 (DISPLAY_MATERIAL の部分) が、部品の真ん中より壁側にあるか。</summary>
    private static bool IsDisplayTowardWall(Renderer[] renderers, Vector3 center, Vector3 normal)
    {
        foreach (Renderer renderer in renderers)
        {
            Material[] materials = renderer.sharedMaterials;

            if (!renderer.TryGetComponent(out MeshFilter filter))
            {
                continue;
            }

            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || !materials[i].name.Contains(DISPLAY_MATERIAL))
                {
                    continue;
                }

                Vector3 display = filter.transform.TransformPoint(filter.sharedMesh.GetSubMesh(i).bounds.center);
                return Vector3.Dot(display - center, normal) < 0f;
            }
        }

        return false;
    }

    private static bool TryFindWall(Vector3 point, List<Wall> walls, out Wall result)
    {
        const float MaxDistance = 1.5f;
        float nearest = MaxDistance;
        result = default;

        foreach (Wall wall in walls)
        {
            float along = wall.IsXLine ? point.z : point.x;
            float distance = Mathf.Abs((wall.IsXLine ? point.x : point.z) - wall.Line);
            bool isInside = along >= wall.Min && along <= wall.Max && point.y >= wall.Bottom && point.y <= wall.Top;

            if (wall.Kind == WallKind.Exterior && isInside && distance < nearest)
            {
                nearest = distance;
                result = wall;
            }
        }

        return nearest < MaxDistance;
    }

    /// <summary>外壁の板の、高さ ratio (0 = 足元、1 = 上) での表面の出っ張り (m)。板の真ん中の縦の線で、メッシュの三角形を調べる。</summary>
    private static float GetPanelDepth(Mesh mesh, Transform meshTransform, float ratio)
    {
        Part part = GetPart(LARGE_PANEL);
        Vector2 point = new Vector2(part.Bounds.center.z + 0.01f, part.Bounds.min.y + part.Bounds.size.y * ratio);
        Matrix4x4 toRoot = GetRelativeMatrix(part.Model.transform, meshTransform);
        Vector3[] vertices = mesh.vertices.Select(vertex => toRoot.MultiplyPoint3x4(vertex)).ToArray();
        int[] triangles = mesh.triangles;
        float depth = 0f;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = vertices[triangles[i]];
            Vector3 b = vertices[triangles[i + 1]];
            Vector3 c = vertices[triangles[i + 2]];
            float area = (b.z - a.z) * (c.y - a.y) - (c.z - a.z) * (b.y - a.y);

            if (Mathf.Abs(area) < 1e-8f)
            {
                continue;
            }

            float v = ((point.x - a.z) * (c.y - a.y) - (c.z - a.z) * (point.y - a.y)) / area;
            float w = ((b.z - a.z) * (point.y - a.y) - (point.x - a.z) * (b.y - a.y)) / area;

            if (v >= 0f && w >= 0f && v + w <= 1f)
            {
                float x = a.x + (b.x - a.x) * v + (c.x - a.x) * w;
                depth = Mathf.Max(depth, (part.Bounds.max.x - x) * ASSET_SCALE);
            }
        }

        return depth;
    }

    // ------------------------------------------
    // Parts / Materials
    // ------------------------------------------

    private static Part GetPart(string partPath)
    {
        if (PartCache.TryGetValue(partPath, out Part cached))
        {
            return cached;
        }

        GameObject model = LoadRequired<GameObject>($"{FBX_ROOT}/{partPath}.FBX");
        bool hasBounds = false;
        Bounds bounds = default;

        foreach (MeshFilter meshFilter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Matrix4x4 toRoot = GetRelativeMatrix(model.transform, meshFilter.transform);

            foreach (Vector3 vertex in meshFilter.sharedMesh.vertices)
            {
                Vector3 point = toRoot.MultiplyPoint3x4(vertex);

                if (!hasBounds)
                {
                    bounds = new Bounds(point, Vector3.zero);
                    hasBounds = true;
                }

                bounds.Encapsulate(point);
            }
        }

        Part part = new Part { Model = model, Bounds = bounds };
        PartCache[partPath] = part;
        return part;
    }

    private static Matrix4x4 GetRelativeMatrix(Transform root, Transform child)
    {
        return root.worldToLocalMatrix * child.localToWorldMatrix;
    }

    /// <summary>アセットの元のマテリアルを、このゲーム用に作ってある両面・色違いのマテリアルに差し替える。</summary>
    private static void ReplaceMaterials(GameObject target, string suffix)
    {
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            renderer.sharedMaterials = renderer.sharedMaterials.Select(material => FindMaterial(material.name, suffix)).ToArray();
        }
    }

    private static Material FindMaterial(string sourceName, string suffix)
    {
        string safeName = string.Concat(sourceName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        string folder = suffix.Length > 0 ? $"{MATERIAL_FOLDER_PATH}/Tinted" : MATERIAL_FOLDER_PATH;
        string path = $"{folder}/M_MapAsset_{safeName}_TwoSided{suffix}.mat";

        if (!MaterialCache.TryGetValue(path, out Material material))
        {
            material = LoadRequired<Material>(path);
            MaterialCache[path] = material;
        }

        return material;
    }

    private static Material GetUnderlayMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(UNDERLAY_MATERIAL_PATH);

        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(0.17f, 0.25f, 0.32f, 1f));
            AssetDatabase.CreateAsset(material, UNDERLAY_MATERIAL_PATH);
        }

        return material;
    }

    /// <summary>最後の爆発のあいだ、外の背景を切り替える部品をマップに付ける。</summary>
    private static void SetupBackdrop(GameObject root)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(BACKDROP_MATERIAL_PATH);

        if (material == null)
        {
            material = new Material(Shader.Find("Bomb/ExplosionBackdrop"));
            AssetDatabase.CreateAsset(material, BACKDROP_MATERIAL_PATH);
        }

        if (!root.TryGetComponent(out ExplosionBackdrop backdrop))
        {
            backdrop = root.AddComponent<ExplosionBackdrop>();
        }

        SerializedObject serialized = new SerializedObject(backdrop);
        serialized.FindProperty("_backdropMaterial").objectReferenceValue = material;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>天井板の裏の板のマテリアル。最後の爆発では外から屋根として見えるので、光の当たる暗い金属の色にする。</summary>
    private static Material GetRoofCoverMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(ROOF_COVER_MATERIAL_PATH);

        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.2f, 0.23f, 0.28f, 1f));
            material.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(material, ROOF_COVER_MATERIAL_PATH);
        }

        return material;
    }

    private static T LoadRequired<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);

        if (asset == null)
        {
            throw new FileNotFoundException($"[{nameof(StageLookSetupMenu)}] 必要なアセットが無い: {path}");
        }

        return asset;
    }

    // ------------------------------------------
    // Helpers
    // ------------------------------------------

    private static void AddMissingColliders(GameObject target)
    {
        foreach (MeshFilter meshFilter in target.GetComponentsInChildren<MeshFilter>(true))
        {
            if (meshFilter.name != BACKING_NAME && meshFilter.GetComponent<Collider>() == null)
            {
                meshFilter.gameObject.AddComponent<MeshCollider>().sharedMesh = meshFilter.sharedMesh;
            }
        }
    }

    private static void SetupStaticGround(GameObject target)
    {
        SetLayer(target, "Ground");

        foreach (Transform part in target.GetComponentsInChildren<Transform>(true))
        {
            GameObjectUtility.SetStaticEditorFlags(
                part.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.ReflectionProbeStatic);
        }
    }

    private static void SetLayer(GameObject target, string layerName)
    {
        int layer = Mathf.Max(0, LayerMask.NameToLayer(layerName));

        foreach (Transform part in target.GetComponentsInChildren<Transform>(true))
        {
            part.gameObject.layer = layer;
        }
    }

    private static Bounds GetWorldBounds(Renderer[] renderers)
    {
        Bounds bounds = renderers[0].bounds;

        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        return bounds;
    }
}
