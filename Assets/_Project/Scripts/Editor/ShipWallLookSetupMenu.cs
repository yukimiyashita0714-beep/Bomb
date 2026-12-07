using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 船マップ (P_Map_Ship) の壊せる壁の見た目を整えるエディタ拡張。
/// ・1. 色を戻す: マップを作ったときに水色へ寄せた「_Breakable」のマテリアルを、元の色を少しすすけさせた「_Worn」のマテリアルに差し替える。
///   UI が水色なので、壁は元の色に戻し、水色は床の配管 (ShipGuidePipeBuilder) に任せる。外壁・柱の暗い鉄色 (_Solid) はそのまま。
/// ・2. ひび割れ: 壊せる壁の板の約半分に、ひび割れ模様の板を両面に貼る。模様は壁の子なので、壁が割れると一緒に消え、復活すると一緒に戻る。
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

    /// <summary>ひび割れを付ける板の割合 (0〜1)。</summary>
    private const float CRACK_CHANCE = 0.5f;

    /// <summary>ひび割れの大きさの下限・上限。板の短い辺に対する割合。</summary>
    private const float MIN_CRACK_SIZE_RATIO = 0.45f;
    private const float MAX_CRACK_SIZE_RATIO = 0.85f;

    /// <summary>ひび割れの大きさの上限 (m)。大きい板でも模様が大きくなりすぎないようにする。</summary>
    private const float MAX_CRACK_SIZE = 2.4f;

    /// <summary>ひび割れを壁の表面からどれだけ浮かせるか (m)。表面とちらつかないように少しだけ離す。</summary>
    private const float CRACK_SURFACE_OFFSET = 0.015f;

    /// <summary>ひび割れの模様の種類の数。</summary>
    private const int CRACK_VARIANT_COUNT = 3;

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
        Material[] crackMaterials = GetOrCreateCrackMaterials(report);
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
            DestructibleBlock[] blocks = group.GetComponentsInChildren<DestructibleBlock>(true);
            int crackedCount = 0;

            foreach (DestructibleBlock block in blocks)
            {
                // 半分くらいの板にだけ付ける。乱数は板ごとに同じ順で引くので、何度実行しても同じ板に付く。
                bool isCracked = random.NextDouble() < CRACK_CHANCE;
                double sideA = random.NextDouble();
                double sideB = random.NextDouble();

                if (!isCracked || !TryGetPanelShape(block, out PanelShape shape))
                {
                    continue;
                }

                AddCrack(block, shape, 1f, random, crackMaterials, sideA);
                AddCrack(block, shape, -1f, random, crackMaterials, sideB);
                crackedCount++;
            }

            PrefabUtility.SaveAsPrefabAsset(root, MAP_PREFAB_PATH);
            report.Insert(0, $"・壊せる壁の板 {blocks.Length} 枚のうち {crackedCount} 枚の両面に、ひび割れを付けた (前の分 {removed} 枚は外して付け直した)。\n");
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

    /// <summary>板の片面 (side が 1 なら法線の向き、-1 なら反対) に、ひび割れの板を1枚貼る。</summary>
    private static void AddCrack(DestructibleBlock block, PanelShape shape, float side, System.Random random, Material[] materials, double variantRoll)
    {
        float shortSide = Mathf.Min(shape.Width, shape.Height);
        float size = Mathf.Min(MAX_CRACK_SIZE, shortSide * Mathf.Lerp(MIN_CRACK_SIZE_RATIO, MAX_CRACK_SIZE_RATIO, (float)random.NextDouble()));
        float alongRange = Mathf.Max(0f, (shape.Width - size) * 0.5f) * 0.8f;
        float upRange = Mathf.Max(0f, (shape.Height - size) * 0.5f) * 0.8f;
        float alongOffset = Mathf.Lerp(-alongRange, alongRange, (float)random.NextDouble());
        float upOffset = Mathf.Lerp(-upRange, upRange, (float)random.NextDouble());
        int quarterTurns = random.Next(4);

        Vector3 outward = shape.Normal * side;
        Vector3 center = shape.Bounds.center + shape.Along * alongOffset + Vector3.up * upOffset;
        Vector3 surface = FindSurface(block, center, outward, shape.HalfThickness);

        GameObject crack = GameObject.CreatePrimitive(PrimitiveType.Quad);
        crack.name = CRACK_OBJECT_NAME;
        Object.DestroyImmediate(crack.GetComponent<Collider>());
        crack.AddComponent<WallCrackDecal>();

        // Quad は -Z 側から見える。表を外 (outward) に向けるため、+Z を壁の中へ向ける。
        Quaternion worldRotation = Quaternion.LookRotation(-outward, Vector3.up) * Quaternion.Euler(0f, 0f, quarterTurns * 90f);
        Transform parent = block.transform;

        crack.transform.SetParent(parent, false);
        crack.transform.position = surface + outward * CRACK_SURFACE_OFFSET;
        crack.transform.rotation = worldRotation;
        crack.transform.localScale = GetLocalScale(crack.transform, parent, new Vector3(size, size, 1f));
        crack.layer = block.gameObject.layer;
        GameObjectUtility.SetStaticEditorFlags(crack, 0);

        MeshRenderer renderer = crack.GetComponent<MeshRenderer>();
        int variant = Mathf.Clamp((int)(variantRoll * materials.Length), 0, materials.Length - 1);
        renderer.sharedMaterial = materials[variant];
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>
    /// 壁の表面の位置を探す。壁の当たり判定へ外から光線を当て、当たればそこ、当たらなければ見た目の箱の面を使う。
    /// 板の表面には凹凸があるので、箱の面だと模様が浮いて見えることがある。
    /// </summary>
    private static Vector3 FindSurface(DestructibleBlock block, Vector3 center, Vector3 outward, float halfThickness)
    {
        Vector3 boxFace = center + outward * halfThickness;
        Ray ray = new Ray(center + outward * (halfThickness + 1f), -outward);
        float bestDistance = float.MaxValue;
        Vector3 best = boxFace;

        foreach (Collider collider in block.GetComponentsInChildren<Collider>(false))
        {
            if (!collider.enabled || collider.isTrigger)
            {
                continue;
            }

            if (collider.Raycast(ray, out RaycastHit hit, halfThickness * 2f + 1f) && hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                best = hit.point;
            }
        }

        return best;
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

    private static Material[] GetOrCreateCrackMaterials(StringBuilder report)
    {
        EnsureFolder(CRACK_MATERIAL_FOLDER);
        EnsureFolder(CRACK_TEXTURE_FOLDER);

        Material[] materials = new Material[CRACK_VARIANT_COUNT];

        for (int i = 0; i < CRACK_VARIANT_COUNT; i++)
        {
            string number = (i + 1).ToString("00");
            Texture2D texture = GetOrCreateCrackTexture($"{CRACK_TEXTURE_FOLDER}/T_Wall_Crack_{number}.asset", RANDOM_SEED + i * 31, report);
            materials[i] = GetOrCreateCrackMaterial($"{CRACK_MATERIAL_FOLDER}/M_Wall_Crack_{number}.mat", texture, report);
        }

        AssetDatabase.SaveAssets();
        return materials;
    }

    /// <summary>
    /// ひび割れの模様を描いたテクスチャ。真ん中の当たった跡から、太い割れ目が枝分かれしながら外へ伸びる。
    /// 割れ目以外は透明 (アルファ 0)。マテリアルのアルファの切り抜きで模様だけが見える。
    /// </summary>
    private static Texture2D GetOrCreateCrackTexture(string path, int seed, StringBuilder report)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        if (texture != null)
        {
            return texture;
        }

        int size = CRACK_TEXTURE_SIZE;
        Color32[] pixels = new Color32[size * size];
        System.Random random = new System.Random(seed);
        Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

        // 当たった跡 (真ん中の小さなくぼみ)。
        StampDisc(pixels, size, center, size * 0.025f);

        int branchCount = 5 + random.Next(3);

        for (int i = 0; i < branchCount; i++)
        {
            float angle = (i + (float)random.NextDouble() * 0.6f) / branchCount * Mathf.PI * 2f;
            DrawCrackBranch(pixels, size, center, angle, size * 0.011f, size * (0.3f + (float)random.NextDouble() * 0.17f), random, 0);
        }

        texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = System.IO.Path.GetFileNameWithoutExtension(path),
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
        };
        texture.SetPixels32(pixels);
        texture.Apply(true);

        AssetDatabase.CreateAsset(texture, path);
        report.AppendLine($"・{path} を作った。");
        return texture;
    }

    /// <summary>割れ目を1本、少しずつ向きを変えながら伸ばす。途中で細い枝を出す。</summary>
    private static void DrawCrackBranch(Color32[] pixels, int size, Vector2 start, float angle, float width, float length, System.Random random, int depth)
    {
        Vector2 point = start;
        float travelled = 0f;
        float step = size * 0.012f;

        while (travelled < length)
        {
            angle += ((float)random.NextDouble() - 0.5f) * 0.7f;
            Vector2 next = point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step;
            float progress = travelled / length;
            float radius = Mathf.Max(size * 0.0025f, width * (1f - progress * 0.8f));

            DrawLine(pixels, size, point, next, radius);

            if (depth < 2 && random.NextDouble() < 0.12)
            {
                float side = random.NextDouble() < 0.5 ? -1f : 1f;
                DrawCrackBranch(pixels, size, next, angle + side * (0.5f + (float)random.NextDouble() * 0.6f), radius * 0.7f, (length - travelled) * 0.5f, random, depth + 1);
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
