using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ステージを「SF の工場」の見た目にする。StageLookSetupMenu が壁と床を並べたあとに呼ぶ。
/// ・壁、天井、扉、箱のマテリアルを、装甲板の継ぎ目と水色の光の線が付くものに替える。
/// ・外壁に、パイプ、機械、画面、組織のマークを付ける。
/// 付けた物は、外壁とは別に爆弾で壊せる (壊れて元に戻る動きは、中の壊せる壁と同じ)。
/// </summary>
public static class FactoryLookBuilder
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/MapAsset/Factory";
    private const string GRIME_PATH = "Assets/_Project/Textures/Walls/T_Factory_Grime.png";
    private const string PACK_PROPS = "Assets/Asset/Pack/!Prefabs/Props";
    private const string PACK_COLUMNS = "Assets/Asset/Pack/!Prefabs/Columns";
    private const string TANK_PATH = "Assets/Asset/Modular_Spaceship_Level/FBX/Assets_misc/Module_Ss_asset_Tu_1.FBX";
    private const string SCREEN_PATH = "Assets/Asset/Modular_Spaceship_Level/FBX/Assets_misc/Module_Ss_asset_Scree_2.FBX";
    private const float SCREEN_SCALE = 1.6f;

    private const int GRIME_SIZE = 512;
    private const float FULL_PANEL_LENGTH = 3.9f;

    /// <summary>扉の枠からこれより近い所には、床に置く機械を置かない (m)。</summary>
    public const float DOOR_CLEARANCE = 5f;

    private static readonly string[] MachinePaths =
    {
        PACK_PROPS + "/PC_B.prefab",
        TANK_PATH,
        PACK_PROPS + "/PC_C.prefab",
        PACK_COLUMNS + "/Column_13.prefab",
    };

    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>マテリアルと汚れの画像を用意する。すでにあるものは、手で調整した値を残す。</summary>
    public static void Prepare()
    {
        Materials.Clear();
        Texture2D grime = GetGrimeTexture();

        if (!AssetDatabase.IsValidFolder(MATERIAL_FOLDER))
        {
            AssetDatabase.CreateFolder(Path.GetDirectoryName(MATERIAL_FOLDER).Replace('\\', '/'), Path.GetFileName(MATERIAL_FOLDER));
        }

        Color cyan = new Color(0.25f, 1.9f, 2.6f);
        AddWall("Wall", grime, new Color(0.34f, 0.41f, 0.5f), 0f, 0f, 0.35f, 2f, 0.22f, false, cyan, 8f);
        AddWall("WallBreakable", grime, new Color(0.78f, 0.81f, 0.84f), 0f, 0f, 0.1f, 2f, 0.12f, false, Color.black, 0f);
        AddWall("Ceiling", grime, new Color(0.2f, 0.24f, 0.29f), 0f, 0f, 0.35f, 4f, 0.15f, false, cyan, 8f);
        AddWall("Door", grime, new Color(0.95f, 0.62f, 0.1f), 0f, 0f, 0.1f, 50f, 0f, false, Color.black, 0f);
        AddWall("DoorFrame", grime, new Color(0.1f, 0.13f, 0.18f), 0f, 0f, 0.4f, 50f, 0f, false, Color.black, 0f);
        AddWall("Crate", grime, new Color(0.82f, 0.66f, 0.36f), 0f, 0f, 0.1f, 2f, 0.1f, false, Color.black, 0f);
        AddWall("Cover", grime, new Color(0.45f, 0.51f, 0.58f), 0f, 0f, 0.3f, 2f, 0.15f, true, Color.black, 0f);
        AddWall("Pipe", grime, new Color(0.6f, 0.66f, 0.72f), 0f, 0f, 0.4f, 50f, 0f, false, Color.black, 0f);
        AddWall("PipeJoint", grime, new Color(0.12f, 0.15f, 0.2f), 0f, 0f, 0.5f, 50f, 0f, false, Color.black, 0f);

        Material energy = GetMaterial("Energy", "Universal Render Pipeline/Unlit", out bool isNewEnergy);

        if (isNewEnergy)
        {
            energy.SetColor("_BaseColor", cyan);
            EditorUtility.SetDirty(energy);
        }

        Material emblem = GetMaterial("Emblem", "Bomb/FactoryEmblem", out bool isNew);

        if (isNew)
        {
            emblem.SetTexture("_GrimeMap", grime);
            emblem.SetColor("_BaseColor", new Color(0.75f, 0.9f, 1f));
            EditorUtility.SetDirty(emblem);
        }
    }

    /// <summary>天井の材質。2階の床の裏 (1階の天井) にも使う。</summary>
    public static Material GetCeilingMaterial()
    {
        return Materials["Ceiling"];
    }

    /// <summary>マップ全体のマテリアルを工場のものに替える。</summary>
    public static void ApplyMaterials(GameObject root)
    {
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            bool isChanged = false;

            for (int i = 0; i < materials.Length; i++)
            {
                string key = materials[i] != null ? GetReplacement(materials[i].name) : null;

                if (key != null)
                {
                    materials[i] = Materials[key];
                    isChanged = true;
                }
            }

            if (isChanged)
            {
                renderer.sharedMaterials = materials;
            }
        }
    }

    /// <summary>
    /// 外壁の板1枚の前に飾りを置く。panel の +Z が部屋の中、X が壁に沿う向き、原点が板の足元の真ん中。
    /// along は壁に沿った位置、depth は板の厚み。
    /// 飾りは爆弾で壊せるように、壁 (壊せない) の子にせず decorations に1つずつ入れる。壁に描いたマークだけは壁の子にする。
    /// </summary>
    public static void DecoratePanel(
        Transform panel, Transform decorations, float along, float bottom, float length, float depth, bool isNearDoor)
    {
        bool isLower = Mathf.Approximately(bottom, 0f);
        bool isMiddle = Mathf.Approximately(bottom, 4f);

        if (!isLower && !isMiddle)
        {
            return;
        }

        int index = Mathf.FloorToInt(along / 4f);
        int slot = ((index % 5) + 5) % 5;
        bool isFull = length >= FULL_PANEL_LENGTH;

        if (isMiddle)
        {
            // 壁の上のほうを横に通る太いパイプと、水色に光る細いエネルギー管
            Transform pipes = CreateUnit("Pipes", panel, decorations);
            AddPipe(pipes, new Vector3(0f, 2.75f, depth + 0.22f), Vector3.right, length, 0.17f, "Pipe");
            AddPipe(pipes, new Vector3(0f, 3.2f, depth + 0.16f), Vector3.right, length, 0.07f, "Energy");
            FinishUnit(pipes);
        }

        if (!isFull)
        {
            return;
        }

        if (isMiddle && slot == 1)
        {
            Transform screen = CreateUnit("Screen", panel, decorations);
            AddScreen(screen, new Vector3(0f, 0.35f, depth));
            AddLight(screen, new Vector3(0f, 0.6f, depth + 1.6f));
            FinishUnit(screen);
        }
        else if (isMiddle && slot == 3)
        {
            AddEmblem(panel, new Vector3(0f, 1.3f, depth + 0.03f), 2.2f);
        }

        if (slot == 0)
        {
            // 床から上のパイプへつながる縦のパイプ
            float height = isLower ? 4f : 2.75f;
            Transform risers = CreateUnit("Risers", panel, decorations);
            AddPipe(risers, new Vector3(1.2f, height * 0.5f, depth + 0.22f), Vector3.up, height, 0.13f, "Pipe");
            AddPipe(risers, new Vector3(0.75f, height * 0.5f, depth + 0.18f), Vector3.up, height, 0.08f, "Pipe");
            FinishUnit(risers);
        }

        if (isLower && slot == 2 && !isNearDoor)
        {
            int machine = (Mathf.Abs(index) / 5 + Mathf.Abs(Mathf.RoundToInt(panel.position.x + panel.position.z)) / 7) % MachinePaths.Length;
            Transform unit = CreateUnit("Machine", panel, decorations);
            AddModel(unit, MachinePaths[machine], new Vector3(0f, 0f, depth));

            if (MachinePaths[machine] == TANK_PATH)
            {
                // ガラスの筒の中で光るエネルギー
                AddCylinder(unit, "Energy", new Vector3(0f, 1.2f, depth + 0.69f), Quaternion.identity, new Vector3(0.5f, 0.45f, 0.5f));
            }

            FinishUnit(unit);
        }
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>元のマテリアルの名前から、替える先を選ぶ。替えないものは null。</summary>
    private static string GetReplacement(string name)
    {
        if (!name.StartsWith("M_MapAsset_"))
        {
            return null;
        }

        bool isBreakable = name.EndsWith("_Worn") || name.EndsWith("_Breakable");

        if (name.Contains("_Do1r_") || name.Contains("_DoCa_"))
        {
            return "Door";
        }

        if (name.Contains("_frame2_") || name.Contains("_Do2r_"))
        {
            return "DoorFrame";
        }

        if (name.Contains("_Asset_metal1_"))
        {
            return isBreakable ? "Crate" : "Cover";
        }

        if (name.EndsWith("_Solid"))
        {
            return "Wall";
        }

        if (isBreakable)
        {
            return "WallBreakable";
        }

        return name.Contains("_Roof_") ? "Ceiling" : null;
    }

    private static void AddWall(
        string key, Texture2D grime, Color color, float rust, float dirt, float metallic,
        float plateSize, float plateContrast, bool hasStripe, Color glow, float glowSpacing)
    {
        Material material = GetMaterial(key, "Bomb/FactoryWall", out bool isNew);

        if (!isNew)
        {
            return;
        }

        material.SetTexture("_GrimeMap", grime);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_RustAmount", rust);
        material.SetFloat("_DirtAmount", dirt);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_PlateSize", plateSize);
        material.SetFloat("_HasStripe", hasStripe ? 1f : 0f);
        material.SetFloat("_PlateContrast", plateContrast);
        material.SetColor("_GlowColor", glow);
        material.SetFloat("_GlowSpacing", glowSpacing);
        EditorUtility.SetDirty(material);
    }

    private static Material GetMaterial(string key, string shaderName, out bool isNew)
    {
        string path = $"{MATERIAL_FOLDER}/M_Factory_{key}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        isNew = material == null;

        if (isNew)
        {
            material = new Material(Shader.Find(shaderName));
            AssetDatabase.CreateAsset(material, path);
        }

        Materials[key] = material;
        return material;
    }

    private static void AddPipe(Transform parent, Vector3 center, Vector3 direction, float length, float radius, string key)
    {
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction);
        AddCylinder(parent, key, center, rotation, new Vector3(radius * 2f, length * 0.5f, radius * 2f));
        AddCylinder(parent, "PipeJoint", center, rotation, new Vector3(radius * 2.7f, 0.07f, radius * 2.7f));
    }

    private static void AddCylinder(Transform parent, string key, Vector3 center, Quaternion rotation, Vector3 scale)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cylinder.name = key;
        cylinder.transform.SetParent(parent, false);
        cylinder.transform.localPosition = center;
        cylinder.transform.localRotation = rotation;
        cylinder.transform.localScale = scale;
        cylinder.GetComponent<Renderer>().sharedMaterial = Materials[key];
        Object.DestroyImmediate(cylinder.GetComponent<Collider>());
    }

    /// <summary>水色の図が出ている大きな画面。背中が anchor の面に付く。</summary>
    private static void AddScreen(Transform parent, Vector3 anchor)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SCREEN_PATH);

        if (source == null)
        {
            Debug.LogWarning($"[{nameof(FactoryLookBuilder)}] 画面のモデルが無いので置かない: {SCREEN_PATH}");
            return;
        }

        // モデルは寝た形なので起こす。表 (画面の面) が +Z を向くほうの回し方を選ぶ。
        GameObject screen = (GameObject)PrefabUtility.InstantiatePrefab(source, parent.gameObject.scene);
        Quaternion rest = screen.transform.rotation;
        screen.transform.localScale *= SCREEN_SCALE;
        MeshRenderer renderer = screen.GetComponentInChildren<MeshRenderer>();
        Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        Material[] materials = renderer.sharedMaterials;
        int display = System.Array.FindIndex(materials, material => material.name.Contains("Display3"));

        foreach (float angle in new[] { 90f, -90f })
        {
            screen.transform.rotation = Quaternion.Euler(angle, 0f, 0f) * rest;

            if (display < 0 || renderer.transform.TransformPoint(mesh.GetSubMesh(display).bounds.center).z > renderer.bounds.center.z)
            {
                break;
            }
        }

        for (int i = 0; i < materials.Length; i++)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/MapAsset/M_MapAsset_{materials[i].name}_TwoSided.mat");
            materials[i] = material != null ? material : materials[i];
        }

        renderer.sharedMaterials = materials;
        Bounds bounds = renderer.bounds;
        Vector3 localPosition = screen.transform.position + anchor - new Vector3(bounds.center.x, bounds.min.y, bounds.min.z);
        Quaternion localRotation = screen.transform.rotation;
        screen.transform.SetParent(parent, false);
        screen.transform.localPosition = localPosition;
        screen.transform.localRotation = localRotation;
    }

    /// <summary>画面のまわりを水色に照らす明かり。影は付けない。</summary>
    private static void AddLight(Transform parent, Vector3 position)
    {
        Light light = new GameObject("GlowLight").AddComponent<Light>();
        light.transform.SetParent(parent, false);
        light.transform.localPosition = position;
        light.type = LightType.Point;
        light.color = new Color(0.35f, 0.85f, 1f);
        light.intensity = 9f;
        light.range = 11f;
        light.shadows = LightShadows.None;
    }

    private static void AddEmblem(Transform parent, Vector3 center, float size)
    {
        GameObject emblem = GameObject.CreatePrimitive(PrimitiveType.Quad);
        emblem.name = "Emblem";
        emblem.transform.SetParent(parent, false);
        emblem.transform.localPosition = center;
        emblem.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        emblem.transform.localScale = Vector3.one * size;
        emblem.GetComponent<Renderer>().sharedMaterial = Materials["Emblem"];
        Object.DestroyImmediate(emblem.GetComponent<Collider>());
    }

    /// <summary>モデルを、背中が anchor の面に、足元が anchor の高さに来るように置く。</summary>
    private static void AddModel(Transform parent, string path, Vector3 anchor)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);

        if (source == null)
        {
            Debug.LogWarning($"[{nameof(FactoryLookBuilder)}] 飾りのモデルが無いので置かない: {path}");
            return;
        }

        // 範囲を測るあいだは、向きの付いていない場所に置く。
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source, parent.gameObject.scene);
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = renderers[0].bounds;

        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        foreach (Light light in model.GetComponentsInChildren<Light>(true))
        {
            light.enabled = false;
        }

        Vector3 offset = anchor - new Vector3(bounds.center.x, bounds.min.y, bounds.min.z);
        Vector3 localPosition = model.transform.position + offset;
        Quaternion localRotation = model.transform.rotation;
        model.transform.SetParent(parent, false);
        model.transform.localPosition = localPosition;
        model.transform.localRotation = localRotation;
    }

    /// <summary>飾り1つの入れ物を、壁の板と同じ位置と向きで作る。</summary>
    private static Transform CreateUnit(string name, Transform panel, Transform decorations)
    {
        Transform unit = new GameObject($"{name}_{panel.name}").transform;
        unit.SetParent(decorations, false);
        unit.SetPositionAndRotation(panel.position, panel.rotation);
        return unit;
    }

    private static void FinishUnit(Transform unit)
    {
        if (unit.childCount == 0)
        {
            Object.DestroyImmediate(unit.gameObject);
            return;
        }

        foreach (Transform child in unit.GetComponentsInChildren<Transform>(true))
        {
            GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
        }

        StageLookSetupMenu.MakeDecorationBreakable(unit.gameObject);
    }

    // ------------------------------------------
    // Grime Texture
    // ------------------------------------------

    /// <summary>継ぎ目なく並べられる汚れの画像。R 細かいむら / G 大きいむら / B 縦のたれ用のむら。</summary>
    private static Texture2D GetGrimeTexture()
    {
        if (!File.Exists(GRIME_PATH))
        {
            Texture2D texture = new Texture2D(GRIME_SIZE, GRIME_SIZE, TextureFormat.RGB24, false);
            Color[] pixels = new Color[GRIME_SIZE * GRIME_SIZE];

            for (int y = 0; y < GRIME_SIZE; y++)
            {
                for (int x = 0; x < GRIME_SIZE; x++)
                {
                    float u = (float)x / GRIME_SIZE;
                    float v = (float)y / GRIME_SIZE;
                    pixels[y * GRIME_SIZE + x] = new Color(
                        GetTiledNoise(u, v, 8, 5, 11),
                        GetTiledNoise(u, v, 6, 5, 47),
                        GetTiledNoise(u, v, 16, 4, 83));
                }
            }

            texture.SetPixels(pixels);
            File.WriteAllBytes(GRIME_PATH, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(GRIME_PATH);

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(GRIME_PATH);
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(GRIME_PATH);
    }

    private static float GetTiledNoise(float u, float v, int cells, int octaves, int seed)
    {
        float sum = 0f;
        float amplitude = 0.5f;

        for (int i = 0; i < octaves; i++)
        {
            float x = u * cells;
            float y = v * cells;
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = Mathf.SmoothStep(0f, 1f, x - x0);
            float fy = Mathf.SmoothStep(0f, 1f, y - y0);
            float lower = Mathf.Lerp(GetHash(x0, y0, cells, seed + i), GetHash(x0 + 1, y0, cells, seed + i), fx);
            float upper = Mathf.Lerp(GetHash(x0, y0 + 1, cells, seed + i), GetHash(x0 + 1, y0 + 1, cells, seed + i), fx);
            sum += Mathf.Lerp(lower, upper, fy) * amplitude;
            amplitude *= 0.5f;
            cells *= 2;
        }

        return sum;
    }

    private static float GetHash(int x, int y, int cells, int seed)
    {
        unchecked
        {
            uint hash = (uint)(x % cells) * 374761393u + (uint)(y % cells) * 668265263u + (uint)seed * 2246822519u;
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            hash ^= hash >> 16;
            return (hash & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }
}
