using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ステージ3 (格納庫) の真ん中に立つ、組み立て中の巨大ロボを作るエディタ拡張。
/// 形は、角を落とした台形の箱と円柱を組み合わせたオリジナル。部位ごとに分けてあり、最後の爆発でばらばらに飛ぶ。
/// グレネードでは壊れない (外壁と同じ扱い)。
/// </summary>
public static class HangarRobotBuilder
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string MESH_FOLDER = "Assets/_Project/Models/Hangar";
    private const string MESH_PATH = MESH_FOLDER + "/Hangar_Robot_Meshes.asset";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/MapAsset/Hangar";
    private const string SOURCE_MATERIAL_PATH = "Assets/_Project/Materials/MapAsset/Factory/M_Factory_WallBreakable.mat";
    private const string ENERGY_MATERIAL_PATH = "Assets/_Project/Materials/MapAsset/Factory/M_Factory_Energy.mat";

    private const string WHITE = "White";
    private const string BLUE = "Blue";
    private const string DARK = "Dark";
    private const string ACCENT = "Accent";
    private const string ENERGY = "Energy";

    private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();


    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// ロボを parent の下に作る。position は両足の間の床、正面は南 (-Z)。高さは約 18m。
    /// </summary>
    public static Transform Build(Transform parent, Vector3 position)
    {
        Prepare();

        Transform robot = new GameObject("Robot").transform;
        robot.SetParent(parent, false);
        robot.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));

        BuildLeg(robot, -1f);
        BuildLeg(robot, 1f);
        BuildBody(robot);
        BuildHead(robot);
        BuildArm(robot, -1f, true);
        BuildArm(robot, 1f, false);
        BuildBackpack(robot);

        foreach (Transform part in robot)
        {
            StageLookSetupMenu.MakeExplodable(part.gameObject);
        }

        AssetDatabase.SaveAssets();
        return robot;
    }


    // ==========================================
    // Private Methods
    // ==========================================

    // ------------------------------------------
    // Parts (部位の座標はロボの原点から。+Z が正面)
    // ------------------------------------------

    private static void BuildLeg(Transform robot, float side)
    {
        float x = 1.95f * side;

        Transform foot = CreatePart(robot, side < 0f ? "Foot_L" : "Foot_R");
        AddArmor(foot, WHITE, new Vector3(x, 0f, 0.5f), new Vector2(2.3f, 4.4f), new Vector2(1.7f, 2.2f), 1.15f, 0.25f, new Vector2(0f, -0.6f));
        AddArmor(foot, BLUE, new Vector3(x, 0f, 2.2f), new Vector2(2.4f, 1.3f), new Vector2(1.9f, 0.7f), 0.75f, 0.2f, new Vector2(0f, -0.2f));
        AddArmor(foot, DARK, new Vector3(x, 0.9f, -0.1f), new Vector2(1.1f, 1.2f), new Vector2(1f, 1.1f), 1f, 0.2f, Vector2.zero);

        Transform shin = CreatePart(robot, side < 0f ? "Shin_L" : "Shin_R");
        AddArmor(shin, WHITE, new Vector3(x, 1.6f, -0.1f), new Vector2(2.1f, 2.5f), new Vector2(1.7f, 1.8f), 4.2f, 0.35f, Vector2.zero);
        AddArmor(shin, BLUE, new Vector3(x, 1.75f, 1f), new Vector2(1.2f, 0.7f), new Vector2(0.8f, 0.6f), 3.4f, 0.15f, new Vector2(0f, -0.2f));
        AddArmor(shin, ENERGY, new Vector3(x + 1.02f * side, 2.4f, -0.1f), new Vector2(0.08f, 0.5f), new Vector2(0.08f, 0.3f), 2.2f, 0.01f, new Vector2(-0.12f * side, 0f));
        AddArmor(shin, DARK, new Vector3(x, 2f, -1.35f), new Vector2(1f, 0.6f), new Vector2(0.8f, 0.5f), 2.8f, 0.12f, new Vector2(0f, 0.2f));

        Transform knee = CreatePart(robot, side < 0f ? "Knee_L" : "Knee_R");
        AddCylinder(knee, DARK, new Vector3(x, 6.1f, -0.1f), Vector3.right, 0.65f, 1.5f);
        AddArmor(knee, WHITE, new Vector3(x, 5.3f, 0.75f), new Vector2(1.3f, 0.7f), new Vector2(0.9f, 0.4f), 1.7f, 0.2f, new Vector2(0f, -0.15f));
        AddArmor(knee, ACCENT, new Vector3(x, 5.7f, 1.1f), new Vector2(0.5f, 0.14f), new Vector2(0.35f, 0.1f), 0.7f, 0.04f, new Vector2(0f, -0.08f));

        Transform thigh = CreatePart(robot, side < 0f ? "Thigh_L" : "Thigh_R");
        AddArmor(thigh, WHITE, new Vector3(x, 6.5f, -0.1f), new Vector2(1.5f, 1.6f), new Vector2(1.9f, 2f), 2.6f, 0.3f, new Vector2(-0.15f * side, 0f));
        AddArmor(thigh, DARK, new Vector3(x + 0.8f * side, 6.9f, -0.1f), new Vector2(0.2f, 0.9f), new Vector2(0.2f, 1.1f), 1.5f, 0.04f, Vector2.zero);
    }

    private static void BuildBody(Transform robot)
    {
        Transform pelvis = CreatePart(robot, "Pelvis");
        AddArmor(pelvis, DARK, new Vector3(0f, 8.7f, -0.1f), new Vector2(2.2f, 1.7f), new Vector2(2.8f, 1.9f), 1.6f, 0.25f, Vector2.zero);
        AddArmor(pelvis, BLUE, new Vector3(0f, 8.2f, 0.9f), new Vector2(0.8f, 0.6f), new Vector2(1.1f, 0.6f), 1.9f, 0.12f, Vector2.zero);

        foreach (float side in new[] { -1f, 1f })
        {
            AddArmor(pelvis, WHITE, new Vector3(1.35f * side, 7.9f, 1.15f), new Vector2(1.4f, 0.4f), new Vector2(1.2f, 0.4f), 2.2f, 0.1f, new Vector2(-0.1f * side, -0.25f));
            AddArmor(pelvis, WHITE, new Vector3(2.95f * side, 7.7f, -0.1f), new Vector2(0.45f, 1.9f), new Vector2(0.4f, 1.5f), 2.4f, 0.1f, new Vector2(-0.6f * side, 0f));
            AddArmor(pelvis, ACCENT, new Vector3(1.35f * side, 9.3f, 1.2f), new Vector2(0.6f, 0.15f), new Vector2(0.6f, 0.15f), 0.3f, 0.04f, Vector2.zero);
        }

        Transform waist = CreatePart(robot, "Waist");
        AddArmor(waist, DARK, new Vector3(0f, 10.2f, 0f), new Vector2(1.9f, 1.5f), new Vector2(2.2f, 1.7f), 1.1f, 0.3f, Vector2.zero);

        Transform chest = CreatePart(robot, "Chest");
        AddArmor(chest, BLUE, new Vector3(0f, 11f, 0f), new Vector2(2.6f, 2.1f), new Vector2(4.6f, 3.1f), 1.4f, 0.4f, Vector2.zero);
        AddArmor(chest, WHITE, new Vector3(0f, 12.4f, 0f), new Vector2(4.8f, 3.2f), new Vector2(3.9f, 2.4f), 2.1f, 0.5f, new Vector2(0f, -0.1f));

        // 胸の真ん中の炉。メインターゲットを仕掛ける相手の目印にする。
        AddCylinder(chest, DARK, new Vector3(0f, 12.75f, 1.45f), Vector3.forward, 0.85f, 0.5f);
        AddCylinder(chest, ENERGY, new Vector3(0f, 12.75f, 1.55f), Vector3.forward, 0.6f, 0.5f);

        foreach (float side in new[] { -1f, 1f })
        {
            AddArmor(chest, ACCENT, new Vector3(1.6f * side, 12.6f, 1.4f), new Vector2(1f, 0.4f), new Vector2(0.9f, 0.4f), 0.8f, 0.08f, new Vector2(0f, -0.15f));

            for (int i = 0; i < 3; i++)
            {
                AddArmor(chest, DARK, new Vector3(1.6f * side, 12.68f + i * 0.24f, 1.44f - i * 0.045f), new Vector2(0.75f, 0.4f), new Vector2(0.75f, 0.4f), 0.1f, 0.02f, Vector2.zero);
            }

            AddArmor(chest, WHITE, new Vector3(1.35f * side, 14.3f, 0f), new Vector2(0.9f, 1.9f), new Vector2(0.5f, 1.5f), 0.7f, 0.12f, new Vector2(0.1f * side, 0f));
        }
    }

    private static void BuildHead(Transform robot)
    {
        Transform head = CreatePart(robot, "Head");
        AddArmor(head, DARK, new Vector3(0f, 14.4f, 0f), new Vector2(0.9f, 0.9f), new Vector2(0.8f, 0.8f), 0.8f, 0.2f, Vector2.zero);
        AddArmor(head, WHITE, new Vector3(0f, 14.95f, 0f), new Vector2(1.2f, 1.5f), new Vector2(1.5f, 1.7f), 0.7f, 0.25f, Vector2.zero);
        AddArmor(head, DARK, new Vector3(0f, 15.6f, 0f), new Vector2(1.4f, 1.6f), new Vector2(1.4f, 1.6f), 0.42f, 0.25f, Vector2.zero);
        AddArmor(head, ENERGY, new Vector3(0f, 15.68f, 0.62f), new Vector2(1.05f, 0.42f), new Vector2(1.05f, 0.42f), 0.24f, 0.12f, Vector2.zero);
        AddArmor(head, WHITE, new Vector3(0f, 16f, -0.05f), new Vector2(1.55f, 1.8f), new Vector2(0.9f, 1.1f), 0.75f, 0.3f, new Vector2(0f, -0.1f));

        // 頭の真ん中を前後に通るとさかと、耳の後ろのアンテナ
        AddArmor(head, BLUE, new Vector3(0f, 16.1f, -0.1f), new Vector2(0.28f, 1.7f), new Vector2(0.16f, 0.9f), 1.15f, 0.05f, new Vector2(0f, -0.35f));

        foreach (float side in new[] { -1f, 1f })
        {
            AddCylinder(head, DARK, new Vector3(0.78f * side, 15.75f, -0.15f), Vector3.right, 0.36f, 0.25f);
            AddArmor(head, WHITE, new Vector3(0.85f * side, 15.8f, -0.35f), new Vector2(0.14f, 0.4f), new Vector2(0.06f, 0.12f), 2.1f, 0.02f, new Vector2(0.12f * side, -0.45f));
        }
    }

    /// <summary>腕。isFrameOnly なら前腕の装甲をまだ付けていない姿にする (組み立て中)。</summary>
    private static void BuildArm(Transform robot, float side, bool isFrameOnly)
    {
        string suffix = side < 0f ? "L" : "R";
        float x = 3.65f * side;

        Transform shoulder = CreatePart(robot, $"Shoulder_{suffix}");
        AddCylinder(shoulder, DARK, new Vector3(2.6f * side, 13.3f, 0f), Vector3.right, 0.7f, 1.2f);
        AddArmor(shoulder, WHITE, new Vector3(x, 12.1f, 0f), new Vector2(2.4f, 2.7f), new Vector2(1.9f, 2f), 2.6f, 0.4f, new Vector2(-0.15f * side, 0f));
        AddArmor(shoulder, BLUE, new Vector3(x + 0.15f * side, 11.95f, 0f), new Vector2(2.6f, 2.9f), new Vector2(2.5f, 2.8f), 0.5f, 0.4f, Vector2.zero);
        AddArmor(shoulder, ENERGY, new Vector3(x + 1.1f * side, 13f, 0f), new Vector2(0.12f, 1.2f), new Vector2(0.12f, 1f), 0.16f, 0.02f, Vector2.zero);

        Transform upperArm = CreatePart(robot, $"UpperArm_{suffix}");
        AddArmor(upperArm, isFrameOnly ? DARK : WHITE, new Vector3(x, 9.9f, 0f), new Vector2(1.2f, 1.3f), new Vector2(1.3f, 1.4f), 2.1f, 0.25f, Vector2.zero);
        AddCylinder(upperArm, DARK, new Vector3(x, 9.7f, 0f), Vector3.right, 0.55f, 1.3f);

        Transform forearm = CreatePart(robot, $"Forearm_{suffix}");

        if (isFrameOnly)
        {
            AddArmor(forearm, DARK, new Vector3(x, 6.7f, 0.1f), new Vector2(0.8f, 0.9f), new Vector2(0.9f, 1f), 2.7f, 0.2f, Vector2.zero);

            for (int i = 0; i < 3; i++)
            {
                AddCylinder(forearm, ENERGY, new Vector3(x, 7.2f + i * 0.75f, 0.1f), Vector3.up, 0.62f, 0.12f);
            }

            AddCylinder(forearm, ACCENT, new Vector3(x + 0.5f * side, 8f, 0.55f), Vector3.up, 0.12f, 2.5f);
        }
        else
        {
            AddArmor(forearm, WHITE, new Vector3(x, 6.6f, 0.1f), new Vector2(1.5f, 1.7f), new Vector2(1.8f, 2f), 2.9f, 0.3f, Vector2.zero);
            AddArmor(forearm, BLUE, new Vector3(x + 0.85f * side, 6.8f, 0.1f), new Vector2(0.4f, 1.3f), new Vector2(0.4f, 1.6f), 2.6f, 0.1f, new Vector2(0.1f * side, 0f));
        }

        Transform hand = CreatePart(robot, $"Hand_{suffix}");
        AddArmor(hand, DARK, new Vector3(x, 5.6f, 0.15f), new Vector2(0.9f, 1f), new Vector2(1f, 1.1f), 1.1f, 0.15f, Vector2.zero);

        for (int i = 0; i < 4; i++)
        {
            AddArmor(hand, DARK, new Vector3(x - 0.15f * side, 4.9f, -0.25f + i * 0.28f), new Vector2(0.3f, 0.22f), new Vector2(0.4f, 0.24f), 0.8f, 0.04f, new Vector2(0.12f * side, 0f));
        }
    }

    private static void BuildBackpack(Transform robot)
    {
        Transform backpack = CreatePart(robot, "Backpack");
        AddArmor(backpack, DARK, new Vector3(0f, 11.2f, -2.1f), new Vector2(2.6f, 1.2f), new Vector2(3f, 1.6f), 3.2f, 0.3f, Vector2.zero);

        foreach (float side in new[] { -1f, 1f })
        {
            AddArmor(backpack, WHITE, new Vector3(1.1f * side, 11f, -2.9f), new Vector2(1.1f, 1f), new Vector2(0.9f, 0.8f), 3.8f, 0.2f, new Vector2(0f, 0.1f));
            AddCylinder(backpack, DARK, new Vector3(1.1f * side, 10.7f, -2.9f), Vector3.up, 0.5f, 0.8f);
            AddCylinder(backpack, ENERGY, new Vector3(1.1f * side, 10.35f, -2.9f), Vector3.up, 0.36f, 0.14f);
        }
    }

    private static Transform CreatePart(Transform robot, string name)
    {
        Transform part = new GameObject($"Robot_{name}").transform;
        part.SetParent(robot, false);
        return part;
    }

    /// <summary>角を落とした台形の箱を足す。bottomCenter は底の真ん中、topOffset は上の面をずらす量 (x, z)。</summary>
    private static void AddArmor(
        Transform part, string material, Vector3 bottomCenter, Vector2 bottomSize, Vector2 topSize, float height, float chamfer, Vector2 topOffset)
    {
        GameObject armor = new GameObject($"Armor_{material}");
        armor.transform.SetParent(part, false);
        armor.transform.localPosition = bottomCenter;
        armor.AddComponent<MeshFilter>().sharedMesh = GetArmorMesh(bottomSize, topSize, height, chamfer, topOffset);
        armor.AddComponent<MeshRenderer>().sharedMaterial = Materials[material];
    }

    private static void AddCylinder(Transform part, string material, Vector3 center, Vector3 axis, float radius, float length)
    {
        GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(cylinder.GetComponent<Collider>());
        cylinder.name = $"Joint_{material}";
        cylinder.transform.SetParent(part, false);
        cylinder.transform.localPosition = center;
        cylinder.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
        cylinder.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
        cylinder.GetComponent<MeshRenderer>().sharedMaterial = Materials[material];
    }

    // ------------------------------------------
    // Assets
    // ------------------------------------------

    private static void Prepare()
    {
        Meshes.Clear();
        Materials.Clear();
        EnsureFolder(MESH_FOLDER);
        EnsureFolder(MATERIAL_FOLDER);

        // 作り直すたびに入れ替える。
        AssetDatabase.DeleteAsset(MESH_PATH);

        AddMaterial(WHITE, new Color(0.86f, 0.89f, 0.92f), 0.15f);
        AddMaterial(BLUE, new Color(0.08f, 0.27f, 0.62f), 0.3f);
        AddMaterial(DARK, new Color(0.13f, 0.15f, 0.19f), 0.6f);
        AddMaterial(ACCENT, new Color(0.98f, 0.68f, 0.1f), 0.2f);
        Materials[ENERGY] = AssetDatabase.LoadAssetAtPath<Material>(ENERGY_MATERIAL_PATH);
    }

    private static void AddMaterial(string key, Color color, float metallic)
    {
        string path = $"{MATERIAL_FOLDER}/M_Hangar_Robot_{key}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(SOURCE_MATERIAL_PATH));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_PlateSize", 1.2f);
            AssetDatabase.CreateAsset(material, path);
        }

        Materials[key] = material;
    }

    internal static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        int slash = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    private static Mesh GetArmorMesh(Vector2 bottomSize, Vector2 topSize, float height, float chamfer, Vector2 topOffset)
    {
        string key = $"Armor_{bottomSize.x:0.##}x{bottomSize.y:0.##}_{topSize.x:0.##}x{topSize.y:0.##}_{height:0.##}_{chamfer:0.##}_{topOffset.x:0.##}_{topOffset.y:0.##}";

        if (Meshes.TryGetValue(key, out Mesh cached))
        {
            return cached;
        }

        // 上下のふちも少しすぼめて、光の当たる角を作る。
        float edge = Mathf.Min(0.08f, height * 0.2f);
        Vector3[][] rings =
        {
            GetRing(bottomSize - Vector2.one * edge, chamfer, 0f, Vector2.zero),
            GetRing(bottomSize, chamfer, edge, topOffset * (edge / height)),
            GetRing(topSize, chamfer, height - edge, topOffset * (1f - edge / height)),
            GetRing(topSize - Vector2.one * edge * 2f, chamfer, height, topOffset),
        };

        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        for (int ring = 0; ring < rings.Length - 1; ring++)
        {
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) % 8;
                AddTriangle(vertices, triangles, rings[ring][i], rings[ring + 1][i], rings[ring + 1][next]);
                AddTriangle(vertices, triangles, rings[ring][i], rings[ring + 1][next], rings[ring][next]);
            }
        }

        for (int i = 1; i < 7; i++)
        {
            AddTriangle(vertices, triangles, rings[0][0], rings[0][i], rings[0][i + 1]);
            AddTriangle(vertices, triangles, rings[3][0], rings[3][i + 1], rings[3][i]);
        }

        Mesh mesh = new Mesh { name = key };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (Meshes.Count == 0)
        {
            AssetDatabase.CreateAsset(mesh, MESH_PATH);
        }
        else
        {
            AssetDatabase.AddObjectToAsset(mesh, MESH_PATH);
        }

        Meshes[key] = mesh;
        return mesh;
    }

    /// <summary>角を落とした四角の 8 点。上から見て反時計回り。</summary>
    private static Vector3[] GetRing(Vector2 size, float chamfer, float y, Vector2 offset)
    {
        float x = Mathf.Max(0.01f, size.x * 0.5f);
        float z = Mathf.Max(0.01f, size.y * 0.5f);
        float c = Mathf.Min(chamfer, Mathf.Min(x, z) * 0.8f);
        Vector2[] points =
        {
            new Vector2(x - c, -z), new Vector2(x, -z + c), new Vector2(x, z - c), new Vector2(x - c, z),
            new Vector2(-x + c, z), new Vector2(-x, z - c), new Vector2(-x, -z + c), new Vector2(-x + c, -z),
        };

        return System.Array.ConvertAll(points, point => new Vector3(point.x + offset.x, y, point.y + offset.y));
    }

    /// <summary>面ごとに頂点を分けて、角をくっきり見せる。</summary>
    private static void AddTriangle(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
    {
        int start = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);
    }
}
