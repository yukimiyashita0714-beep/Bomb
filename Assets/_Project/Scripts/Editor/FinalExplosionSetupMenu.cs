using System.Collections.Generic;
using System.Linq;
using Bomb.Battle;
using Bomb.Core;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// 最後の爆発の A 案 (タメてドカン) と B 案 (次々に連鎖する) を見比べるシーンを用意するエディタ拡張。
/// Sc_tutorial を複製して Sc_tutorial_ExplosionA / B を作り、演出一式 (=== FINAL_EXPLOSION ===) を置いて Build Settings に足す。
/// もうシーンがあれば複製はせず、演出一式だけを置き直す。調整値 (SO_FinalExplosionData_A / B) も、あれば上書きしない。
/// 元の Sc_tutorial は書き換えない。
/// 今のチュートリアルには、Ship と同じ見せ方の演出を Sc_tutorial へ直接置く (Bomb/Tutorial/Setup Final Explosion)。
/// Ship 用は Sc_Ship を複製して Sc_Ship_Explosion を作る。サブターゲットが順に爆発 → タメ → 本爆発 → マップを全部壊す。
/// </summary>
public static class FinalExplosionSetupMenu
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/Tutorial/Setup Final Explosion A and B";
    private const string TUTORIAL_MENU_PATH = "Bomb/Tutorial/Setup Final Explosion";
    private const string SHIP_MENU_PATH = "Bomb/Ship/Setup Final Explosion";
    private const string DIALOG_TITLE = "Final Explosion";

    private const string SOURCE_SCENE_PATH = "Assets/_Project/Scenes/Sc_tutorial.unity";
    private const string SCENE_A_PATH = "Assets/_Project/Scenes/Sc_tutorial_ExplosionA.unity";
    private const string SCENE_B_PATH = "Assets/_Project/Scenes/Sc_tutorial_ExplosionB.unity";

    private const string SHIP_SOURCE_SCENE_PATH = "Assets/_Project/Scenes/Sc_Ship.unity";
    private const string SHIP_SCENE_PATH = "Assets/_Project/Scenes/Sc_Ship_Explosion.unity";
    private const string SHIP_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_FinalExplosionData_Ship.asset";

    private const string TUTORIAL_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_FinalExplosionData_Tutorial.asset";
    private const string DATA_A_PATH = "Assets/_Project/ScriptableObjects/SO_FinalExplosionData_A.asset";
    private const string DATA_B_PATH = "Assets/_Project/ScriptableObjects/SO_FinalExplosionData_B.asset";

    private const string VFX_PATH = "Assets/_Project/Prefabs/Vfx_FinalExplosion.prefab";
    private const string PARTICLE_MATERIAL_PATH = "Assets/_Project/Materials/M_Vfx_Explosion_Fire.mat";
    private const string SMOKE_MATERIAL_PATH = "Assets/_Project/Materials/M_Vfx_Explosion_Smoke.mat";
    private const string CHAIN_CLIP_PATH = "Assets/_Project/Audios/Sfx/Sfx_Explosion 01.wav";
    private const string MIXER_PATH = "Assets/_Project/Audios/AM_Main.mixer";
    private const string SFX_GROUP_NAME = "Sfx";

    private const string ROOT_NAME = "=== FINAL_EXPLOSION ===";
    private const string SUB_TARGET_PREFAB_PATH = "Assets/_Project/Prefabs/Ship/P_Ship_SubTarget.prefab";

    /// <summary>Ship のコピーに足すサブの名前と場所。もとのサブ (右下と左上) が無い、残り 2 つの角の部屋の真ん中。</summary>
    private static readonly (string Name, Vector2 Position)[] CornerSubTargets =
    {
        ("SubTarget_BottomLeft", new Vector2(8f, 32f)),
        ("SubTarget_TopRight", new Vector2(72f, 80f)),
    };

    /// <summary>サブと重なる敵を探す距離 (m) と、ずらす先 (サブから見た位置)。部屋の外側の隅へ寄せる。</summary>
    private const float ENEMY_OVERLAP_DISTANCE = 4f;
    private static readonly Vector3 TutorialBlastCameraPosition = new Vector3(-62f, 80f, 10f);
    private static readonly Vector3 TutorialBlastCameraLookAt = new Vector3(40f, 0f, 76f);
    private static readonly Vector3 EnemyCornerOffset = new Vector3(4.5f, 0f, 4.5f);

    /// <summary>メインのエリア。メインのある北の大部屋 (x16〜64, z88〜128) を、まわりの壁ごと囲む。</summary>
    private static readonly Vector3 MainAreaCenter = new Vector3(40f, 6f, 108f);
    private static readonly Vector3 MainAreaSize = new Vector3(49.6f, 20f, 41.6f);
    private const string ORIGINAL_CAMERA_NAME = "ExplosionCinemachineCamera";

    /// <summary>小さな爆発で飛ばすレイヤー。メインターゲットの爆発と同じ。</summary>
    private static readonly string[] ChainLayerNames = { "DestructibleObject", "OuterWall" };

    // チュートリアルの座標 (m)。メインは (40, 2, 125)、EXIT は (40, 0, 2.5)、屋根の高さは約 8m。
    private static readonly Vector3 ChargeCameraPosition = new Vector3(44.5f, 2.6f, 115.5f);
    private static readonly Vector3 ChargeCameraLookAt = new Vector3(40f, 3.2f, 125f);

    private static readonly Vector3 BlastAStartPosition = new Vector3(-10f, 26f, 92f);
    private static readonly Vector3 BlastAStartLookAt = new Vector3(40f, 14f, 124f);
    private static readonly Vector3 BlastAEndPosition = new Vector3(-34f, 48f, 64f);
    private static readonly Vector3 BlastAEndLookAt = new Vector3(40f, 12f, 108f);

    private static readonly Vector3 BlastBStartPosition = new Vector3(-14f, 32f, 12f);
    private static readonly Vector3 BlastBStartLookAt = new Vector3(40f, 6f, 50f);
    private static readonly Vector3 BlastBEndPosition = new Vector3(-28f, 40f, 58f);
    private static readonly Vector3 BlastBEndLookAt = new Vector3(40f, 12f, 110f);

    private static readonly Vector3 ChainStartPosition = new Vector3(40f, 9f, 30f);
    private static readonly Vector3 ChainEndPosition = new Vector3(40f, 9f, 104f);

    // Ship の座標 (m)。マップは x 0〜80、z 0〜128。メインは (40, 6, 114)、サブは (72, 8, 32) と (8, 8, 80)、EXIT は (40, 0, 2)。
    // カメラは元の爆発のカメラ (ExplosionCinemachineCamera) と同じ場所から動かさないので、ここでは決めない。

    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    public static void SetupScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        BuildAll();
        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{SCENE_A_PATH}\n{SCENE_B_PATH}\nを用意しました。", "OK");
    }

    [MenuItem(TUTORIAL_MENU_PATH)]
    public static void SetupTutorialScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        BuildTutorial();
        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{SOURCE_SCENE_PATH}\nに演出を置きました。", "OK");
    }

    [MenuItem(SHIP_MENU_PATH)]
    public static void SetupShipScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        BuildShip();
        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{SHIP_SCENE_PATH}\nを用意しました。", "OK");
    }

    /// <summary>Ship 用のシーンを、ダイアログを出さずに用意する。バッチモードからも呼べる。</summary>
    public static void BuildShip()
    {
        if (!TryOpenCopy(SHIP_SOURCE_SCENE_PATH, SHIP_SCENE_PATH, out Scene scene))
        {
            return;
        }

        PlaceCornerSubTargets();
        EnableRankSCondition();
        BuildShipRig(new GameObject(ROOT_NAME).transform, GetOrCreateShipData());
        AddListenerToOriginalCamera(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuildSettings(SHIP_SCENE_PATH);
        AssetDatabase.SaveAssets();
    }

    /// <summary>Sc_tutorial に Ship と同じ見せ方の演出を置く。もう置いてあれば作り直す。バッチモードからも呼べる。</summary>
    public static void BuildTutorial()
    {
        Scene scene = EditorSceneManager.OpenScene(SOURCE_SCENE_PATH, OpenSceneMode.Single);

        foreach (GameObject oldRoot in scene.GetRootGameObjects().Where(root => root.name == ROOT_NAME))
        {
            Object.DestroyImmediate(oldRoot);
        }

        Transform root = new GameObject(ROOT_NAME).transform;
        BuildShipRig(root, GetOrCreateTutorialData());

        // 縦に長いマップなので、元のカメラの位置だと奥の爆発が画面の上に切れる。全体が入る所まで引く
        Transform blastCamera = root.Find("BlastCinemachineCamera");
        blastCamera.position = TutorialBlastCameraPosition;
        blastCamera.LookAt(TutorialBlastCameraLookAt);

        AddListenerToOriginalCamera(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    /// <summary>ダイアログを出さずに用意する。バッチモードからも呼べる。</summary>
    public static void BuildAll()
    {
        BuildScene(SCENE_A_PATH, DATA_A_PATH, false);
        BuildScene(SCENE_B_PATH, DATA_B_PATH, true);
        AddToBuildSettings(SCENE_A_PATH);
        AddToBuildSettings(SCENE_B_PATH);
        AssetDatabase.SaveAssets();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private static FinalExplosionData GetOrCreateData(string path, bool isChain)
    {
        FinalExplosionData data = AssetDatabase.LoadAssetAtPath<FinalExplosionData>(path);

        if (data != null)
        {
            return data;
        }

        data = ScriptableObject.CreateInstance<FinalExplosionData>();

        // A 案は調整値の初期値のまま。B 案はタメとスローの代わりに連鎖を使う。
        if (isChain)
        {
            SerializedObject serializedData = new SerializedObject(data);
            serializedData.FindProperty("_chargeSeconds").floatValue = 0f;
            serializedData.FindProperty("_chainCount").intValue = 7;
            serializedData.FindProperty("_slowTimeScale").floatValue = 0.5f;
            serializedData.FindProperty("_slowHoldSeconds").floatValue = 0.15f;
            serializedData.FindProperty("_cameraMoveSeconds").floatValue = 3f;
            serializedData.ApplyModifiedPropertiesWithoutUndo();
        }

        AssetDatabase.CreateAsset(data, path);
        return data;
    }

    private static FinalExplosionData GetOrCreateShipData()
    {
        FinalExplosionData data = AssetDatabase.LoadAssetAtPath<FinalExplosionData>(SHIP_DATA_PATH);

        if (data != null)
        {
            return data;
        }

        data = ScriptableObject.CreateInstance<FinalExplosionData>();
        SerializedObject serializedData = new SerializedObject(data);
        serializedData.FindProperty("_usesSubTargets").boolValue = true;
        serializedData.FindProperty("_blastRadius").floatValue = 60f;
        serializedData.FindProperty("_chargeColor").colorValue = new Color(1f, 0.42f, 0.1f, 1f);
        serializedData.FindProperty("_chargeLightIntensity").floatValue = 2500f;
        serializedData.FindProperty("_chargeLightRange").floatValue = 90f;
        serializedData.FindProperty("_chargeHeight").floatValue = 12f;
        serializedData.FindProperty("_chargeTowardCamera").floatValue = 40f;
        serializedData.FindProperty("_subVfxRadius").floatValue = 24f;
        serializedData.FindProperty("_blastLightIntensity").floatValue = 7000f;
        serializedData.FindProperty("_blastLightRange").floatValue = 260f;
        serializedData.FindProperty("_blastLightHeight").floatValue = 32f;
        serializedData.FindProperty("_blastLightSeconds").floatValue = 1.6f;
        serializedData.FindProperty("_subShakeSeconds").floatValue = 0.6f;
        serializedData.FindProperty("_blastShakeSeconds").floatValue = 1.8f;
        serializedData.FindProperty("_blastFovKick").floatValue = 0f;
        serializedData.FindProperty("_usesCameraRotationShake").boolValue = true;
        serializedData.FindProperty("_limitsMainBlastToArea").boolValue = true;
        serializedData.FindProperty("_waveBurstCount").intValue = 36;
        serializedData.FindProperty("_waveBurstRadius").floatValue = 15f;
        serializedData.FindProperty("_resultDelaySeconds").floatValue = 5.5f;
        serializedData.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(data, SHIP_DATA_PATH);
        return data;
    }

    /// <summary>チュートリアルにはサブターゲットが無いので、メインの爆発だけでマップを全部壊す。ほかの値は Ship と同じ。</summary>
    private static FinalExplosionData GetOrCreateTutorialData()
    {
        FinalExplosionData data = AssetDatabase.LoadAssetAtPath<FinalExplosionData>(TUTORIAL_DATA_PATH);

        if (data != null)
        {
            return data;
        }

        data = Object.Instantiate(GetOrCreateShipData());
        SerializedObject serializedData = new SerializedObject(data);
        serializedData.FindProperty("_limitsMainBlastToArea").boolValue = false;
        serializedData.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(data, TUTORIAL_DATA_PATH);
        return data;
    }

    /// <summary>複製したシーンを開き、前に置いた演出一式を消す。シーンがまだ無ければ複製する。</summary>
    private static bool TryOpenCopy(string sourcePath, string scenePath, out Scene scene)
    {
        scene = default;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null
            && !AssetDatabase.CopyAsset(sourcePath, scenePath))
        {
            Debug.LogError($"[{nameof(FinalExplosionSetupMenu)}] {sourcePath} を複製できなかった。");
            return false;
        }

        scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        foreach (GameObject oldRoot in scene.GetRootGameObjects().Where(root => root.name == ROOT_NAME))
        {
            Object.DestroyImmediate(oldRoot);
        }

        return true;
    }

    /// <summary>
    /// 空いている 2 つの角にサブを足す。もう置いてあれば何もしない。
    /// 高さやシーンの物への参照は、もとからあるサブと同じにする。足したら、床の案内の配管も 4 つ分に作り直す。
    /// </summary>
    private static void PlaceCornerSubTargets()
    {
        MainTarget[] targets = Object.FindObjectsByType<MainTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        MainTarget source = targets.FirstOrDefault(target => !target.MainBomb);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SUB_TARGET_PREFAB_PATH);

        if (source == null || prefab == null)
        {
            Debug.LogError($"[{nameof(FinalExplosionSetupMenu)}] もとになるサブターゲットが無いので、角に足せない。");
            return;
        }

        bool isAdded = false;

        foreach ((string subName, Vector2 position) in CornerSubTargets)
        {
            if (targets.Any(target => target.name == subName))
            {
                continue;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, source.transform.parent);
            PrefabUtility.SetPropertyModifications(instance, PrefabUtility.GetPropertyModifications(source.gameObject));
            instance.name = subName;
            instance.transform.SetPositionAndRotation(
                new Vector3(position.x, source.transform.position.y, position.y),
                source.transform.rotation);
            MoveOverlappingEnemies(instance.transform.position);
            isAdded = true;
        }

        if (isAdded)
        {
            ShipGuidePipeBuilder.BuildGuidePipes();
        }
    }

    /// <summary>このシーンだけ、S ランクを「サブを全部壊して、早くクリアした人」に限る。</summary>
    private static void EnableRankSCondition()
    {
        ResultUI resultUI = Object.FindAnyObjectByType<ResultUI>();

        if (resultUI == null)
        {
            Debug.LogError($"[{nameof(FinalExplosionSetupMenu)}] ResultUI が無いので、S ランクの条件を付けられない。");
            return;
        }

        var serializedResult = new SerializedObject(resultUI);
        serializedResult.FindProperty("_requiresFullClearForRankS").boolValue = true;
        serializedResult.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>サブと重なる敵を、同じ部屋の隅へずらす。</summary>
    private static void MoveOverlappingEnemies(Vector3 subPosition)
    {
        foreach (EnemyHealth enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Vector3 offset = enemy.transform.position - subPosition;
            offset.y = 0f;

            if (offset.magnitude < ENEMY_OVERLAP_DISTANCE)
            {
                Vector3 moved = subPosition + EnemyCornerOffset;
                moved.y = enemy.transform.position.y;
                enemy.transform.position = moved;
                Debug.Log($"[{nameof(FinalExplosionSetupMenu)}] サブと重なる {enemy.name} を {moved} へずらした。");
            }
        }
    }

    private static void BuildShipRig(Transform root, FinalExplosionData data)
    {
        // 元の爆発のカメラと同じ位置・向き・画角の、動かない全体の画面にする。
        // Ship はサブ画面用のカメラもあり、チャンネルで映す先を分けているので、それも同じにする。
        CinemachineCamera originalCamera = Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(camera => camera.name == ORIGINAL_CAMERA_NAME);

        if (originalCamera == null)
        {
            Debug.LogError($"[{nameof(FinalExplosionSetupMenu)}] {ORIGINAL_CAMERA_NAME} が無いので、爆発のカメラを作れない。");
            return;
        }

        GameObject directorObject = CreateChild(root, "FinalExplosionDirector", Vector3.zero);
        CinemachineImpulseSource impulseSource = CreateImpulseSource(directorObject);
        CinemachineCamera blastCamera = CreateCamera(root, "BlastCinemachineCamera", originalCamera.transform.position, originalCamera.transform.position + originalCamera.transform.forward);
        blastCamera.transform.rotation = originalCamera.transform.rotation;
        blastCamera.Lens = originalCamera.Lens;
        blastCamera.OutputChannel = originalCamera.OutputChannel;

        ExplosionArea exit = Object.FindAnyObjectByType<ExplosionArea>();
        SerializedObject director = new SerializedObject(directorObject.AddComponent<FinalExplosionDirector>());
        director.FindProperty("_data").objectReferenceValue = data;
        director.FindProperty("_bombEvent").objectReferenceValue = Object.FindAnyObjectByType<BombEvent>();
        director.FindProperty("_impulseSource").objectReferenceValue = impulseSource;
        director.FindProperty("_blastCamera").objectReferenceValue = blastCamera;
        director.FindProperty("_explosionVfxPrefab").objectReferenceValue = ShipExplosionVfxBuilder.GetOrCreateMain();
        director.FindProperty("_vfxBaseRadiusMeters").floatValue = ShipExplosionVfxBuilder.MAIN_BASE_RADIUS;
        director.FindProperty("_blastVfxHeight").floatValue = 4f;
        director.FindProperty("_blastVfxLifetimeSeconds").floatValue = 16f;
        director.FindProperty("_subVfxPrefab").objectReferenceValue = ShipExplosionVfxBuilder.GetOrCreateSub();
        director.FindProperty("_subVfxBaseRadiusMeters").floatValue = ShipExplosionVfxBuilder.SUB_BASE_RADIUS;
        director.FindProperty("_hidesOriginalExplosion").boolValue = true;
        director.FindProperty("_mainAreaCenter").vector3Value = MainAreaCenter;
        director.FindProperty("_mainAreaSize").vector3Value = MainAreaSize;
        director.FindProperty("_chargeParticle").objectReferenceValue = ShipExplosionVfxBuilder.CreateChargeGather(root);
        director.FindProperty("_chargeGlow").objectReferenceValue = ShipExplosionVfxBuilder.CreateChargeGlow(root);
        director.FindProperty("_subOrderOrigin").objectReferenceValue = exit != null ? exit.transform : null;
        director.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildScene(string scenePath, string dataPath, bool isChain)
    {
        if (!TryOpenCopy(SOURCE_SCENE_PATH, scenePath, out Scene scene))
        {
            return;
        }

        // シーンを開くと使われていないアセットは片付けられるので、調整値は開いた後に読む
        FinalExplosionData data = GetOrCreateData(dataPath, isChain);
        var rootObject = new GameObject(ROOT_NAME);
        BuildRig(rootObject.transform, data, isChain);
        AddListenerToOriginalCamera(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void BuildRig(Transform root, FinalExplosionData data, bool isChain)
    {
        GameObject directorObject = CreateChild(root, "FinalExplosionDirector", Vector3.zero);
        CinemachineImpulseSource impulseSource = CreateImpulseSource(directorObject);
        AudioSource audioSource = CreateAudioSource(directorObject);

        CinemachineCamera chargeCamera = isChain
            ? null
            : CreateCamera(root, "ChargeCinemachineCamera", ChargeCameraPosition, ChargeCameraLookAt);
        CinemachineCamera blastCamera = CreateCamera(
            root,
            "BlastCinemachineCamera",
            isChain ? BlastBStartPosition : BlastAStartPosition,
            isChain ? BlastBStartLookAt : BlastAStartLookAt);

        Vector3 endPosition = isChain ? BlastBEndPosition : BlastAEndPosition;
        Vector3 endLookAt = isChain ? BlastBEndLookAt : BlastAEndLookAt;
        GameObject blastCameraEnd = CreateChild(root, "BlastCameraEnd", endPosition);
        blastCameraEnd.transform.rotation = Quaternion.LookRotation(endLookAt - endPosition);

        SerializedObject director = new SerializedObject(directorObject.AddComponent<FinalExplosionDirector>());
        director.FindProperty("_data").objectReferenceValue = data;
        director.FindProperty("_bombEvent").objectReferenceValue = Object.FindAnyObjectByType<BombEvent>();
        director.FindProperty("_impulseSource").objectReferenceValue = impulseSource;
        director.FindProperty("_chargeCamera").objectReferenceValue = chargeCamera;
        director.FindProperty("_blastCamera").objectReferenceValue = blastCamera;
        director.FindProperty("_blastCameraEnd").objectReferenceValue = blastCameraEnd.transform;
        director.FindProperty("_explosionVfxPrefab").objectReferenceValue = GetOrCreateVfx();
        director.FindProperty("_chainLayerMask").intValue = LayerMask.GetMask(ChainLayerNames);
        director.FindProperty("_chainClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(CHAIN_CLIP_PATH);
        director.FindProperty("_chainAudioSource").objectReferenceValue = audioSource;

        if (isChain)
        {
            director.FindProperty("_chainStart").objectReferenceValue = CreateChild(root, "ChainStart", ChainStartPosition).transform;
            director.FindProperty("_chainEnd").objectReferenceValue = CreateChild(root, "ChainEnd", ChainEndPosition).transform;
        }
        else
        {
            director.FindProperty("_chargeParticle").objectReferenceValue = CreateChargeParticle(root);
            director.FindProperty("_chargeGlow").objectReferenceValue = CreateChargeGlow(root);
        }

        director.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject CreateChild(Transform parent, string childName, Vector3 position)
    {
        var child = new GameObject(childName);
        child.transform.SetParent(parent, false);
        child.transform.position = position;
        return child;
    }

    private static CinemachineCamera CreateCamera(Transform parent, string cameraName, Vector3 position, Vector3 lookAt)
    {
        GameObject cameraObject = CreateChild(parent, cameraName, position);
        cameraObject.transform.rotation = Quaternion.LookRotation(lookAt - position);

        CinemachineCamera camera = cameraObject.AddComponent<CinemachineCamera>();
        LensSettings lens = LensSettings.Default;
        lens.FieldOfView = 55f;
        lens.NearClipPlane = 0.3f;
        lens.FarClipPlane = 1000f;
        camera.Lens = lens;
        camera.Priority.Enabled = true;
        camera.Priority.Value = 0;

        AddImpulseListener(cameraObject);
        return camera;
    }

    private static void AddImpulseListener(GameObject cameraObject)
    {
        CinemachineImpulseListener listener = cameraObject.AddComponent<CinemachineImpulseListener>();
        listener.ApplyAfter = CinemachineCore.Stage.Aim;
        listener.ChannelMask = 1;
        listener.Gain = 1f;
        listener.UseCameraSpace = true;
    }

    /// <summary>時間切れの爆発を映す元のカメラにも、揺れを受け取る設定を足す。</summary>
    private static void AddListenerToOriginalCamera(Scene scene)
    {
        IEnumerable<CinemachineCamera> cameras = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<CinemachineCamera>(true))
            .Where(camera => camera.name == ORIGINAL_CAMERA_NAME);

        foreach (CinemachineCamera camera in cameras)
        {
            if (!camera.TryGetComponent(out CinemachineImpulseListener _))
            {
                AddImpulseListener(camera.gameObject);
            }
        }
    }

    /// <summary>距離に関係なく、カメラがどこにあっても同じ強さで揺らす。</summary>
    private static CinemachineImpulseSource CreateImpulseSource(GameObject target)
    {
        CinemachineImpulseSource source = target.AddComponent<CinemachineImpulseSource>();
        source.ImpulseDefinition.ImpulseChannel = 1;
        source.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
        source.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Explosion;
        return source;
    }

    private static AudioSource CreateAudioSource(GameObject target)
    {
        AudioSource source = target.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MIXER_PATH);
        source.outputAudioMixerGroup = mixer != null
            ? mixer.FindMatchingGroups(SFX_GROUP_NAME).FirstOrDefault()
            : null;
        return source;
    }

    /// <summary>
    /// 遠くのカメラから見ても大きく見える爆発の炎 (半径 10m が等倍)。無ければ作り、あれば上書きしない。
    /// グレネード用の Vfx_Explosion は近くで見る大きさなので、遠くから映すと小さく見えてしまう。
    /// </summary>
    private static GameObject GetOrCreateVfx()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(VFX_PATH);

        if (existing != null)
        {
            return existing;
        }

        Material fire = AssetDatabase.LoadAssetAtPath<Material>(PARTICLE_MATERIAL_PATH);
        Material smoke = AssetDatabase.LoadAssetAtPath<Material>(SMOKE_MATERIAL_PATH);
        var root = new GameObject("Vfx_FinalExplosion");

        ParticleSystem smokeParticle = CreateBurst(root.transform, "Smoke", smoke, 26, 0f);
        SetMain(smokeParticle, 1.8f, 3.2f, 5f, 15f, 6f, 10f, new Color(0.16f, 0.13f, 0.12f, 0.85f));
        SetFade(smokeParticle, Color.white, Color.white, Color.white, 0.12f);

        ParticleSystem fireParticle = CreateBurst(root.transform, "Fireball", fire, 46, -20f);
        SetMain(fireParticle, 0.7f, 1.4f, 5f, 19f, 5f, 9f, Color.white);
        SetFade(fireParticle, new Color(1f, 0.92f, 0.6f), new Color(1f, 0.45f, 0.1f), new Color(0.5f, 0.08f, 0.02f), 0f);

        ParticleSystem coreParticle = CreateBurst(root.transform, "Core", fire, 3, -40f);
        SetMain(coreParticle, 0.25f, 0.4f, 0f, 0f, 16f, 22f, new Color(1f, 0.95f, 0.8f, 1f));
        SetFade(coreParticle, Color.white, Color.white, Color.white, 0f);

        ParticleSystem sparkParticle = CreateBurst(root.transform, "Sparks", fire, 70, -30f);
        SetMain(sparkParticle, 0.8f, 1.8f, 16f, 38f, 0.25f, 0.6f, new Color(1f, 0.65f, 0.3f, 1f));
        SetFade(sparkParticle, Color.white, Color.white, Color.white, 0f);
        ParticleSystem.MainModule sparkMain = sparkParticle.main;
        sparkMain.gravityModifier = 1.5f;
        ParticleSystemRenderer sparkRenderer = sparkParticle.GetComponent<ParticleSystemRenderer>();
        sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        sparkRenderer.velocityScale = 0.08f;
        sparkRenderer.lengthScale = 1.5f;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, VFX_PATH);
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>一度にまとめて出す粒。親を拡大すると、大きさも速さも一緒に大きくなる。</summary>
    private static ParticleSystem CreateBurst(Transform parent, string burstName, Material material, int count, float sortingFudge)
    {
        ParticleSystem particle = CreateChild(parent, burstName, Vector3.zero).AddComponent<ParticleSystem>();
        particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particle.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = true;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1.5f;

        // 勢いよく飛び出してから、空気に押されて止まるように見せる
        ParticleSystem.LimitVelocityOverLifetimeModule limit = particle.limitVelocityOverLifetime;
        limit.enabled = burstName != "Sparks";
        limit.limit = 1.5f;
        limit.dampen = 0.08f;

        ParticleSystem.SizeOverLifetimeModule size = particle.sizeOverLifetime;
        size.enabled = burstName != "Sparks";
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.2f));

        ParticleSystemRenderer renderer = particle.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingFudge = sortingFudge;
        renderer.maxParticleSize = 2f;
        return particle;
    }

    private static void SetMain(ParticleSystem particle, float minLife, float maxLife, float minSpeed, float maxSpeed, float minSize, float maxSize, Color color)
    {
        ParticleSystem.MainModule main = particle.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = color;
    }

    /// <summary>始め・途中・終わりの色を決めて、最後に透明にする。fadeInRatio が 0 より大きければ、ゆっくり現れる。</summary>
    private static void SetFade(ParticleSystem particle, Color start, Color middle, Color end, float fadeInRatio)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(middle, 0.35f), new GradientColorKey(end, 0.85f) },
            new[]
            {
                new GradientAlphaKey(fadeInRatio > 0f ? 0f : 1f, 0f),
                new GradientAlphaKey(1f, Mathf.Max(0.05f, fadeInRatio)),
                new GradientAlphaKey(0.85f, 0.45f),
                new GradientAlphaKey(0f, 1f),
            });

        ParticleSystem.ColorOverLifetimeModule color = particle.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }

    /// <summary>タメの間にコアでふくらんでいく光。長さは再生時に FinalExplosionDirector が合わせる。</summary>
    private static ParticleSystem CreateChargeGlow(Transform root)
    {
        Material fire = AssetDatabase.LoadAssetAtPath<Material>(PARTICLE_MATERIAL_PATH);
        ParticleSystem glow = CreateBurst(root, "Vfx_ExplosionChargeGlow", fire, 2, -10f);
        SetMain(glow, 1f, 1f, 0f, 0f, 7f, 7f, new Color(1f, 0.55f, 0.25f, 1f));

        ParticleSystem.MainModule main = glow.main;
        main.playOnAwake = false;

        ParticleSystem.ShapeModule shape = glow.shape;
        shape.enabled = false;

        ParticleSystem.SizeOverLifetimeModule size = glow.sizeOverLifetime;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.05f, 0f, 0.2f),
            new Keyframe(0.7f, 1f, 3f, 3f),
            new Keyframe(1f, 1.4f)));
        return glow;
    }

    /// <summary>まわりからコアへ吸い込まれていく光の粒。</summary>
    private static ParticleSystem CreateChargeParticle(Transform root)
    {
        ParticleSystem particle = CreateChild(root, "Vfx_ExplosionCharge", ChargeCameraLookAt).AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = particle.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 0.7f;
        main.startSpeed = -11f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startColor = new Color(1f, 0.6f, 0.3f, 1f);
        main.maxParticles = 500;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.rateOverTime = 260f;

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 8.5f;
        shape.radiusThickness = 0.15f;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particle.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(1f, 1f) });
        colorOverLifetime.color = gradient;

        ParticleSystemRenderer renderer = particle.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(PARTICLE_MATERIAL_PATH);
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.12f;
        renderer.lengthScale = 1f;

        return particle;
    }

    /// <summary>Retry や Q キーの再読み込みができるよう、Build Settings の一番下に足す。</summary>
    private static void AddToBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();

        if (scenes.Any(scene => scene.path == scenePath))
        {
            return;
        }

        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
