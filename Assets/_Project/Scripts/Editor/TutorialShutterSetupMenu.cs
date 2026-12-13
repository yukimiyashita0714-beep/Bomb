using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// チュートリアルマップ (P_Map_Tutorial) の「③一直線の通路」の入口と出口に、爆弾で壊せるシャッター (P_Shutter) を置くエディタ拡張。
/// 図案の茶色い扉の場所にあたる。どちらの穴も幅約12mなので、4m幅のシャッターを3枚ずつ横に並べる。
/// 穴の下の段 (高さ0〜4m) にある壊せる壁を消して、そこにシャッターを置く。
/// 上の段の壁は、壊せる部品 (DestructibleBlock など) を外して Walls_Exterior へ移し、壊れない壁にする。
/// シャッターはチュートリアル用の調整値 (SO_ShutterData_Tutorial, 2回で壊れる) を使う。本番マップの SO_ShutterData には触らない。
/// 何度押しても同じ結果になる (前に置いたシャッターは消して置き直す)。
/// </summary>
public static class TutorialShutterSetupMenu
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/Tutorial/Place Shutters";
    private const string DIALOG_TITLE = "Tutorial Shutters";

    private const string MAP_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Tutorial.prefab";
    private const string SHUTTER_PREFAB_PATH = "Assets/_Project/Prefabs/Gimmicks/P_Shutter.prefab";

    private const string BASE_SHUTTER_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_ShutterData.asset";
    private const string TUTORIAL_SHUTTER_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_ShutterData_Tutorial.asset";

    /// <summary>チュートリアルのシャッターが壊れるまでの回数。</summary>
    private const int TUTORIAL_HITS_TO_BREAK = 2;

    private const string BREAKABLE_GROUP_NAME = "Walls_Breakable";
    private const string EXTERIOR_GROUP_NAME = "Walls_Exterior";
    private const string SHUTTER_GROUP_NAME = "Shutters";

    /// <summary>穴の壁の z 位置 (通路の入口・出口)。</summary>
    private static readonly float[] OpeningWallZ = { 71.8f, 107.8f };

    /// <summary>穴の左右の端 (x, m)。壊せる壁3枚ぶん。</summary>
    private const float OPENING_MIN_X = 34.04f;
    private const float OPENING_MAX_X = 46.6f;

    private const int SHUTTER_COUNT = 3;

    /// <summary>P_Shutter 1枚の幅 (m)。BoxCollider の大きさと同じ。</summary>
    private const float SHUTTER_WIDTH = 4f;

    /// <summary>P_Shutter の見た目と当たり判定は、プレハブの原点から z に -2.25m ずれた所にある。そのぶん原点を奥へずらす。</summary>
    private const float SHUTTER_PLANE_OFFSET_Z = -2.25f;

    /// <summary>消す壊せる壁を探す範囲。</summary>
    private const float WALL_SEARCH_Z_RANGE = 0.5f;
    private const float WALL_SEARCH_MIN_X = 35f;
    private const float WALL_SEARCH_MAX_X = 48f;
    private const float LOWER_TIER_MAX_Y = 2f;
    private const float UPPER_TIER_MAX_Y = 6f;

    /// <summary>落とすシャッターが、開いているとき (落ちる前) にいる高さ (閉まった位置からのずれ, m)。</summary>
    private const float DROP_HEIGHT = 4.5f;

    /// <summary>シャッターを落とす当たり判定の大きさ (y, z を使う。x は穴の幅) と、穴からどれだけ離して置くか (m)。</summary>
    private static readonly Vector3 DropTriggerSize = new Vector3(0f, 4f, 5f);
    private const float DROP_TRIGGER_GAP = 2f;

    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    public static void PlaceShutters()
    {
        GameObject shutterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SHUTTER_PREFAB_PATH);

        if (shutterPrefab == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"{SHUTTER_PREFAB_PATH} が見つかりません。", "OK");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(MAP_PREFAB_PATH);

        if (root == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"{MAP_PREFAB_PATH} が開けません。", "OK");
            return;
        }

        StringBuilder report = new StringBuilder();
        HardWallData tutorialData = GetOrCreateTutorialData(report);

        try
        {
            int removedCount = RemoveLowerBreakableWalls(root.transform, report);
            int fixedCount = MakeUpperWallsUnbreakable(root.transform, report);
            int placedCount = CreateShutters(root.transform, shutterPrefab, tutorialData);

            PrefabUtility.SaveAsPrefabAsset(root, MAP_PREFAB_PATH);

            report.Insert(0, $"壊せる壁を {removedCount} 枚消し、上の段の壁 {fixedCount} 枚を壊れない壁にして、シャッターを {placedCount} 枚置きました。\n\n");
            Debug.Log($"[{nameof(TutorialShutterSetupMenu)}] {report}");
            EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), "OK");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>チュートリアル用の調整値を用意する。無ければ SO_ShutterData を複製して作る。あれば壊れる回数だけ合わせる。</summary>
    private static HardWallData GetOrCreateTutorialData(StringBuilder report)
    {
        HardWallData data = AssetDatabase.LoadAssetAtPath<HardWallData>(TUTORIAL_SHUTTER_DATA_PATH);

        if (data == null)
        {
            if (!AssetDatabase.CopyAsset(BASE_SHUTTER_DATA_PATH, TUTORIAL_SHUTTER_DATA_PATH))
            {
                report.AppendLine($"{BASE_SHUTTER_DATA_PATH} を複製できなかったので、シャッターは元の調整値のままです。");
                return null;
            }

            data = AssetDatabase.LoadAssetAtPath<HardWallData>(TUTORIAL_SHUTTER_DATA_PATH);
            report.AppendLine($"{TUTORIAL_SHUTTER_DATA_PATH} を作りました。");
        }

        SerializedObject serializedData = new SerializedObject(data);
        serializedData.FindProperty("_hitsToBreak").intValue = TUTORIAL_HITS_TO_BREAK;
        serializedData.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        return data;
    }

    /// <summary>Walls_Breakable の中から、穴の壁の位置にある指定の段の壁を集める。</summary>
    private static List<Transform> FindOpeningWalls(Transform root, float minY, float maxY)
    {
        List<Transform> walls = new List<Transform>();
        Transform group = root.Find(BREAKABLE_GROUP_NAME);

        if (group == null)
        {
            return walls;
        }

        foreach (Transform child in group)
        {
            Vector3 position = child.position;

            if (position.y < minY || position.y > maxY || position.x < WALL_SEARCH_MIN_X || position.x > WALL_SEARCH_MAX_X)
            {
                continue;
            }

            foreach (float wallZ in OpeningWallZ)
            {
                if (Mathf.Abs(position.z - wallZ) <= WALL_SEARCH_Z_RANGE)
                {
                    walls.Add(child);
                    break;
                }
            }
        }

        return walls;
    }

    /// <summary>穴の下の段にある壊せる壁を消す。2回目以降はもう無いので 0 枚になる。</summary>
    private static int RemoveLowerBreakableWalls(Transform root, StringBuilder report)
    {
        List<Transform> targets = FindOpeningWalls(root, float.MinValue, LOWER_TIER_MAX_Y);

        foreach (Transform target in targets)
        {
            report.AppendLine($"消した壁: {target.name} ({target.position.x:F1}, {target.position.y:F1}, {target.position.z:F1})");
            Object.DestroyImmediate(target.gameObject);
        }

        return targets.Count;
    }

    /// <summary>
    /// シャッターの上の段の壁から壊せる部品を外し、Walls_Exterior へ移して壊れない壁にする。
    /// レイヤーも Walls_Exterior の壁と同じにする。2回目以降はもう無いので 0 枚になる。
    /// </summary>
    private static int MakeUpperWallsUnbreakable(Transform root, StringBuilder report)
    {
        Transform exteriorGroup = root.Find(EXTERIOR_GROUP_NAME);

        if (exteriorGroup == null)
        {
            report.AppendLine($"{EXTERIOR_GROUP_NAME} が見つからないので、上の段の壁は壊せるままです。");
            return 0;
        }

        int exteriorLayer = exteriorGroup.childCount > 0 ? exteriorGroup.GetChild(0).gameObject.layer : 0;
        List<Transform> targets = FindOpeningWalls(root, LOWER_TIER_MAX_Y, UPPER_TIER_MAX_Y);

        foreach (Transform target in targets)
        {
            RemoveComponents<DestructibleBlock>(target);
            RemoveComponents<WallDebrisSpawner>(target);
            RemoveComponents<WallCrackDecal>(target);
            SetLayerRecursively(target, exteriorLayer);
            target.SetParent(exteriorGroup, true);
            report.AppendLine($"壊れない壁にした: {target.name} ({target.position.x:F1}, {target.position.y:F1}, {target.position.z:F1})");
        }

        return targets.Count;
    }

    private static void RemoveComponents<T>(Transform target) where T : Component
    {
        foreach (T component in target.GetComponentsInChildren<T>(true))
        {
            Object.DestroyImmediate(component);
        }
    }

    private static void SetLayerRecursively(Transform target, int layer)
    {
        target.gameObject.layer = layer;

        foreach (Transform child in target)
        {
            SetLayerRecursively(child, layer);
        }
    }

    /// <summary>
    /// 前に置いたシャッターを消してから、穴ごとに3枚ずつ並べて置く。
    /// あわせて、逃げるフェーズに上から落とすシャッター (同じ場所に3枚) と、それを落とす当たり判定を作る。
    /// </summary>
    private static int CreateShutters(Transform root, GameObject shutterPrefab, HardWallData tutorialData)
    {
        Transform oldGroup = root.Find(SHUTTER_GROUP_NAME);

        if (oldGroup != null)
        {
            Object.DestroyImmediate(oldGroup.gameObject);
        }

        GameObject group = new GameObject(SHUTTER_GROUP_NAME);
        group.transform.SetParent(root, false);

        float openingWidth = OPENING_MAX_X - OPENING_MIN_X;
        float slotWidth = openingWidth / SHUTTER_COUNT;
        float widthScale = slotWidth / SHUTTER_WIDTH;
        int placedCount = 0;

        for (int i = 0; i < OpeningWallZ.Length; i++)
        {
            string openingName = i == 0 ? "Entrance" : "Exit";
            HardWall[] originals = new HardWall[SHUTTER_COUNT];
            HardWall[] drops = new HardWall[SHUTTER_COUNT];

            for (int j = 0; j < SHUTTER_COUNT; j++)
            {
                Vector3 position = new Vector3(OPENING_MIN_X + slotWidth * (j + 0.5f), 0f, OpeningWallZ[i] - SHUTTER_PLANE_OFFSET_Z);
                Vector3 scale = new Vector3(widthScale, 1f, 1f);

                originals[j] = InstantiateShutter(shutterPrefab, group.transform, $"P_Shutter_{openingName}_{j + 1}", position, scale, tutorialData);
                drops[j] = InstantiateShutter(shutterPrefab, group.transform, $"P_Shutter_Drop_{openingName}_{j + 1}", position, scale, tutorialData);
                SetupDropShutter(drops[j]);
                placedCount++;
            }

            CreateDropTrigger(group.transform, $"ShutterDropTrigger_{openingName}", OpeningWallZ[i], originals, drops);
        }

        return placedCount;
    }

    private static HardWall InstantiateShutter(GameObject shutterPrefab, Transform parent, string name, Vector3 localPosition, Vector3 localScale, HardWallData tutorialData)
    {
        GameObject shutter = (GameObject)PrefabUtility.InstantiatePrefab(shutterPrefab, parent);
        shutter.name = name;
        shutter.transform.localPosition = localPosition;
        shutter.transform.localRotation = Quaternion.identity;
        shutter.transform.localScale = localScale;

        HardWall wall = shutter.GetComponent<HardWall>();

        if (tutorialData != null)
        {
            SerializedObject serializedWall = new SerializedObject(wall);
            serializedWall.FindProperty("_data").objectReferenceValue = tutorialData;
            serializedWall.ApplyModifiedPropertiesWithoutUndo();
        }

        return wall;
    }

    /// <summary>
    /// 落とす用のシャッターにする。最初から閉じる部品は止め、開いているときは天井側に隠れるようにする。
    /// 2枚 (上下) が開くときの動きは使わない (どちらも閉じた位置のまま、全体が上から落ちてくる)。
    /// </summary>
    private static void SetupDropShutter(HardWall wall)
    {
        HardWallAutoClose autoClose = wall.GetComponent<HardWallAutoClose>();

        if (autoClose != null)
        {
            autoClose.enabled = false;
        }

        SerializedObject serializedWall = new SerializedObject(wall);
        serializedWall.FindProperty("_openOffset").vector3Value = new Vector3(0f, DROP_HEIGHT, 0f);
        serializedWall.ApplyModifiedPropertiesWithoutUndo();

        ShutterHalves halves = wall.GetComponent<ShutterHalves>();

        if (halves != null)
        {
            SerializedObject serializedHalves = new SerializedObject(halves);
            serializedHalves.FindProperty("_partAOpenOffset").vector3Value = Vector3.zero;
            serializedHalves.FindProperty("_partBOpenOffset").vector3Value = Vector3.zero;
            serializedHalves.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    /// <summary>穴を通り抜けた先 (EXIT 側、z の小さい側) に、シャッターを落とす当たり判定を置く。</summary>
    private static void CreateDropTrigger(Transform parent, string name, float wallZ, HardWall[] originals, HardWall[] drops)
    {
        GameObject triggerObject = new GameObject(name);
        triggerObject.transform.SetParent(parent, false);
        triggerObject.transform.localPosition = new Vector3((OPENING_MIN_X + OPENING_MAX_X) * 0.5f, DropTriggerSize.y * 0.5f, wallZ - DROP_TRIGGER_GAP - DropTriggerSize.z * 0.5f);

        BoxCollider box = triggerObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(OPENING_MAX_X - OPENING_MIN_X, DropTriggerSize.y, DropTriggerSize.z);

        ShutterDropTrigger trigger = triggerObject.AddComponent<ShutterDropTrigger>();
        SerializedObject serializedTrigger = new SerializedObject(trigger);
        SetArray(serializedTrigger.FindProperty("_dropShutters"), drops);
        SetArray(serializedTrigger.FindProperty("_originalShutters"), originals);
        serializedTrigger.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;

        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
