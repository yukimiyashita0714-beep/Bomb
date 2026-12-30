using UnityEditor;
using UnityEngine;

/// <summary>
/// ステージ3 (格納庫) の吹き抜けの奥に立つ動力炉を作る。HangarMapBuilder から呼ぶ。
/// ・炉心、台座、柱、天井へつながる頭の部分は、グレネードでは壊れず、最後の爆発で飛ぶ。
/// ・まわりの装甲板と冷却タンクは壊せる。装甲板をはがすと、中の光る炉心が見える。
/// 材質は壁や扉と同じ M_Factory_* だけを使い、建物の内装となじませる。
/// </summary>
public static class HangarReactorBuilder
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string FACTORY_FOLDER = "Assets/_Project/Materials/MapAsset/Factory";

    /// <summary>台座の幅と、炉心の下の端・上の端の高さ (m)。</summary>
    private const float BODY_SIZE = 10f;
    private const float CORE_BOTTOM = 1.8f;
    private const float CORE_TOP = 16.2f;

    private const int LEVEL_COUNT = 3;
    private const float LEVEL_HEIGHT = (CORE_TOP - CORE_BOTTOM) / LEVEL_COUNT;

    private const float POST_OFFSET = 4.4f;
    private const float POST_SIZE = 0.9f;

    /// <summary>装甲板1枚の大きさ (m)。段と段の間は空けて、炉心の光が漏れるようにする。</summary>
    private const float PANEL_WIDTH = 3.86f;
    private const float PANEL_HEIGHT = 3.2f;
    private const float PANEL_THICKNESS = 0.35f;

    private const float TANK_OFFSET_X = 6.7f;
    private const float TANK_OFFSET_Z = 2.2f;

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>動力炉を parent の下に作る。position は台座の真ん中の床。高さは吹き抜けの天井まで届く。</summary>
    public static Transform Build(Transform parent, Vector3 position)
    {
        Transform reactor = new GameObject("Reactor").transform;
        reactor.SetParent(parent, false);
        reactor.localPosition = position;

        BuildBase(reactor);
        BuildHead(reactor);

        for (int level = 0; level < LEVEL_COUNT; level++)
        {
            float bottom = CORE_BOTTOM + LEVEL_HEIGHT * level;
            BuildCore(reactor, level, bottom);
            BuildPosts(reactor, level, bottom);
            BuildPanels(reactor, level, bottom);
        }

        foreach (float x in new[] { -TANK_OFFSET_X, TANK_OFFSET_X })
        {
            foreach (float z in new[] { -TANK_OFFSET_Z, TANK_OFFSET_Z })
            {
                BuildTank(reactor, x, z);
            }
        }

        return reactor;
    }


    // ==========================================
    // Private Methods
    // ==========================================

    private static void BuildBase(Transform reactor)
    {
        Transform unit = CreateUnit(reactor, "Reactor_Base", Vector3.zero);
        AddBox(unit, new Vector3(0f, 0.6f, 0f), new Vector3(BODY_SIZE, 1.2f, BODY_SIZE), "DoorFrame");
        AddBox(unit, new Vector3(0f, 1.5f, 0f), new Vector3(BODY_SIZE - 1.6f, 0.6f, BODY_SIZE - 1.6f), "Wall");
        AddBox(unit, new Vector3(0f, 1.05f, 0f), new Vector3(BODY_SIZE + 0.06f, 0.1f, BODY_SIZE + 0.06f), "Energy");
        StageLookSetupMenu.MakeExplodable(unit.gameObject);
    }

    /// <summary>炉心の上のふたと、天井へつながる太い部分。</summary>
    private static void BuildHead(Transform reactor)
    {
        Transform lid = CreateUnit(reactor, "Reactor_Lid", new Vector3(0f, CORE_TOP, 0f));
        AddBox(lid, new Vector3(0f, 0.6f, 0f), new Vector3(BODY_SIZE, 1.2f, BODY_SIZE), "DoorFrame");
        AddBox(lid, new Vector3(0f, 0.3f, 0f), new Vector3(BODY_SIZE + 0.06f, 0.1f, BODY_SIZE + 0.06f), "Energy");
        StageLookSetupMenu.MakeExplodable(lid.gameObject);

        float bottom = CORE_TOP + 1.2f;
        float height = HangarMapBuilder.HALL_HEIGHT - bottom;
        Transform duct = CreateUnit(reactor, "Reactor_Duct", new Vector3(0f, bottom, 0f));
        AddBox(duct, new Vector3(0f, height * 0.5f, 0f), new Vector3(6f, height, 6f), "Wall");

        foreach (float x in new[] { -3.8f, 3.8f })
        {
            foreach (float z in new[] { -3.8f, 3.8f })
            {
                AddCylinder(duct, new Vector3(x, height * 0.5f, z), Vector3.up, 0.45f, height, "Pipe");
            }
        }

        StageLookSetupMenu.MakeExplodable(duct.gameObject);
    }

    private static void BuildCore(Transform reactor, int level, float bottom)
    {
        Transform unit = CreateUnit(reactor, $"Reactor_Core_{level + 1}", new Vector3(0f, bottom, 0f));
        AddCylinder(unit, new Vector3(0f, LEVEL_HEIGHT * 0.5f, 0f), Vector3.up, 2.2f, LEVEL_HEIGHT, "Energy");

        foreach (float height in new[] { 1.2f, LEVEL_HEIGHT * 0.5f, LEVEL_HEIGHT - 1.2f })
        {
            AddCylinder(unit, new Vector3(0f, height, 0f), Vector3.up, 2.6f, 0.4f, "DoorFrame");
        }

        foreach (float x in new[] { -2.2f, 2.2f })
        {
            foreach (float z in new[] { -2.2f, 2.2f })
            {
                AddCylinder(unit, new Vector3(x, LEVEL_HEIGHT * 0.5f, z), Vector3.up, 0.18f, LEVEL_HEIGHT, "Pipe");
            }
        }

        StageLookSetupMenu.MakeExplodable(unit.gameObject);
    }

    private static void BuildPosts(Transform reactor, int level, float bottom)
    {
        foreach (float x in new[] { -POST_OFFSET, POST_OFFSET })
        {
            foreach (float z in new[] { -POST_OFFSET, POST_OFFSET })
            {
                Transform unit = CreateUnit(reactor, $"Reactor_Post_{level + 1}", new Vector3(x, bottom, z));
                AddBox(unit, new Vector3(0f, LEVEL_HEIGHT * 0.5f, 0f), new Vector3(POST_SIZE, LEVEL_HEIGHT, POST_SIZE), "Wall");
                StageLookSetupMenu.MakeExplodable(unit.gameObject);
            }
        }
    }

    /// <summary>1段ぶんの装甲板。4面に2枚ずつ。向きは 90 度きざみ (当たり判定の計算がその前提のため)。</summary>
    private static void BuildPanels(Transform reactor, int level, float bottom)
    {
        for (int side = 0; side < 4; side++)
        {
            Quaternion rotation = Quaternion.Euler(0f, 90f * side, 0f);

            foreach (float along in new[] { -PANEL_WIDTH * 0.5f - 0.03f, PANEL_WIDTH * 0.5f + 0.03f })
            {
                Vector3 position = rotation * new Vector3(along, 0f, POST_OFFSET) + Vector3.up * (bottom + LEVEL_HEIGHT * 0.5f);
                Transform unit = CreateUnit(reactor, $"Reactor_Panel_{level + 1}", position);
                unit.localRotation = rotation;
                AddBox(unit, Vector3.zero, new Vector3(PANEL_WIDTH, PANEL_HEIGHT, PANEL_THICKNESS), "WallBreakable");
                AddBox(unit, new Vector3(0f, 0f, 0.2f), new Vector3(PANEL_WIDTH - 0.9f, PANEL_HEIGHT - 0.9f, 0.1f), "WallBreakable");
                AddBox(unit, new Vector3(0f, -PANEL_HEIGHT * 0.5f + 0.25f, 0.2f), new Vector3(PANEL_WIDTH - 0.3f, 0.18f, 0.08f), "Door");
                StageLookSetupMenu.MakeDecorationBreakable(unit.gameObject);
            }
        }
    }

    /// <summary>動力炉の左右に立つ冷却タンクと、炉へつながる管。</summary>
    private static void BuildTank(Transform reactor, float x, float z)
    {
        Transform unit = CreateUnit(reactor, "Reactor_Tank", new Vector3(x, 0f, z));
        AddCylinder(unit, new Vector3(0f, 2.4f, 0f), Vector3.up, 1f, 4.4f, "Pipe");
        AddCylinder(unit, new Vector3(0f, 0.2f, 0f), Vector3.up, 1.2f, 0.4f, "PipeJoint");
        AddCylinder(unit, new Vector3(0f, 4.6f, 0f), Vector3.up, 1.1f, 0.3f, "PipeJoint");
        AddCylinder(unit, new Vector3(0f, 2.4f, 0f), Vector3.up, 1.04f, 0.5f, "Energy");
        AddCylinder(unit, new Vector3(-Mathf.Sign(x) * 0.6f, 5f, 0f), Vector3.right, 0.25f, 1.6f, "Pipe");
        StageLookSetupMenu.MakeDecorationBreakable(unit.gameObject);
    }

    // ------------------------------------------
    // Helpers
    // ------------------------------------------

    private static Transform CreateUnit(Transform parent, string name, Vector3 position)
    {
        Transform unit = new GameObject(name).transform;
        unit.SetParent(parent, false);
        unit.localPosition = position;
        return unit;
    }

    private static void AddBox(Transform unit, Vector3 center, Vector3 size, string material)
    {
        Transform box = AddPrimitive(unit, PrimitiveType.Cube, material);
        box.localPosition = center;
        box.localScale = size;
    }

    private static void AddCylinder(Transform unit, Vector3 center, Vector3 axis, float radius, float length, string material)
    {
        Transform cylinder = AddPrimitive(unit, PrimitiveType.Cylinder, material);
        cylinder.localPosition = center;
        cylinder.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
        cylinder.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
    }

    private static Transform AddPrimitive(Transform unit, PrimitiveType type, string material)
    {
        GameObject primitive = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(primitive.GetComponent<Collider>());
        primitive.name = $"{type}_{material}";
        primitive.transform.SetParent(unit, false);
        primitive.GetComponent<MeshRenderer>().sharedMaterial =
            AssetDatabase.LoadAssetAtPath<Material>($"{FACTORY_FOLDER}/M_Factory_{material}.mat");
        return primitive.transform;
    }
}
