using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 逃げるときに時間で煽る罠のプレハブを作るエディタ拡張。シーンやマップ (P_Map_Ship) は触らない。
/// ・P_Gimmick_EmergencyBulkhead: 爆弾を置くとカウントダウン → 天井側から隔壁が降りて道をふさぐ
/// ・P_Gimmick_Lockdown: 逃げるフェーズに範囲へ入ると、まわり4方向に壁がせり上がって閉じ込める
/// どちらの壁も HardWall で、グレネード3回で砕ける。調整値 (SO_HardWallData など) が既にあれば作り直さない。
/// プレハブは毎回作り直すので、プレハブを手で直した場合は、もう一度実行すると上書きされることに注意。
/// Unity を閉じた状態なら、バッチモードで RunBatch を呼べば同じことをする。
/// </summary>
public static class EscapeTrapSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string DIALOG_TITLE = "Escape Trap Prefabs";

    private const string PREFAB_FOLDER = "Assets/_Project/Prefabs/Gimmicks";
    private const string BULKHEAD_PREFAB_PATH = PREFAB_FOLDER + "/P_Gimmick_EmergencyBulkhead.prefab";
    private const string LOCKDOWN_PREFAB_PATH = PREFAB_FOLDER + "/P_Gimmick_Lockdown.prefab";

    private const string DATA_FOLDER = "Assets/_Project/ScriptableObjects";
    private const string HARD_WALL_DATA_PATH = DATA_FOLDER + "/SO_HardWallData.asset";
    private const string BULKHEAD_DATA_PATH = DATA_FOLDER + "/SO_EmergencyBulkheadData.asset";
    private const string LOCKDOWN_DATA_PATH = DATA_FOLDER + "/SO_LockdownData.asset";
    private const string WALL_DEBRIS_DATA_PATH = DATA_FOLDER + "/SO_WallDebrisData.asset";

    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/Gimmicks";
    private const string WALL_MATERIAL_PATH = MATERIAL_FOLDER + "/M_Gimmick_HardWall.mat";

    private const string DESTRUCTIBLE_LAYER_NAME = "DestructibleObject";

    /// <summary>隔壁の大きさ (幅・高さ・厚さ, m)。置いたあとで拡大縮小して通路に合わせる。</summary>
    private static readonly Vector3 BulkheadSize = new Vector3(6f, 4f, 0.6f);

    /// <summary>閉じ込める範囲の大きさ (m)。置いたあとで BoxCollider を変えて「Fit Walls To Zone」を使う。</summary>
    private static readonly Vector3 LockdownZoneSize = new Vector3(8f, 4f, 8f);

    private const float LOCKDOWN_WALL_THICKNESS = 0.5f;
    private const float OPEN_DEPTH_MARGIN = 0.2f;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// バッチモード用。
    /// 例: Unity.exe -batchmode -quit -projectPath . -executeMethod EscapeTrapSetupMenu.RunBatch -logFile Logs/EscapeTrap.log
    /// </summary>
    public static void RunBatch()
    {
        StringBuilder report = new StringBuilder();
        Setup(report);
        Debug.Log($"[{nameof(EscapeTrapSetupMenu)}] 完了\n{report}");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>メニューは外した (一度きりの作業で実行済み・押すと作り直してしまう等のため)。必要なら [MenuItem("Bomb/Setup/Gimmicks/Create Escape Trap Prefabs")] を戻す。</summary>
    private static void SetupFromMenu()
    {
        StringBuilder report = new StringBuilder();
        Setup(report);
        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), "OK");
    }

    private static void Setup(StringBuilder report)
    {
        EnsureFolder(PREFAB_FOLDER);
        EnsureFolder(MATERIAL_FOLDER);

        HardWallData hardWallData = GetOrCreateData<HardWallData>(HARD_WALL_DATA_PATH, report);
        EmergencyBulkheadData bulkheadData = GetOrCreateData<EmergencyBulkheadData>(BULKHEAD_DATA_PATH, report);
        LockdownData lockdownData = GetOrCreateData<LockdownData>(LOCKDOWN_DATA_PATH, report);
        WallDebrisData wallDebrisData = AssetDatabase.LoadAssetAtPath<WallDebrisData>(WALL_DEBRIS_DATA_PATH);
        Material wallMaterial = GetOrCreateWallMaterial(report);

        if (wallDebrisData == null)
        {
            report.AppendLine($"・{WALL_DEBRIS_DATA_PATH} が無いので、壁は破片を出さずに消える。");
        }

        CreateBulkheadPrefab(hardWallData, bulkheadData, wallDebrisData, wallMaterial);
        report.AppendLine($"・{BULKHEAD_PREFAB_PATH} を作った。");

        CreateLockdownPrefab(hardWallData, lockdownData, wallDebrisData, wallMaterial);
        report.AppendLine($"・{LOCKDOWN_PREFAB_PATH} を作った。");

        AssetDatabase.SaveAssets();
        report.AppendLine("・シーンとマップは触っていない。Sc_Ship の Gameplay の下などにドラッグして置く。");
    }

    /// <summary>緊急隔壁: 天井側に隠れた隔壁 1 枚 + カウントダウンの文字 + 警告灯。</summary>
    private static void CreateBulkheadPrefab(HardWallData hardWallData, EmergencyBulkheadData bulkheadData, WallDebrisData debrisData, Material material)
    {
        GameObject root = new GameObject("P_Gimmick_EmergencyBulkhead");

        try
        {
            // 隔壁の下端が置いた位置 (床) に来るようにする。開いているときは高さ分だけ上 (天井側) に隠す。
            HardWall wall = CreateHardWall(root.transform, "Bulkhead", hardWallData, debrisData, material);
            wall.transform.localPosition = new Vector3(0f, BulkheadSize.y * 0.5f, 0f);
            wall.transform.localScale = BulkheadSize;
            SetOpenOffset(wall, Vector3.up * (BulkheadSize.y + OPEN_DEPTH_MARGIN));

            TMP_Text countdown = CreateCountdownText(root.transform, new Vector3(0f, BulkheadSize.y + 0.8f, 0f));
            Light alarm = CreateAlarmLight(root.transform, new Vector3(0f, BulkheadSize.y + 0.3f, 0f));

            EmergencyBulkhead bulkhead = root.AddComponent<EmergencyBulkhead>();
            SerializedObject serialized = new SerializedObject(bulkhead);
            serialized.FindProperty("_data").objectReferenceValue = bulkheadData;
            SetArray(serialized.FindProperty("_walls"), wall);
            serialized.FindProperty("_countdownText").objectReferenceValue = countdown;
            serialized.FindProperty("_alarmLight").objectReferenceValue = alarm;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, BULKHEAD_PREFAB_PATH);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    /// <summary>閉じ込め: 範囲 (トリガー) + まわり 4 枚の壁 (床下に隠す) + 警告灯。</summary>
    private static void CreateLockdownPrefab(HardWallData hardWallData, LockdownData lockdownData, WallDebrisData debrisData, Material material)
    {
        GameObject root = new GameObject("P_Gimmick_Lockdown");

        try
        {
            // 範囲の下端が置いた位置 (床) に来るようにする。
            BoxCollider zone = root.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.size = LockdownZoneSize;
            zone.center = new Vector3(0f, LockdownZoneSize.y * 0.5f, 0f);

            // Rigidbody は付けない。付けると子の壁がその Rigidbody の一部になり、メインターゲットの爆発で罠ごと飛んでしまう。
            // CharacterController のプレイヤーは、Rigidbody が無いトリガーでも OnTriggerEnter が届く。

            string[] names = { "Wall_Front", "Wall_Back", "Wall_Left", "Wall_Right" };
            HardWall[] walls = new HardWall[names.Length];

            for (int i = 0; i < names.Length; i++)
            {
                walls[i] = CreateHardWall(root.transform, names[i], hardWallData, debrisData, material);
            }

            Light alarm = CreateAlarmLight(root.transform, new Vector3(0f, LockdownZoneSize.y + 0.5f, 0f));
            alarm.range = Mathf.Max(LockdownZoneSize.x, LockdownZoneSize.z) * 1.5f;

            LockdownZone lockdown = root.AddComponent<LockdownZone>();
            SerializedObject serialized = new SerializedObject(lockdown);
            serialized.FindProperty("_data").objectReferenceValue = lockdownData;
            SetArray(serialized.FindProperty("_walls"), walls);
            serialized.FindProperty("_alarmLight").objectReferenceValue = alarm;
            serialized.FindProperty("_wallThickness").floatValue = LOCKDOWN_WALL_THICKNESS;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // 壁を範囲のふちへ並べ、開いた位置 (床下) も合わせる。
            InvokeContextMenu(lockdown, "FitWallsToZone");

            PrefabUtility.SaveAsPrefabAsset(root, LOCKDOWN_PREFAB_PATH);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    /// <summary>
    /// 硬い壁を 1 枚作る。大きさは自分の Scale で決め、当たり判定は 1×1×1 の箱、見た目は子の Cube。
    /// 破片は WallDebrisSpawner で出し、ばらまく範囲は自分の箱にする。
    /// </summary>
    private static HardWall CreateHardWall(Transform parent, string name, HardWallData data, WallDebrisData debrisData, Material material)
    {
        GameObject wallObject = new GameObject(name);
        wallObject.layer = LayerMask.NameToLayer(DESTRUCTIBLE_LAYER_NAME);
        wallObject.transform.SetParent(parent, false);

        BoxCollider box = wallObject.AddComponent<BoxCollider>();
        box.size = Vector3.one;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Visual";
        visual.layer = wallObject.layer;
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.transform.SetParent(wallObject.transform, false);
        visual.GetComponent<MeshRenderer>().sharedMaterial = material;

        WallDebrisSpawner spawner = null;

        if (debrisData != null)
        {
            spawner = wallObject.AddComponent<WallDebrisSpawner>();
            SerializedObject serializedSpawner = new SerializedObject(spawner);
            serializedSpawner.FindProperty("_data").objectReferenceValue = debrisData;
            serializedSpawner.FindProperty("_volume").objectReferenceValue = box;
            serializedSpawner.ApplyModifiedPropertiesWithoutUndo();
        }

        HardWall wall = wallObject.AddComponent<HardWall>();
        SerializedObject serializedWall = new SerializedObject(wall);
        serializedWall.FindProperty("_data").objectReferenceValue = data;
        serializedWall.FindProperty("_visual").objectReferenceValue = visual.transform;
        serializedWall.FindProperty("_debrisSpawner").objectReferenceValue = spawner;
        serializedWall.ApplyModifiedPropertiesWithoutUndo();

        return wall;
    }

    /// <summary>隔壁の上に浮かぶカウントダウンの文字 (3D)。最初は隠しておく。</summary>
    private static TMP_Text CreateCountdownText(Transform parent, Vector3 localPosition)
    {
        GameObject textObject = new GameObject("CountdownText");
        textObject.transform.SetParent(parent, false);
        textObject.transform.localPosition = localPosition;

        TextMeshPro text = textObject.AddComponent<TextMeshPro>();
        text.text = "CLOSING\n5";
        text.fontSize = 6f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 0.25f, 0.15f);
        text.rectTransform.sizeDelta = new Vector2(6f, 2.5f);

        textObject.SetActive(false);
        return text;
    }

    /// <summary>明滅する赤い警告灯。最初は消しておく。</summary>
    private static Light CreateAlarmLight(Transform parent, Vector3 localPosition)
    {
        GameObject lightObject = new GameObject("AlarmLight");
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.localPosition = localPosition;

        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.1f, 0.05f);
        light.range = 10f;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        light.enabled = false;
        return light;
    }

    /// <summary>硬い壁のマテリアル。当たったときに光らせるので、発光をオンにしておく。</summary>
    private static Material GetOrCreateWallMaterial(StringBuilder report)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(WALL_MATERIAL_PATH);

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
        material.SetColor("_BaseColor", new Color(0.35f, 0.38f, 0.42f));
        material.SetFloat("_Metallic", 0.8f);
        material.SetFloat("_Smoothness", 0.55f);
        material.SetColor("_EmissionColor", Color.black);
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        AssetDatabase.CreateAsset(material, WALL_MATERIAL_PATH);
        report.AppendLine($"・{WALL_MATERIAL_PATH} を作った。");
        return material;
    }

    private static T GetOrCreateData<T>(string path, StringBuilder report) where T : ScriptableObject
    {
        T data = AssetDatabase.LoadAssetAtPath<T>(path);

        if (data != null)
        {
            return data;
        }

        data = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(data, path);
        report.AppendLine($"・{path} を作った。");
        return data;
    }

    private static void SetOpenOffset(HardWall wall, Vector3 offset)
    {
        SerializedObject serialized = new SerializedObject(wall);
        serialized.FindProperty("_openOffset").vector3Value = offset;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(SerializedProperty property, params Object[] values)
    {
        property.arraySize = values.Length;

        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    /// <summary>[ContextMenu] の private メソッドを呼ぶ (Inspector の右クリックメニューと同じ処理を使い回す)。</summary>
    private static void InvokeContextMenu(Object target, string methodName)
    {
        System.Reflection.MethodInfo method = target.GetType().GetMethod(
            methodName,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

        method?.Invoke(target, null);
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
}
