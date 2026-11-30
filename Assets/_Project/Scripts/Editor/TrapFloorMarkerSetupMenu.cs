using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 罠のプレハブ (P_Gimmick_Lockdown / P_Gimmick_EmergencyBulkhead) に、罠があることが分かる床の目印を足すエディタ拡張。
/// ・閉じ込め: 範囲の真ん中にスイッチの板、範囲のふち (壁のすぐ内側) に黄黒のしま模様の線
/// ・緊急隔壁: 隔壁が降りてくる線の真下に、黄黒のしま模様の帯
/// 今あるプレハブに子を足すだけなので (作り直さないので)、シーンに置いた罠にもそのまま反映され、シーンで変えた所も残る。
/// 目印の大きさは、罠の範囲や隔壁の幅に合わせて、ゲーム開始時に自動で並べ直される。
/// もう目印が付いていれば何もしないので、何度実行しても同じ結果になる。
/// Unity を閉じた状態なら、バッチモードで RunBatch を呼べば同じことをする。
/// </summary>
public static class TrapFloorMarkerSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/Setup/Gimmicks/Add Trap Floor Markers";
    private const string DIALOG_TITLE = "Trap Floor Markers";

    private const string LOCKDOWN_PREFAB_PATH = "Assets/_Project/Prefabs/Gimmicks/P_Gimmick_Lockdown.prefab";
    private const string BULKHEAD_PREFAB_PATH = "Assets/_Project/Prefabs/Gimmicks/P_Gimmick_EmergencyBulkhead.prefab";

    private const string MARKER_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_TrapFloorMarkerData.asset";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/Gimmicks";
    private const string PAD_MATERIAL_PATH = MATERIAL_FOLDER + "/M_Gimmick_TrapMarker.mat";
    private const string STRIPE_MATERIAL_PATH = MATERIAL_FOLDER + "/M_Gimmick_HazardStripe.mat";
    private const string TEXTURE_FOLDER = "Assets/_Project/Textures/Gimmicks";
    private const string STRIPE_TEXTURE_PATH = TEXTURE_FOLDER + "/T_Gimmick_HazardStripe.asset";

    private const string MARKER_OBJECT_NAME = "FloorMarker";

    /// <summary>しま模様のテクスチャの大きさ (px)。</summary>
    private const int STRIPE_TEXTURE_SIZE = 64;

    /// <summary>スイッチの板の直径と厚さ (m)。</summary>
    private const float PAD_DIAMETER = 2.4f;
    private const float PAD_THICKNESS = 0.03f;

    private static readonly Color StripeYellow = new Color(1f, 0.8f, 0.1f);
    private static readonly Color StripeBlack = new Color(0.05f, 0.05f, 0.05f);

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// バッチモード用。
    /// 例: Unity.exe -batchmode -quit -projectPath . -executeMethod TrapFloorMarkerSetupMenu.RunBatch -logFile Logs/TrapFloorMarker.log
    /// </summary>
    public static void RunBatch()
    {
        StringBuilder report = new StringBuilder();
        Setup(report);
        Debug.Log($"[{nameof(TrapFloorMarkerSetupMenu)}] 完了\n{report}");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    private static void SetupFromMenu()
    {
        StringBuilder report = new StringBuilder();
        Setup(report);
        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), "OK");
    }

    private static void Setup(StringBuilder report)
    {
        EnsureFolder(MATERIAL_FOLDER);
        EnsureFolder(TEXTURE_FOLDER);

        TrapFloorMarkerData data = GetOrCreateData(report);
        Texture2D stripeTexture = GetOrCreateStripeTexture(report);
        Material padMaterial = GetOrCreateMaterial(PAD_MATERIAL_PATH, null, report);
        Material stripeMaterial = GetOrCreateMaterial(STRIPE_MATERIAL_PATH, stripeTexture, report);

        AddToLockdown(data, padMaterial, stripeMaterial, report);
        AddToBulkhead(data, stripeMaterial, report);

        AssetDatabase.SaveAssets();
    }

    /// <summary>閉じ込めのプレハブに、スイッチの板と、ふちのしま模様の線 4 本を足す。</summary>
    private static void AddToLockdown(TrapFloorMarkerData data, Material padMaterial, Material stripeMaterial, StringBuilder report)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(LOCKDOWN_PREFAB_PATH) == null)
        {
            report.AppendLine($"・{LOCKDOWN_PREFAB_PATH} が無い。先に Create Escape Trap Prefabs を実行する。");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(LOCKDOWN_PREFAB_PATH);

        try
        {
            if (root.GetComponentInChildren<TrapFloorMarker>(true) != null)
            {
                report.AppendLine("・閉じ込めには、もう床の目印が付いている。");
                return;
            }

            TrapFloorMarker marker = CreateMarkerRoot(root.transform, data);

            GameObject pad = CreatePart(PrimitiveType.Cylinder, "SwitchPad", marker.transform, padMaterial);
            // Cylinder は高さ 2 なので、厚さの半分を Y の大きさにする。
            pad.transform.localScale = new Vector3(PAD_DIAMETER, PAD_THICKNESS * 0.5f, PAD_DIAMETER);

            string[] edgeNames = { "Edge_Front", "Edge_Back", "Edge_Left", "Edge_Right" };
            Renderer[] edges = new Renderer[edgeNames.Length];

            for (int i = 0; i < edgeNames.Length; i++)
            {
                edges[i] = CreatePart(PrimitiveType.Cube, edgeNames[i], marker.transform, stripeMaterial).GetComponent<Renderer>();
            }

            LockdownZone lockdown = root.GetComponent<LockdownZone>();
            SerializedObject serialized = new SerializedObject(lockdown);
            serialized.FindProperty("_floorMarker").objectReferenceValue = marker;
            serialized.FindProperty("_floorPad").objectReferenceValue = pad.transform;

            SerializedProperty edgesProperty = serialized.FindProperty("_floorEdges");
            edgesProperty.arraySize = edges.Length;

            for (int i = 0; i < edges.Length; i++)
            {
                edgesProperty.GetArrayElementAtIndex(i).objectReferenceValue = edges[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();

            // プレハブの範囲に合わせて並べておく (シーンでは、ゲーム開始時にその罠の範囲に合わせて並べ直す)。
            InvokePrivate(lockdown, "LayoutFloorMarker");

            PrefabUtility.SaveAsPrefabAsset(root, LOCKDOWN_PREFAB_PATH);
            report.AppendLine("・閉じ込めに、真ん中のスイッチの板と、ふちのしま模様の線を足した。");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>緊急隔壁のプレハブに、隔壁の真下のしま模様の帯を足す。</summary>
    private static void AddToBulkhead(TrapFloorMarkerData data, Material stripeMaterial, StringBuilder report)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BULKHEAD_PREFAB_PATH) == null)
        {
            report.AppendLine($"・{BULKHEAD_PREFAB_PATH} が無い。先に Create Escape Trap Prefabs を実行する。");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(BULKHEAD_PREFAB_PATH);

        try
        {
            if (root.GetComponentInChildren<TrapFloorMarker>(true) != null)
            {
                report.AppendLine("・緊急隔壁には、もう床の目印が付いている。");
                return;
            }

            TrapFloorMarker marker = CreateMarkerRoot(root.transform, data);
            Renderer stripe = CreatePart(PrimitiveType.Cube, "HazardStripe", marker.transform, stripeMaterial).GetComponent<Renderer>();

            EmergencyBulkhead bulkhead = root.GetComponent<EmergencyBulkhead>();
            SerializedObject serialized = new SerializedObject(bulkhead);
            serialized.FindProperty("_floorMarker").objectReferenceValue = marker;
            serialized.FindProperty("_floorStripe").objectReferenceValue = stripe;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            InvokePrivate(bulkhead, "LayoutFloorStripe");

            PrefabUtility.SaveAsPrefabAsset(root, BULKHEAD_PREFAB_PATH);
            report.AppendLine("・緊急隔壁に、隔壁の真下のしま模様の帯を足した。");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>目印をまとめる子 (TrapFloorMarker 付き) を作る。</summary>
    private static TrapFloorMarker CreateMarkerRoot(Transform parent, TrapFloorMarkerData data)
    {
        GameObject markerObject = new GameObject(MARKER_OBJECT_NAME);
        markerObject.transform.SetParent(parent, false);

        TrapFloorMarker marker = markerObject.AddComponent<TrapFloorMarker>();
        SerializedObject serialized = new SerializedObject(marker);
        serialized.FindProperty("_data").objectReferenceValue = data;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return marker;
    }

    /// <summary>目印の部品を 1 つ作る。上を歩いたりグレネードが跳ねたりしないよう、当たり判定は消す。影も落とさない。</summary>
    private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);

        MeshRenderer renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return part;
    }

    private static TrapFloorMarkerData GetOrCreateData(StringBuilder report)
    {
        TrapFloorMarkerData data = AssetDatabase.LoadAssetAtPath<TrapFloorMarkerData>(MARKER_DATA_PATH);

        if (data != null)
        {
            return data;
        }

        data = ScriptableObject.CreateInstance<TrapFloorMarkerData>();
        AssetDatabase.CreateAsset(data, MARKER_DATA_PATH);
        report.AppendLine($"・{MARKER_DATA_PATH} を作った。");
        return data;
    }

    /// <summary>黄色と黒の斜めのしま模様のテクスチャを作る。横に繰り返して使う。</summary>
    private static Texture2D GetOrCreateStripeTexture(StringBuilder report)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(STRIPE_TEXTURE_PATH);

        if (texture != null)
        {
            return texture;
        }

        texture = new Texture2D(STRIPE_TEXTURE_SIZE, STRIPE_TEXTURE_SIZE, TextureFormat.RGBA32, true);
        texture.name = "T_Gimmick_HazardStripe";
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < STRIPE_TEXTURE_SIZE; y++)
        {
            for (int x = 0; x < STRIPE_TEXTURE_SIZE; x++)
            {
                // 1 枚の中に、黄と黒が 1 本ずつ斜めに入る (横に並べるとつながる)。
                bool isYellow = ((x + y) % STRIPE_TEXTURE_SIZE) < STRIPE_TEXTURE_SIZE / 2;
                texture.SetPixel(x, y, isYellow ? StripeYellow : StripeBlack);
            }
        }

        texture.Apply(true);
        AssetDatabase.CreateAsset(texture, STRIPE_TEXTURE_PATH);
        report.AppendLine($"・{STRIPE_TEXTURE_PATH} を作った。");
        return texture;
    }

    /// <summary>光る目印のマテリアル。色と光の強さは TrapFloorMarker が変えるので、白にしておく。</summary>
    private static Material GetOrCreateMaterial(string path, Texture2D texture, StringBuilder report)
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
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Metallic", 0.2f);
        material.SetFloat("_Smoothness", 0.6f);
        material.SetColor("_EmissionColor", Color.white);
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        if (texture != null)
        {
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_EmissionMap", texture);
        }

        AssetDatabase.CreateAsset(material, path);
        report.AppendLine($"・{path} を作った。");
        return material;
    }

    private static void InvokePrivate(Object target, string methodName)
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
