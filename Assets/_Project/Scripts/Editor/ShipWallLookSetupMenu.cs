using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 船マップ (P_Map_Ship) の壊せる壁の見た目を整えるエディタ拡張。
/// ・1. 色を戻す: マップを作ったときに水色へ寄せた「_Breakable」のマテリアルを、元の色を少しすすけさせた「_Worn」のマテリアルに差し替える。
///   UI が水色なので、壁は元の色に戻し、水色は床の配管 (ShipGuidePipeBuilder) に任せる。外壁・柱の暗い鉄色 (_Solid) はそのまま。
/// ・2. ひび割れ: 壊せる壁の板の約15%に、板いっぱいの大きなひびを両面に入れ、まわりに小さなひびを散らす (少しとなりの板まで広がる)。
///   模様はその板の子なので、板が割れると一緒に消え、復活すると一緒に戻る。
/// どちらもプレハブに対して行う (作り直さないので、プレハブで手で直した所は残る)。何度実行しても同じ結果になる。
/// </summary>
public static class ShipWallLookSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_ROOT = "Bomb/Setup/Ship Map/Wall Look/";
    private const string MENU_PATH_RESTORE_COLORS = MENU_ROOT + "1. Restore Breakable Wall Colors (Worn)";
    private const string MENU_PATH_ADD_CRACKS = MENU_ROOT + "2. Add Cracks To Breakable Walls";
    private const string MENU_PATH_REMOVE_CRACKS = MENU_ROOT + "Remove Cracks";
    private const string DIALOG_TITLE = "Ship Wall Look";

    private const string MAP_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Ship.prefab";
    private const string SOURCE_MATERIAL_FOLDER = "Assets/_Project/Materials/MapAsset";
    private const string TINTED_FOLDER = "Assets/_Project/Materials/MapAsset/Tinted";
    private const string CRACK_MATERIAL_FOLDER = "Assets/_Project/Materials/Walls";
    private const string CRACK_TEXTURE_FOLDER = "Assets/_Project/Textures/Walls";

    private const string BREAKABLE_SUFFIX = "_Breakable";
    private const string WORN_SUFFIX = "_Worn";
    private const string BREAKABLE_WALL_GROUP = "Walls_Breakable";
    private const string CRACK_OBJECT_NAME = "Crack";

    private const string BASE_COLOR_PROPERTY = "_BaseColor";
    private const string COLOR_PROPERTY = "_Color";
    private const string SMOOTHNESS_PROPERTY = "_Smoothness";
    private const string EMISSION_COLOR_PROPERTY = "_EmissionColor";
    private const string EMISSION_KEYWORD = "_EMISSION";

    /// <summary>すすけた色: 元の色にかける色 (少し暗く、少し黄ばませる)。</summary>
    private static readonly Color WornMultiplier = new Color(0.8f, 0.78f, 0.72f, 1f);

    /// <summary>すすけた色: 元のつやにかける割合 (つやを少し消す)。</summary>
    private const float WORN_SMOOTHNESS_RATIO = 0.6f;

    /// <summary>大きなひびを入れる板の割合 (0〜1)。</summary>
    private const float CRACK_CHANCE = 0.15f;

    /// <summary>大きなひびの大きさ。板の縦横に対する割合 (板いっぱいに広げる)。</summary>
    private const float BIG_CRACK_COVER_RATIO = 0.96f;

    /// <summary>大きなひびのまわりに散らす小さなひびの数 (片面あたり、下限〜上限)。</summary>
    private const int MIN_SMALL_CRACK_COUNT = 4;
    private const int MAX_SMALL_CRACK_COUNT = 7;

    /// <summary>小さなひびの大きさ。板の短い辺に対する割合 (下限〜上限)。</summary>
    private const float MIN_SMALL_CRACK_RATIO = 0.22f;
    private const float MAX_SMALL_CRACK_RATIO = 0.4f;

    /// <summary>小さなひびの大きさの上限 (m)。</summary>
    private const float MAX_SMALL_CRACK_SIZE = 1.2f;

    /// <summary>
    /// 小さなひびを置く距離。板の中心から板の端までを 1 としたときの範囲。
    /// 1 を超えた分は板の外 (となりの板) に置くので、ひびが板からあふれて広がって見える。
    /// </summary>
    private const float MIN_SMALL_CRACK_SPREAD = 0.6f;
    private const float MAX_SMALL_CRACK_SPREAD = 1.35f;

    /// <summary>となりの板を探すとき、壁の面からのずれをどこまで同じ面とみなすか (m)。</summary>
    private const float SAME_PLANE_TOLERANCE = 0.35f;

    /// <summary>ひび割れを壁の表面からどれだけ浮かせるか (m)。表面とちらつかないように少しだけ離す。</summary>
    private const float CRACK_SURFACE_OFFSET = 0.015f;

    /// <summary>小さなひびと大きなひびの模様の種類の数。</summary>
    private const int SMALL_CRACK_VARIANT_COUNT = 3;
    private const int BIG_CRACK_VARIANT_COUNT = 2;

    private const int CRACK_TEXTURE_SIZE = 512;
    private const int RANDOM_SEED = 1207;

    // ==========================================
    // Public Methods
    // ==========================================

    [MenuItem(MENU_PATH_RESTORE_COLORS)]
    public static void RestoreBreakableWallColors()
    {
        StringBuilder report = new StringBuilder();
        GameObject root = PrefabUtility.LoadPrefabContents(MAP_PREFAB_PATH);

        try
        {
            Dictionary<Material, Material> cache = new Dictionary<Material, Material>();
            int rendererCount = 0;

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (ReplaceBreakableMaterials(renderer, cache, report))
                {
                    rendererCount++;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, MAP_PREFAB_PATH);
            AssetDatabase.SaveAssets();
            report.Insert(0, $"・壊せる壁などの Renderer {rendererCount} 個を、水色から元の色 (少しすすけた色) に戻した。\n・使ったマテリアル {cache.Count} 種類 (Tinted フォルダの *{WORN_SUFFIX})。\n");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        ShowReport(report);
    }

    [MenuItem(MENU_PATH_ADD_CRACKS)]
    public static void AddCracksToBreakableWalls()
    {
        StringBuilder report = new StringBuilder();
        GetOrCreateCrackMaterials(out Material[] bigMaterials, out Material[] smallMaterials, report);
        GameObject root = PrefabUtility.LoadPrefabContents(MAP_PREFAB_PATH);

        try
        {
            Transform group = FindDeep(root.transform, BREAKABLE_WALL_GROUP);

            if (group == null)
            {
                report.AppendLine($"・{BREAKABLE_WALL_GROUP} が見つからなかったので、何もしなかった。");
                ShowReport(report);
                return;
            }

            int removed = RemoveCracks(root);
            System.Random random = new System.Random(RANDOM_SEED);
            List<Panel> panels = new List<Panel>();

            foreach (DestructibleBlock block in group.GetComponentsInChildren<DestructibleBlock>(true))
            {
                if (TryGetPanelShape(block, out PanelShape shape))
                {
                    panels.Add(new Panel(block, shape));
                }
            }

            int crackedCount = 0;
            int smallCount = 0;

            foreach (Panel panel in panels)
            {
                // 15% くらいの板にだけ付ける。乱数は板ごとに同じ順で引くので、何度実行しても同じ板に付く。
                if (random.NextDouble() >= CRACK_CHANCE)
                {
                    continue;
                }

                // 壁は両側の部屋から見えるので、両面に付ける (模様の向きや小さなひびの散り方は面ごとに変える)。
                foreach (float side in new[] { 1f, -1f })
                {
                    AddBigCrack(panel, side, random, bigMaterials);
                    smallCount += AddSmallCracks(panel, panels, side, random, smallMaterials);
                }

                crackedCount++;
            }

            PrefabUtility.SaveAsPrefabAsset(root, MAP_PREFAB_PATH);
            report.Insert(0, $"・壊せる壁の板 {panels.Count} 枚のうち {crackedCount} 枚の両面に、板いっぱいの大きなひびを入れ、まわりに小さなひびを {smallCount} 枚散らした (前の分 {removed} 枚は外して付け直した)。\n");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        ShowReport(report);
    }

    [MenuItem(MENU_PATH_REMOVE_CRACKS)]
    public static void RemoveCracksFromBreakableWalls()
    {
        StringBuilder report = new StringBuilder();
        GameObject root = PrefabUtility.LoadPrefabContents(MAP_PREFAB_PATH);

        try
        {
            int removed = RemoveCracks(root);
            PrefabUtility.SaveAsPrefabAsset(root, MAP_PREFAB_PATH);
            report.AppendLine($"・ひび割れ {removed} 枚を外した。");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        ShowReport(report);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    // ------------------------------------------
    // Colors
    // ------------------------------------------

    /// <summary>Renderer の「_Breakable」のマテリアルを、すすけた元の色に差し替える。差し替えた物があれば true。</summary>
    private static bool ReplaceBreakableMaterials(Renderer renderer, Dictionary<Material, Material> cache, StringBuilder report)
    {
        Material[] materials = renderer.sharedMaterials;
        bool isChanged = false;

        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];

            if (material == null || !material.name.EndsWith(BREAKABLE_SUFFIX))
            {
                continue;
            }

            if (!cache.TryGetValue(material, out Material worn))
            {
                worn = GetOrCreateWornMaterial(material, report);
                cache[material] = worn;
            }

            if (worn != null)
            {
                materials[i] = worn;
                isChanged = true;
            }
        }

        if (isChanged)
        {
            renderer.sharedMaterials = materials;
        }

        return isChanged;
    }

    /// <summary>水色にする前の元のマテリアルを探し、それを少しすすけさせたマテリアルを Tinted フォルダに作る (あれば作り直さず色だけ合わせる)。</summary>
    private static Material GetOrCreateWornMaterial(Material breakable, StringBuilder report)
    {
        string baseName = breakable.name.Substring(0, breakable.name.Length - BREAKABLE_SUFFIX.Length);
        Material source = FindSourceMaterial(baseName);

        if (source == null)
        {
            report.AppendLine($"・{breakable.name} の元のマテリアル {baseName} が見つからなかったので、水色のまま残した。");
            return null;
        }

        string path = $"{TINTED_FOLDER}/{baseName}{WORN_SUFFIX}.mat";
        Material worn = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (worn == null)
        {
            worn = new Material(source);
            AssetDatabase.CreateAsset(worn, path);
        }
        else
        {
            worn.CopyPropertiesFromMaterial(source);
        }

        if (source.HasProperty(BASE_COLOR_PROPERTY))
        {
            worn.SetColor(BASE_COLOR_PROPERTY, source.GetColor(BASE_COLOR_PROPERTY) * WornMultiplier);
        }

        if (source.HasProperty(COLOR_PROPERTY))
        {
            worn.SetColor(COLOR_PROPERTY, source.GetColor(COLOR_PROPERTY) * WornMultiplier);
        }

        if (source.HasProperty(SMOOTHNESS_PROPERTY))
        {
            worn.SetFloat(SMOOTHNESS_PROPERTY, source.GetFloat(SMOOTHNESS_PROPERTY) * WORN_SMOOTHNESS_RATIO);
        }

        // 水色の方で付けていた弱い光は付けない (元のマテリアルの光り方のまま)。
        if (source.HasProperty(EMISSION_COLOR_PROPERTY) && !source.IsKeywordEnabled(EMISSION_KEYWORD))
        {
            worn.DisableKeyword(EMISSION_KEYWORD);
        }

        EditorUtility.SetDirty(worn);
        return worn;
    }

    private static Material FindSourceMaterial(string baseName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>($"{SOURCE_MATERIAL_FOLDER}/{baseName}.mat");

        if (material != null)
        {
            return material;
        }

        foreach (string guid in AssetDatabase.FindAssets($"{baseName} t:Material", new[] { SOURCE_MATERIAL_FOLDER }))
        {
            Material found = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));

            if (found != null && found.name == baseName)
            {
                return found;
            }
        }

        return null;
    }

    // ------------------------------------------
    // Cracks
    // ------------------------------------------

    /// <summary>壁の板の形 (ワールド座標)。壁は東西か南北にまっすぐ置いてあるので、厚みの向きは X か Z。</summary>
    private readonly struct PanelShape
    {
        public readonly Bounds Bounds;
        public readonly Vector3 Normal;
        public readonly Vector3 Along;
        public readonly float Width;
        public readonly float Height;
        public readonly float HalfThickness;

        public PanelShape(Bounds bounds, Vector3 normal, Vector3 along, float width, float height, float halfThickness)
        {
            Bounds = bounds;
            Normal = normal;
            Along = along;
            Width = width;
            Height = height;
            HalfThickness = halfThickness;
        }
    }

    private static bool TryGetPanelShape(DestructibleBlock block, out PanelShape shape)
    {
        shape = default;
        bool hasBounds = false;
        Bounds bounds = new Bounds();

        foreach (Renderer renderer in block.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.GetComponent<WallCrackDecal>() != null || !(renderer is MeshRenderer))
            {
                continue;
            }

            if (hasBounds)
            {
                bounds.Encapsulate(renderer.bounds);
            }
            else
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
        }

        if (!hasBounds || bounds.size.y < 0.3f)
        {
            return false;
        }

        bool isThinX = bounds.size.x < bounds.size.z;
        Vector3 normal = isThinX ? Vector3.right : Vector3.forward;
        Vector3 along = isThinX ? Vector3.forward : Vector3.right;
        float width = isThinX ? bounds.size.z : bounds.size.x;
        float halfThickness = (isThinX ? bounds.size.x : bounds.size.z) * 0.5f;

        if (width < 0.3f)
        {
            return false;
        }

        shape = new PanelShape(bounds, normal, along, width, bounds.size.y, halfThickness);
        return true;
    }

    /// <summary>ひびを入れる板 (壊せる壁1枚) と、その形。</summary>
    private readonly struct Panel
    {
        public readonly DestructibleBlock Block;
        public readonly PanelShape Shape;

        public Panel(DestructibleBlock block, PanelShape shape)
        {
            Block = block;
            Shape = shape;
        }
    }

    /// <summary>板の片面 (side が 1 なら法線の向き、-1 なら反対) に、板いっぱいの大きなひびを1枚貼る。</summary>
    private static void AddBigCrack(Panel panel, float side, System.Random random, Material[] materials)
    {
        PanelShape shape = panel.Shape;
        Vector2 size = new Vector2(shape.Width, shape.Height) * BIG_CRACK_COVER_RATIO;

        // 板は横長・縦長なので、模様は 0° か 180° だけ回して、縦横の伸び方をそろえる。
        int quarterTurns = random.Next(2) * 2;
        Material material = materials[random.Next(materials.Length)];
        Vector3 outward = shape.Normal * side;
        Vector3 surface = FindOutermostSurface(panel.Block, shape, shape.Bounds.center, outward, size);

        CreateCrack(panel.Block, surface, outward, size, quarterTurns, material);
    }

    /// <summary>
    /// 大きなひびのまわりに、小さなひびを散らす。板の端の近くから、少し外 (となりの板) まで広げる。
    /// となりの板に置いたひびは、となりの板の子にする (となりが割れたら一緒に消えるように)。戻り値は置いた数。
    /// </summary>
    private static int AddSmallCracks(Panel panel, List<Panel> panels, float side, System.Random random, Material[] materials)
    {
        PanelShape shape = panel.Shape;
        int count = random.Next(MIN_SMALL_CRACK_COUNT, MAX_SMALL_CRACK_COUNT + 1);
        float shortSide = Mathf.Min(shape.Width, shape.Height);
        Vector3 outward = shape.Normal * side;
        int placed = 0;

        for (int i = 0; i < count; i++)
        {
            float angle = (i + (float)random.NextDouble() * 0.8f) / count * Mathf.PI * 2f;
            float spread = Mathf.Lerp(MIN_SMALL_CRACK_SPREAD, MAX_SMALL_CRACK_SPREAD, (float)random.NextDouble());
            float size = Mathf.Min(MAX_SMALL_CRACK_SIZE, shortSide * Mathf.Lerp(MIN_SMALL_CRACK_RATIO, MAX_SMALL_CRACK_RATIO, (float)random.NextDouble()));
            int quarterTurns = random.Next(4);
            Material material = materials[random.Next(materials.Length)];

            Vector3 point = shape.Bounds.center
                + shape.Along * (Mathf.Cos(angle) * shape.Width * 0.5f * spread)
                + Vector3.up * (Mathf.Sin(angle) * shape.Height * 0.5f * spread);

            if (!TryFindHost(panel, panels, point, out Panel host))
            {
                continue;
            }

            // 置く板からはみ出さないように、中心を板の内側へ寄せる。
            Vector3 center = ClampInside(host.Shape, point, size);
            Vector3 surface = FindOutermostSurface(host.Block, host.Shape, center, outward, new Vector2(size, size));
            CreateCrack(host.Block, surface, outward, new Vector2(size, size), quarterTurns, material);
            placed++;
        }

        return placed;
    }

    /// <summary>point を含む板を探す。自分の板か、同じ面に並んでいるとなりの板。どちらでもなければ false (壁の外なので置かない)。</summary>
    private static bool TryFindHost(Panel self, List<Panel> panels, Vector3 point, out Panel host)
    {
        if (IsOnPanel(self.Shape, point))
        {
            host = self;
            return true;
        }

        float plane = Vector3.Dot(self.Shape.Bounds.center, self.Shape.Normal);

        foreach (Panel other in panels)
        {
            if (other.Block == self.Block || other.Shape.Normal != self.Shape.Normal)
            {
                continue;
            }

            if (Mathf.Abs(Vector3.Dot(other.Shape.Bounds.center, other.Shape.Normal) - plane) > SAME_PLANE_TOLERANCE)
            {
                continue;
            }

            if (IsOnPanel(other.Shape, point))
            {
                host = other;
                return true;
            }
        }

        host = default;
        return false;
    }

    /// <summary>point が板の面 (横と高さの範囲) の中にあれば true。厚みの向きは見ない。</summary>
    private static bool IsOnPanel(PanelShape shape, Vector3 point)
    {
        Vector3 local = point - shape.Bounds.center;
        return Mathf.Abs(Vector3.Dot(local, shape.Along)) <= shape.Width * 0.5f
            && Mathf.Abs(local.y) <= shape.Height * 0.5f;
    }

    /// <summary>大きさ size のひびが板からはみ出さないように、中心を板の内側へ寄せる。</summary>
    private static Vector3 ClampInside(PanelShape shape, Vector3 point, float size)
    {
        Vector3 local = point - shape.Bounds.center;
        float alongLimit = Mathf.Max(0f, (shape.Width - size) * 0.5f);
        float upLimit = Mathf.Max(0f, (shape.Height - size) * 0.5f);
        float along = Mathf.Clamp(Vector3.Dot(local, shape.Along), -alongLimit, alongLimit);
        float up = Mathf.Clamp(local.y, -upLimit, upLimit);
        return shape.Bounds.center + shape.Along * along + Vector3.up * up;
    }

    /// <summary>ひびの板を1枚作り、block の子にする。surface は壁の表面の点、outward は表の向き、size はワールドでの横・縦 (m)。</summary>
    private static void CreateCrack(DestructibleBlock block, Vector3 surface, Vector3 outward, Vector2 size, int quarterTurns, Material material)
    {
        GameObject crack = GameObject.CreatePrimitive(PrimitiveType.Quad);
        crack.name = CRACK_OBJECT_NAME;
        Object.DestroyImmediate(crack.GetComponent<Collider>());
        crack.AddComponent<WallCrackDecal>();

        // Quad は -Z 側から見える。表を外 (outward) に向けるため、+Z を壁の中へ向ける。
        Quaternion worldRotation = Quaternion.LookRotation(-outward, Vector3.up) * Quaternion.Euler(0f, 0f, quarterTurns * 90f);
        bool isSideways = quarterTurns % 2 == 1;
        Vector3 worldSize = isSideways ? new Vector3(size.y, size.x, 1f) : new Vector3(size.x, size.y, 1f);
        Transform parent = block.transform;

        crack.transform.SetParent(parent, false);
        crack.transform.position = surface + outward * CRACK_SURFACE_OFFSET;
        crack.transform.rotation = worldRotation;
        crack.transform.localScale = GetLocalScale(crack.transform, parent, worldSize);
        crack.layer = block.gameObject.layer;
        GameObjectUtility.SetStaticEditorFlags(crack, 0);

        MeshRenderer renderer = crack.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>
    /// ひびを貼る面の位置を探す。ひびの真ん中と四隅の近くへ外から光線を当て、一番手前 (外側) で当たった所を使う。
    /// 板の表面には凹凸があるので、一番手前に合わせると、ひびが凹凸に埋もれない。
    /// 当たり判定に1つも当たらなければ、見た目の箱の面を使う。
    /// </summary>
    private static Vector3 FindOutermostSurface(DestructibleBlock block, PanelShape shape, Vector3 center, Vector3 outward, Vector2 size)
    {
        Collider[] colliders = block.GetComponentsInChildren<Collider>(false);
        float rayLength = shape.HalfThickness * 2f + 1f;
        float halfAlong = size.x * 0.4f;
        float halfUp = size.y * 0.4f;
        Vector3[] samples =
        {
            center,
            center + shape.Along * halfAlong + Vector3.up * halfUp,
            center - shape.Along * halfAlong + Vector3.up * halfUp,
            center + shape.Along * halfAlong - Vector3.up * halfUp,
            center - shape.Along * halfAlong - Vector3.up * halfUp,
        };

        float planeCenter = Vector3.Dot(shape.Bounds.center, outward);
        float bestHeight = float.MinValue;

        foreach (Vector3 sample in samples)
        {
            Ray ray = new Ray(sample + outward * (shape.HalfThickness + 1f - Vector3.Dot(sample - shape.Bounds.center, outward)), -outward);

            foreach (Collider collider in colliders)
            {
                if (!collider.enabled || collider.isTrigger)
                {
                    continue;
                }

                if (collider.Raycast(ray, out RaycastHit hit, rayLength))
                {
                    bestHeight = Mathf.Max(bestHeight, Vector3.Dot(hit.point, outward) - planeCenter);
                }
            }
        }

        if (bestHeight == float.MinValue)
        {
            bestHeight = shape.HalfThickness;
        }

        // center を壁の面の高さ (bestHeight) まで出す。
        return center + outward * (bestHeight - Vector3.Dot(center - shape.Bounds.center, outward));
    }

    /// <summary>
    /// 親の大きさが縦横で違っても、ワールドで worldSize の大きさになる localScale を返す。
    /// 壁は Y 軸まわりに 0° か 90° しか回していないので、子の各軸は親のどれか1つの軸にそろっている。
    /// </summary>
    private static Vector3 GetLocalScale(Transform child, Transform parent, Vector3 worldSize)
    {
        Vector3 parentScale = parent.lossyScale;
        Quaternion local = Quaternion.Inverse(parent.rotation) * child.rotation;
        Vector3 result = Vector3.one;

        for (int axis = 0; axis < 3; axis++)
        {
            Vector3 direction = local * GetAxis(axis);
            int parentAxis = GetDominantAxis(direction);
            float parentSize = Mathf.Max(0.0001f, Mathf.Abs(parentScale[parentAxis]));
            result[axis] = worldSize[axis] / parentSize;
        }

        return result;
    }

    private static Vector3 GetAxis(int axis)
    {
        Vector3 vector = Vector3.zero;
        vector[axis] = 1f;
        return vector;
    }

    private static int GetDominantAxis(Vector3 direction)
    {
        Vector3 abs = new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z));

        if (abs.x >= abs.y && abs.x >= abs.z)
        {
            return 0;
        }

        return abs.y >= abs.z ? 1 : 2;
    }

    private static int RemoveCracks(GameObject root)
    {
        WallCrackDecal[] cracks = root.GetComponentsInChildren<WallCrackDecal>(true);

        foreach (WallCrackDecal crack in cracks)
        {
            Object.DestroyImmediate(crack.gameObject);
        }

        return cracks.Length;
    }

    // ------------------------------------------
    // Crack Assets
    // ------------------------------------------

    private static void GetOrCreateCrackMaterials(out Material[] bigMaterials, out Material[] smallMaterials, StringBuilder report)
    {
        EnsureFolder(CRACK_MATERIAL_FOLDER);
        EnsureFolder(CRACK_TEXTURE_FOLDER);

        smallMaterials = new Material[SMALL_CRACK_VARIANT_COUNT];

        for (int i = 0; i < SMALL_CRACK_VARIANT_COUNT; i++)
        {
            string number = (i + 1).ToString("00");
            Texture2D texture = GetOrCreateCrackTexture($"{CRACK_TEXTURE_FOLDER}/T_Wall_Crack_{number}.asset", RANDOM_SEED + i * 31, false, report);
            smallMaterials[i] = GetOrCreateCrackMaterial($"{CRACK_MATERIAL_FOLDER}/M_Wall_Crack_{number}.mat", texture, report);
        }

        bigMaterials = new Material[BIG_CRACK_VARIANT_COUNT];

        for (int i = 0; i < BIG_CRACK_VARIANT_COUNT; i++)
        {
            string number = (i + 1).ToString("00");
            Texture2D texture = GetOrCreateCrackTexture($"{CRACK_TEXTURE_FOLDER}/T_Wall_Crack_Big_{number}.asset", RANDOM_SEED + 500 + i * 47, true, report);
            bigMaterials[i] = GetOrCreateCrackMaterial($"{CRACK_MATERIAL_FOLDER}/M_Wall_Crack_Big_{number}.mat", texture, report);
        }

        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// ひび割れの模様を描いたテクスチャ。真ん中の当たった跡から、太い割れ目が枝分かれしながら外へ伸びる。
    /// 割れ目以外は透明 (アルファ 0)。マテリアルのアルファの切り抜きで模様だけが見える。
    /// </summary>
    /// <param name="isBig">true なら板いっぱいの大きなひび (割れ目が板の端まで届く)。</param>
    private static Texture2D GetOrCreateCrackTexture(string path, int seed, bool isBig, StringBuilder report)
    {
        int size = CRACK_TEXTURE_SIZE;
        Color32[] pixels = new Color32[size * size];
        System.Random random = new System.Random(seed);
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

        // 大きなひびは当たった跡を真ん中から少しずらし、割れ目を端まで届かせる。
        if (isBig)
        {
            center += new Vector2(((float)random.NextDouble() - 0.5f) * size * 0.2f, ((float)random.NextDouble() - 0.5f) * size * 0.2f);
        }

        // 当たった跡 (真ん中の小さなくぼみ)。
        StampDisc(pixels, size, center, size * (isBig ? 0.03f : 0.025f));

        // 細い線をたくさんではなく、太い割れ目を数本だけ伸ばす。
        int branchCount = isBig ? 4 + random.Next(2) : 3 + random.Next(2);
        float width = size * (isBig ? 0.016f : 0.02f);

        for (int i = 0; i < branchCount; i++)
        {
            float angle = (i + (float)random.NextDouble() * 0.6f) / branchCount * Mathf.PI * 2f;
            float length = isBig
                ? size * (0.45f + (float)random.NextDouble() * 0.17f)
                : size * (0.28f + (float)random.NextDouble() * 0.14f);
            DrawCrackBranch(pixels, size, center, angle, width, length, random, 0, 0.05);
        }

        // 前に作ったテクスチャがあれば、模様だけ描き直す (マテリアルからのつながりはそのまま)。
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        bool isNew = texture == null || !texture.isReadable || texture.width != size || texture.height != size || texture.format != TextureFormat.RGBA32;

        if (isNew)
        {
            if (texture != null)
            {
                AssetDatabase.DeleteAsset(path);
            }

            texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = System.IO.Path.GetFileNameWithoutExtension(path),
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };
        }

        texture.SetPixels32(pixels);
        texture.Apply(true);

        if (isNew)
        {
            AssetDatabase.CreateAsset(texture, path);
            report.AppendLine($"・{path} を作った。");
        }
        else
        {
            EditorUtility.SetDirty(texture);
            report.AppendLine($"・{path} の模様を描き直した。");
        }

        return texture;
    }

    /// <summary>
    /// 割れ目を1本伸ばす。1区間ごとに長さと向きをばらつかせてギザギザにし、先へ行くほど細くする。
    /// ときどき細い枝を1段だけ出す。
    /// </summary>
    private static void DrawCrackBranch(Color32[] pixels, int size, Vector2 start, float angle, float width, float length, System.Random random, int depth, double branchChance)
    {
        Vector2 point = start;
        float travelled = 0f;
        float baseAngle = angle;

        while (travelled < length)
        {
            float step = size * (0.03f + (float)random.NextDouble() * 0.035f);
            float segmentAngle = baseAngle + ((float)random.NextDouble() - 0.5f) * 1f;
            baseAngle += ((float)random.NextDouble() - 0.5f) * 0.25f;

            Vector2 next = point + new Vector2(Mathf.Cos(segmentAngle), Mathf.Sin(segmentAngle)) * step;
            float progress = travelled / length;
            float radius = Mathf.Max(size * 0.003f, width * (1f - progress * 0.85f));

            DrawLine(pixels, size, point, next, radius);

            if (depth < 1 && random.NextDouble() < branchChance)
            {
                float side = random.NextDouble() < 0.5 ? -1f : 1f;
                DrawCrackBranch(pixels, size, next, baseAngle + side * (0.6f + (float)random.NextDouble() * 0.5f), radius * 0.65f, (length - travelled) * 0.45f, random, depth + 1, branchChance);
            }

            point = next;
            travelled += step;
        }
    }

    private static void DrawLine(Color32[] pixels, int size, Vector2 from, Vector2 to, float radius)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / Mathf.Max(0.5f, radius * 0.5f)));

        for (int i = 0; i <= steps; i++)
        {
            StampDisc(pixels, size, Vector2.Lerp(from, to, (float)i / steps), radius);
        }
    }

    private static void StampDisc(Color32[] pixels, int size, Vector2 center, float radius)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radius));
        int maxX = Mathf.Min(size - 1, Mathf.CeilToInt(center.x + radius));
        int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radius));
        int maxY = Mathf.Min(size - 1, Mathf.CeilToInt(center.y + radius));
        float radiusSquared = radius * radius;

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - center.x;
                float dy = y - center.y;

                if (dx * dx + dy * dy <= radiusSquared)
                {
                    pixels[y * size + x] = new Color32(16, 14, 13, 255);
                }
            }
        }
    }

    /// <summary>ひび割れのマテリアル (URP Lit、アルファで切り抜き、つやなし)。</summary>
    private static Material GetOrCreateCrackMaterial(string path, Texture2D texture, StringBuilder report)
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
        material.SetTexture("_BaseMap", texture);
        material.SetTexture("_MainTex", texture);
        material.SetColor(BASE_COLOR_PROPERTY, Color.white);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat(SMOOTHNESS_PROPERTY, 0.05f);
        material.SetFloat("_AlphaClip", 1f);
        material.SetFloat("_Cutoff", 0.5f);
        material.EnableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;

        AssetDatabase.CreateAsset(material, path);
        report.AppendLine($"・{path} を作った。");
        return material;
    }

    // ------------------------------------------
    // Utilities
    // ------------------------------------------

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
            {
                return child;
            }
        }

        return null;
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

    private static void ShowReport(StringBuilder report)
    {
        string text = report.Length > 0 ? report.ToString() : "変更はなかった。";
        Debug.Log($"[{DIALOG_TITLE}]\n{text}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, text, "OK");
    }
}
