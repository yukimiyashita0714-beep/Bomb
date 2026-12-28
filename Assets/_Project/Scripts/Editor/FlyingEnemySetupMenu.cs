using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 飛ぶ敵 (P_Enemy_Flying) と、それが使うアニメーション・データを、メニュー1回で作ってステージ3に置くエディタ拡張。
/// 弾・予告線・煙・被弾の反応・アイテムは P_Enemy_Turret と同じ物を使うので、設定もそこから写す。
/// もらったモデルには歩く敵も一緒に入っているため、飛ぶ敵の部品だけを残す。
/// データは既にあれば作り直さない (調整した値を消さないため)。プレハブは毎回作り直す。
/// </summary>
public static class FlyingEnemySetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_ROOT = "Bomb/Setup/Flying Enemy/";
    private const string DIALOG_TITLE = "Flying Enemy";

    private const string MODEL_FOLDER = "Assets/_Project/Models/Enemy";
    private const string IDLE_PATH = MODEL_FOLDER + "/A_FlyingEnemy_Idle.fbx";
    private const string MOVE_PATH = MODEL_FOLDER + "/A_FlyingEnemy_Move.fbx";
    private const string ATTACK_PATH = MODEL_FOLDER + "/A_FlyingEnemy_Attack.fbx";
    private const string DIED_PATH = MODEL_FOLDER + "/A_FlyingEnemy_Died.fbx";

    private const string MATERIAL_PATH = "Assets/_Project/Materials/M_FlyingEnemy.mat";
    private const string BASE_CONTROLLER_PATH = "Assets/_Project/Animations/Enemies/AC_Enemy_Turret.controller";
    private const string CONTROLLER_PATH = "Assets/_Project/Animations/Enemies/AC_Enemy_Flying.overrideController";

    private const string TURRET_PREFAB_PATH = "Assets/_Project/Prefabs/P_Enemy_Turret.prefab";
    private const string PREFAB_PATH = "Assets/_Project/Prefabs/P_Enemy_Flying.prefab";

    private const string TURRET_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_EnemyData.asset";
    private const string ENEMY_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_EnemyData_Flying.asset";
    private const string TURRET_ITEM_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_ItemData.asset";
    private const string ITEM_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_ItemData_Flying.asset";
    private const string FLYING_DATA_PATH = "Assets/_Project/ScriptableObjects/SO_FlyingEnemyData.asset";

    private const string SCENE_PATH = "Assets/_Project/Scenes/Sc_Hangar.unity";

    private const string BODY_BONE_NAME = "BodyBase";
    private const string GUN_NAME = "Gun";

    /// <summary>Sc_Hangar に置いてある歩く敵の Scale と同じ。1つのモデルに両方入っているので、大きさの比もそのまま合う。</summary>
    private const float MODEL_SCALE = 60f;

    /// <summary>機体の中心を敵の原点に合わせるための、モデルのずれ (m)。</summary>
    private const float MODEL_CENTER_HEIGHT = 0.9f;

    private static readonly Vector3 ColliderSize = new Vector3(2.2f, 1.5f, 2.2f);

    /// <summary>置く場所 (機体の中心) と、そこから飛び回る範囲。橋と足場は高さ 8m、天井は 20m。</summary>
    private readonly struct Placement
    {
        public readonly Vector3 Position;
        public readonly Vector3 RoamHalfExtents;

        public Placement(Vector3 position, Vector3 roamHalfExtents)
        {
            Position = position;
            RoamHalfExtents = roamHalfExtents;
        }
    }

    /// <summary>爆弾を仕掛ける前。1階の手前と奥、足場の正面に1体ずつ。</summary>
    private static readonly Placement[] BeforePlacements =
    {
        new Placement(new Vector3(28f, 5f, 38f), new Vector3(8f, 0.8f, 9f)),
        new Placement(new Vector3(50f, 5f, 88f), new Vector3(9f, 0.8f, 9f)),
        new Placement(new Vector3(40f, 12f, 40f), new Vector3(14f, 1f, 6f)),
    };

    /// <summary>爆弾を仕掛けたあと。出口へ走る道の上に置く。</summary>
    private static readonly Placement[] AfterPlacements =
    {
        new Placement(new Vector3(52f, 5f, 38f), new Vector3(8f, 0.8f, 9f)),
        new Placement(new Vector3(40f, 6f, 31f), new Vector3(9f, 0.8f, 4f)),
    };

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>プレハブを作り直し、Sc_Hangar に置いて保存する。コマンドラインからも呼べるよう確認は出さない。</summary>
    public static void BuildAll()
    {
        BuildPrefab();

        Scene scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        PlaceInScene(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[{nameof(FlyingEnemySetupMenu)}] {PREFAB_PATH} を作り、{SCENE_PATH} に置いた。");
    }

    /// <summary>開いているシーンの飛ぶ敵を置き直す。</summary>
    public static void PlaceInScene(Scene scene)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH);

        if (prefab == null)
        {
            Debug.LogWarning($"[{nameof(FlyingEnemySetupMenu)}] {PREFAB_PATH} が無いので、飛ぶ敵は置かない。");
            return;
        }

        PlaceUnder(prefab, EnemyPhaseSwitcher.FindRootInScene(scene, EnemyPhaseSwitcher.BEFORE_ROOT_NAME), BeforePlacements);
        PlaceUnder(prefab, EnemyPhaseSwitcher.FindRootInScene(scene, EnemyPhaseSwitcher.AFTER_ROOT_NAME), AfterPlacements);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_ROOT + "Build (P_Enemy_Flying + Sc_Hangar)")]
    private static void BuildFromMenu()
    {
        bool isConfirmed = EditorUtility.DisplayDialog(
            DIALOG_TITLE,
            "P_Enemy_Flying を作り直し、Sc_Hangar に置き直す。\n(手で動かした飛ぶ敵の位置は元に戻る)",
            "作る",
            "やめる");

        if (isConfirmed && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            BuildAll();
        }
    }

    private static void BuildPrefab()
    {
        GameObject turretPrefab = LoadRequired<GameObject>(TURRET_PREFAB_PATH);
        EnemyData enemyData = LoadOrCreateEnemyData();
        FlyingEnemyData flyingData = LoadOrCreateFlyingData();
        ItemData itemData = LoadOrCreateItemData();
        AnimatorOverrideController controller = BuildController();

        GameObject root = new GameObject("P_Enemy_Flying");

        try
        {
            AssemblePrefab(root, turretPrefab, enemyData, flyingData, itemData, controller);
            SetLayerRecursively(root.transform, turretPrefab.layer);
            PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        AssetDatabase.SaveAssets();
    }

    private static void AssemblePrefab(
        GameObject root,
        GameObject turretPrefab,
        EnemyData enemyData,
        FlyingEnemyData flyingData,
        ItemData itemData,
        AnimatorOverrideController controller)
    {
        Transform tiltPivot = new GameObject("TiltPivot").transform;
        tiltPivot.SetParent(root.transform, false);

        Transform model = CreateModel(tiltPivot);
        Animator animator = GetOrAdd<Animator>(model.gameObject);
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        SkinnedMeshRenderer gunRenderer = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(item => item.name == GUN_NAME);
        Transform gunBone = gunRenderer.bones.First(bone => bone != null && bone.name == GUN_NAME);
        Transform muzzle = CreateMuzzle(gunRenderer, gunBone);
        LineRenderer warningLine = CreateWarningLine(root.transform, turretPrefab);

        BoxCollider body = root.AddComponent<BoxCollider>();
        body.size = ColliderSize;

        EnemyHealth health = CopyFromTurret<EnemyHealth>(root, turretPrefab);
        SetReference(health, "_data", enemyData);

        EnemyTurret turret = CopyFromTurret<EnemyTurret>(root, turretPrefab);
        SetReference(turret, "_data", enemyData);
        SetReference(turret, "_muzzle", muzzle);
        SetReference(turret, "_warningLine", warningLine);

        EnemyDeathView deathView = CopyFromTurret<EnemyDeathView>(root, turretPrefab);
        SetReference(deathView, "_data", enemyData);
        SetReference(deathView, "_sinkTarget", tiltPivot);
        SetVector(deathView, "_smokeOffset", Vector3.zero);

        CopyFromTurret<EnemySound>(root, turretPrefab);
        CopyFromTurret<EnemyHitFeedback>(root, turretPrefab);

        EnemyAnimation animation = CopyFromTurret<EnemyAnimation>(root, turretPrefab);
        SetReference(animation, "_data", enemyData);
        SetReference(animation, "_animator", animator);
        SetReference(animation, "_health", health);
        SetReference(animation, "_turret", turret);

        EnemyItemDrop itemDrop = CopyFromTurret<EnemyItemDrop>(root, turretPrefab);
        SetReference(itemDrop, "_data", itemData);
        SetReference(itemDrop, "_enemyHealth", health);

        FlyingEnemyMover mover = root.AddComponent<FlyingEnemyMover>();
        SetReference(mover, "_data", flyingData);
        SetReference(mover, "_bodyCollider", body);

        FlyingEnemyView view = root.AddComponent<FlyingEnemyView>();
        SetReference(view, "_data", flyingData);
        SetReference(view, "_tiltPivot", tiltPivot);
        SetReference(view, "_gunBone", gunBone);
        SetReference(view, "_muzzle", muzzle);
    }

    /// <summary>モデルを置き、一緒に入っている歩く敵のメッシュと骨を取り除く。</summary>
    private static Transform CreateModel(Transform parent)
    {
        Material material = LoadRequired<Material>(MATERIAL_PATH);
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(LoadRequired<GameObject>(IDLE_PATH), parent);

        // モデルのプレハブのままでは子を消せないので、つながりを外す。
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.name = "Model";
        model.transform.localPosition = Vector3.down * MODEL_CENTER_HEIGHT;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * MODEL_SCALE;

        SkinnedMeshRenderer[] flyingRenderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(item => item.sharedMaterials.Contains(material))
            .ToArray();

        if (flyingRenderers.Length == 0)
        {
            throw new System.InvalidOperationException($"[{nameof(FlyingEnemySetupMenu)}] {IDLE_PATH} に {MATERIAL_PATH} を使うメッシュが無い。");
        }

        HashSet<Transform> keep = new HashSet<Transform>();
        Transform bodyBone = model.GetComponentsInChildren<Transform>(true).First(item => item.name == BODY_BONE_NAME);

        foreach (Transform bone in bodyBone.GetComponentsInChildren<Transform>(true))
        {
            keep.Add(bone);
        }

        foreach (SkinnedMeshRenderer renderer in flyingRenderers)
        {
            keep.Add(renderer.transform);
        }

        foreach (Transform kept in keep.ToArray())
        {
            for (Transform current = kept; current != model.transform; current = current.parent)
            {
                keep.Add(current);
            }
        }

        foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
        {
            // 親ごと消えた子は null になっている。
            if (child != null && child != model.transform && !keep.Contains(child))
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        return model.transform;
    }

    /// <summary>銃のメッシュから銃身の先と向きを測り、銃の骨の子に銃口を置く。</summary>
    private static Transform CreateMuzzle(SkinnedMeshRenderer gunRenderer, Transform gunBone)
    {
        Mesh baked = new Mesh();
        gunRenderer.BakeMesh(baked, true);
        Vector3[] points = baked.vertices.Select(gunRenderer.transform.TransformPoint).ToArray();
        Object.DestroyImmediate(baked);

        float front = points.Max(point => point.z);
        float back = points.Min(point => point.z);
        float margin = (front - back) * 0.03f;
        Vector3 tip = GetBoundsCenter(points.Where(point => point.z >= front - margin));
        Vector3 tail = GetBoundsCenter(points.Where(point => point.z <= back + margin));

        Transform muzzle = new GameObject("Muzzle").transform;
        muzzle.SetPositionAndRotation(tip, Quaternion.LookRotation(tip - tail, Vector3.up));
        muzzle.SetParent(gunBone, true);
        return muzzle;
    }

    private static Vector3 GetBoundsCenter(IEnumerable<Vector3> points)
    {
        Vector3[] items = points.ToArray();
        Bounds bounds = new Bounds(items[0], Vector3.zero);

        foreach (Vector3 point in items)
        {
            bounds.Encapsulate(point);
        }

        return bounds.center;
    }

    private static LineRenderer CreateWarningLine(Transform parent, GameObject turretPrefab)
    {
        LineRenderer source = turretPrefab.GetComponentInChildren<LineRenderer>(true);
        GameObject line = new GameObject("WarningLine");
        line.transform.SetParent(parent, false);

        LineRenderer copy = line.AddComponent<LineRenderer>();
        EditorUtility.CopySerialized(source, copy);
        return copy;
    }

    /// <summary>歩く敵と同じ状態の切り替えを使い、動きだけを飛ぶ敵のものに差し替える。</summary>
    private static AnimatorOverrideController BuildController()
    {
        RuntimeAnimatorController baseController = LoadRequired<RuntimeAnimatorController>(BASE_CONTROLLER_PATH);
        AnimatorOverrideController controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(CONTROLLER_PATH);

        if (controller == null)
        {
            controller = new AnimatorOverrideController(baseController);
            AssetDatabase.CreateAsset(controller, CONTROLLER_PATH);
        }

        controller.runtimeAnimatorController = baseController;

        Dictionary<string, AnimationClip> replacements = new Dictionary<string, AnimationClip>
        {
            { "A_Enemy_Idle", LoadClip(IDLE_PATH) },
            { "A_Enemy_Walk", LoadClip(MOVE_PATH) },
            { "A_Enemy_Attack", LoadClip(ATTACK_PATH) },
            { "A_Enemy_Died", LoadClip(DIED_PATH) },
        };

        List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        controller.GetOverrides(overrides);
        int replacedCount = 0;

        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;

            if (original != null && replacements.TryGetValue(original.name, out AnimationClip replacement))
            {
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, replacement);
                replacedCount++;
            }
        }

        if (replacedCount != replacements.Count)
        {
            throw new System.InvalidOperationException(
                $"[{nameof(FlyingEnemySetupMenu)}] 差し替えられた動きが {replacedCount} / {replacements.Count}。{BASE_CONTROLLER_PATH} のクリップ名を確認する。");
        }

        controller.ApplyOverrides(overrides);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static EnemyData LoadOrCreateEnemyData()
    {
        EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(ENEMY_DATA_PATH);

        if (data != null)
        {
            return data;
        }

        AssetDatabase.CopyAsset(TURRET_DATA_PATH, ENEMY_DATA_PATH);
        data = LoadRequired<EnemyData>(ENEMY_DATA_PATH);

        SerializedObject serialized = new SerializedObject(data);

        // 動く的に当てるのは難しいので、1発で落とせるようにする。
        serialized.FindProperty("_maxHitCount").intValue = 1;
        serialized.FindProperty("_attackRange").floatValue = 18f;
        serialized.FindProperty("_turnSeconds").floatValue = 0.8f;
        serialized.FindProperty("_warningSeconds").floatValue = 1.2f;
        serialized.FindProperty("_shotCooldownSeconds").floatValue = 1.5f;

        // 攻撃の動きは、始まってから 0.3 秒で反動が来る。その瞬間に弾を出す。
        serialized.FindProperty("_aimLockSeconds").floatValue = 0.3f;

        // 落ちていく姿が見えるよう、沈めずにゆっくり透かす。
        serialized.FindProperty("_deadAlpha").floatValue = 0.4f;
        serialized.FindProperty("_fadeSeconds").floatValue = 1.6f;
        serialized.FindProperty("_sinkRatio").floatValue = 0f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return data;
    }

    private static FlyingEnemyData LoadOrCreateFlyingData()
    {
        FlyingEnemyData data = AssetDatabase.LoadAssetAtPath<FlyingEnemyData>(FLYING_DATA_PATH);

        if (data == null)
        {
            data = ScriptableObject.CreateInstance<FlyingEnemyData>();
            AssetDatabase.CreateAsset(data, FLYING_DATA_PATH);
        }

        return data;
    }

    /// <summary>高い所から落とすアイテムの飛ばし方。拾うときの値は SO_ItemData のまま写す。</summary>
    private static ItemData LoadOrCreateItemData()
    {
        ItemData data = AssetDatabase.LoadAssetAtPath<ItemData>(ITEM_DATA_PATH);

        if (data != null)
        {
            return data;
        }

        AssetDatabase.CopyAsset(TURRET_ITEM_DATA_PATH, ITEM_DATA_PATH);
        data = LoadRequired<ItemData>(ITEM_DATA_PATH);

        SerializedObject serialized = new SerializedObject(data);

        // 高い所から落ちるあいだに横へ流れるので、歩く敵より弱く飛ばして、倒した場所の下に落とす。
        serialized.FindProperty("_dropVel").vector3Value = new Vector3(0f, 1f, 0.4f);
        serialized.FindProperty("_dropRandomVel").vector3Value = new Vector3(0.3f, 2f, 0.3f);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return data;
    }

    private static void PlaceUnder(GameObject prefab, Transform parent, Placement[] placements)
    {
        if (parent == null)
        {
            Debug.LogWarning($"[{nameof(FlyingEnemySetupMenu)}] 敵の親が見つからないので、{placements.Length} 体を置けない。");
            return;
        }

        foreach (FlyingEnemyMover old in parent.GetComponentsInChildren<FlyingEnemyMover>(true))
        {
            Object.DestroyImmediate(old.gameObject);
        }

        for (int i = 0; i < placements.Length; i++)
        {
            GameObject enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            enemy.name = $"P_Enemy_Flying_{parent.name}_{i + 1:00}";

            // 入口の方を向けておく。
            enemy.transform.SetPositionAndRotation(placements[i].Position, Quaternion.Euler(0f, 180f, 0f));
            SetVector(enemy.GetComponent<FlyingEnemyMover>(), "_roamHalfExtents", placements[i].RoamHalfExtents);
        }
    }

    private static T CopyFromTurret<T>(GameObject target, GameObject turretPrefab) where T : Component
    {
        T source = turretPrefab.GetComponent<T>();
        T copy = GetOrAdd<T>(target);

        if (source == null)
        {
            throw new System.InvalidOperationException($"[{nameof(FlyingEnemySetupMenu)}] {TURRET_PREFAB_PATH} に {typeof(T).Name} が無い。");
        }

        EditorUtility.CopySerialized(source, copy);
        return copy;
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        return target.TryGetComponent(out T component) ? component : target.AddComponent<T>();
    }

    private static void SetReference(Component target, string propertyName, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        FindRequiredProperty(serialized, propertyName).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetVector(Component target, string propertyName, Vector3 value)
    {
        SerializedObject serialized = new SerializedObject(target);
        FindRequiredProperty(serialized, propertyName).vector3Value = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static SerializedProperty FindRequiredProperty(SerializedObject serialized, string propertyName)
    {
        return serialized.FindProperty(propertyName)
            ?? throw new System.InvalidOperationException(
                $"[{nameof(FlyingEnemySetupMenu)}] {serialized.targetObject.GetType().Name} に {propertyName} が無い。");
    }

    private static T LoadRequired<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);

        if (asset == null)
        {
            throw new System.InvalidOperationException($"[{nameof(FlyingEnemySetupMenu)}] アセットが見つからない: {path}");
        }

        return asset;
    }

    private static AnimationClip LoadClip(string path)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(item => !item.name.StartsWith("__preview__"));

        if (clip == null)
        {
            throw new System.InvalidOperationException($"[{nameof(FlyingEnemySetupMenu)}] アニメーションが見つからない: {path}");
        }

        return clip;
    }

    private static void SetLayerRecursively(Transform target, int layer)
    {
        target.gameObject.layer = layer;

        foreach (Transform child in target)
        {
            SetLayerRecursively(child, layer);
        }
    }
}
