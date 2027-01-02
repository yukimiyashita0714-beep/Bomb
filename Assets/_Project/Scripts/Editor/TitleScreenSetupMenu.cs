using System;
using System.Collections.Generic;
using Bomb.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = System.Random;

/// <summary>
/// Sc_Title に、爆発を背にしたタイトル画面と、立体の地図のステージ選択を組み立てるエディタ拡張。
/// 何度押しても同じ結果になる (前に作った物は消して作り直す)。手で直した位置や文章も元に戻るので注意する。
/// </summary>
public static class TitleScreenSetupMenu
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/UI/Title And Stage Select";
    private const string NUMBERS_MENU_PATH = "Bomb/UI/Update Stage Numbers";
    private const string STAGE_SCENE_PATH_FORMAT = "Assets/_Project/Scenes/{0}.unity";
    private const string SCENE_PATH = "Assets/_Project/Scenes/Sc_Title.unity";
    private const string TEXTURE_FOLDER = "Assets/_Project/Textures/UI/";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/";
    private const string LOGO_PATH = TEXTURE_FOLDER + "T_Title_Logo.png";
    private const string PLAYER_PREFAB_PATH = "Assets/_Project/Prefabs/P_Player.prefab";
    private const string PLAYER_MODEL_NAME = "SK_Player";
    private const string FONT_SOURCE_PATH = "Assets/_Project/Fonts/NotoSansJP-Regular.ttf";
    private const string FONT_FALLBACK_PATH = "Assets/_Project/Fonts/NotoSansJP-Regular SDF.asset";
    private const string FONT_PATH = "Assets/_Project/Fonts/NotoSansJP-Title SDF.asset";
    private const string HEADING_FONT_PATH = "Assets/_Project/Fonts/Orbitron-VariableFont_wght SDF.asset";

    private const string BLAST_NAME = "TitleBlast";
    private const string CAMERA_NAME = "MainCamera";
    private const string TAGLINE = "仕掛けて、逃げて、ぜんぶ吹き飛ばせ。";
    private const string LIMIT_LABEL = "制限時間";
    private const string SUB_TARGET_LABEL = "サブターゲット";
    private const string RANK_LABEL = "ランク";
    private const string BEST_TIME_LABEL = "最速時間";
    private const string NOT_CLEARED_LABEL = "未クリア";
    private const string CLEAR_LABEL = "CLEAR";

    private const int DEBRIS_SEED = 20270102;
    private const int DEBRIS_COUNT = 30;
    private const int RUBBLE_COUNT = 18;
    private const int SHEET_TILES = 8;

    private static readonly Color DarkColor = new Color32(0x14, 0x0A, 0x06, 0xFF);
    private static readonly Color OrangeColor = new Color32(0xFF, 0xB0, 0x1F, 0xFF);
    private static readonly Color CyanColor = new Color32(0x5F, 0xE9, 0xFF, 0xFF);
    private static readonly Color MapBackColor = new Color32(0x04, 0x09, 0x0F, 0xFF);
    private static readonly Color PanelColor = new Color32(0x0A, 0x1A, 0x26, 0xFF);

    /// <summary>1 ステージ分の中身。位置は地図の左上から測る (1920 x 1080)。</summary>
    private struct StageInfo
    {
        public string ObjectName;
        public string Label;
        public string SceneName;
        public string PhotoPath;
        public string Title;
        public Vector2 Position;
        public Vector2 ReticleSize;
        public float ReticleHeight;
        public float LabelOffset;
        public IsoBuildingGraphic.Box[] Boxes;
    }

    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    public static void SetupFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Setup();
        }
    }

    [MenuItem(NUMBERS_MENU_PATH)]
    public static void UpdateNumbersFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            UpdateNumbers();
        }
    }

    /// <summary>
    /// 各ステージのシーンを開いて制限時間とサブターゲットの数を読み、ステージ選択に書き込む。
    /// 見た目や位置は変えない。ステージの制限時間やサブターゲットを変えたら実行する。
    /// </summary>
    public static void UpdateNumbers()
    {
        StageInfo[] stages = CreateStageInfos();
        Dictionary<string, (float LimitSeconds, int SubTargetCount)> numbers = new Dictionary<string, (float, int)>();

        foreach (StageInfo stage in stages)
        {
            EditorSceneManager.OpenScene(string.Format(STAGE_SCENE_PATH_FORMAT, stage.SceneName), OpenSceneMode.Single);
            GameTimer timer = Object.FindAnyObjectByType<GameTimer>();

            if (timer == null)
            {
                Debug.LogError($"[{nameof(TitleScreenSetupMenu)}] {stage.SceneName} に GameTimer が見つかりません。");
                continue;
            }

            numbers[stage.SceneName] = (timer.LimitTime, ResultUI.CountSubTargets());
        }

        var scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        SerializedObject serialized = new SerializedObject(Object.FindFirstObjectByType<StageSelectView>(FindObjectsInactive.Include));
        SerializedProperty entries = serialized.FindProperty("_stages");

        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(i);

            if (numbers.TryGetValue(entry.FindPropertyRelative("SceneName").stringValue, out var number))
            {
                entry.FindPropertyRelative("LimitSeconds").floatValue = number.LimitSeconds;
                entry.FindPropertyRelative("SubTargetCount").intValue = number.SubTargetCount;
            }
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Sc_Title を開いて組み立て、保存する。</summary>
    public static void Setup()
    {
        var scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        TitleUI titleUI = Object.FindFirstObjectByType<TitleUI>(FindObjectsInactive.Include);
        GameObject environment = GameObject.Find("=== ENVIRONMENT ===");

        if (titleUI == null || environment == null)
        {
            Debug.LogError($"[{nameof(TitleScreenSetupMenu)}] Sc_Title に TitleUI か === ENVIRONMENT === が見つかりません。");
            return;
        }

        GameObject blast = BuildBlast(environment.transform);
        BuildCanvas(titleUI, blast);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        UpdateNumbers();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    // ---- 3D の背景 ----

    private static GameObject BuildBlast(Transform environment)
    {
        Transform cameraTransform = FindChild(environment, CAMERA_NAME);
        Transform floorSource = FindChild(environment, "Floor");
        cameraTransform.SetParent(environment, false);

        Transform oldBlast = environment.Find(BLAST_NAME);
        GameObject blast = new GameObject(BLAST_NAME);
        blast.transform.SetParent(environment, false);

        if (floorSource != null)
        {
            floorSource.SetParent(blast.transform, true);
            BuildFloor(floorSource);
        }

        // 前のタイトルの部屋とカメラの動き、前回このメニューで作った物を消す
        DestroyChild(environment, "Animation");
        DestroyChild(environment, "Map");

        if (oldBlast != null)
        {
            Object.DestroyImmediate(oldBlast.gameObject);
        }

        SetupCamera(cameraTransform);
        BuildPlayer(blast.transform);
        BuildFire(blast.transform);
        Transform debris = BuildDebris(blast.transform);
        Light[] lights = BuildLights(blast.transform);

        TitleBlastAmbience ambience = blast.AddComponent<TitleBlastAmbience>();
        SerializedObject serialized = new SerializedObject(ambience);
        serialized.FindProperty("_debrisRoot").objectReferenceValue = debris;
        serialized.FindProperty("_camera").objectReferenceValue = cameraTransform;
        SetArray(serialized.FindProperty("_fireLights"), lights);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return blast;
    }

    private static void SetupCamera(Transform cameraTransform)
    {
        cameraTransform.localPosition = new Vector3(0f, 1.35f, -5.3f);
        cameraTransform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
        Camera camera = cameraTransform.GetComponent<Camera>();
        camera.fieldOfView = 45f;
        camera.farClipPlane = 300f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.13f, 0.045f, 0.02f, 1f);
    }

    /// <summary>今ある床を奥と左右に並べて、見える範囲を床で埋める。</summary>
    private static void BuildFloor(Transform floor)
    {
        foreach (Transform child in floor.GetComponentsInChildren<Transform>(true))
        {
            if (child != null && child != floor && child.name.StartsWith("FloorCopy", StringComparison.Ordinal))
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        Bounds bounds = GetBounds(floor);
        floor.position += new Vector3(-bounds.center.x, -bounds.max.y, -bounds.min.z - 8f);

        for (int x = -2; x <= 2; x++)
        {
            for (int z = 0; z < 3; z++)
            {
                if (x == 0 && z == 0)
                {
                    continue;
                }

                GameObject copy = Object.Instantiate(floor.gameObject, floor.parent);
                copy.name = $"FloorCopy_{x}_{z}";
                copy.transform.position = floor.position + new Vector3(bounds.size.x * x, 0f, bounds.size.z * z);
            }
        }
    }

    /// <summary>ゲームと同じ主人公を、後ろ姿で立たせる。待機の動きは AC_Player をそのまま使う。</summary>
    private static void BuildPlayer(Transform parent)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(PLAYER_PREFAB_PATH);
        Transform sourceModel = FindChild(source.transform, PLAYER_MODEL_NAME);
        GameObject modelAsset = PrefabUtility.GetCorrespondingObjectFromOriginalSource(sourceModel.gameObject);
        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, parent);
        player.name = "Player";
        player.transform.localPosition = new Vector3(0.45f, 0f, 0f);
        player.transform.localRotation = Quaternion.Euler(0f, 8f, 0f);
        player.transform.localScale = sourceModel.lossyScale;

        Animator sourceAnimator = sourceModel.GetComponentInParent<Animator>(true);

        if (sourceAnimator == null)
        {
            sourceAnimator = source.GetComponentInChildren<Animator>(true);
        }

        Animator animator = player.GetComponent<Animator>();

        if (animator == null)
        {
            animator = player.AddComponent<Animator>();
        }

        animator.runtimeAnimatorController = sourceAnimator.runtimeAnimatorController;
        animator.avatar = sourceAnimator.avatar;
        animator.applyRootMotion = false;

        foreach (Renderer renderer in player.GetComponentsInChildren<Renderer>(true))
        {
            string path = AnimationUtility.CalculateTransformPath(renderer.transform, player.transform);
            Transform match = sourceModel.Find(path);

            if (match != null && match.TryGetComponent(out Renderer sourceRenderer))
            {
                // モデルには使わない部品も入っているので、ゲーム中に消している物はここでも消す
                renderer.sharedMaterials = sourceRenderer.sharedMaterials;
                renderer.enabled = sourceRenderer.enabled;
                renderer.gameObject.SetActive(match.gameObject.activeSelf);
            }
        }
    }

    private static void BuildFire(Transform parent)
    {
        Transform root = new GameObject("Fire").transform;
        root.SetParent(parent, false);

        Material fire = LoadMaterial("M_Vfx_Ship_Fireball");
        Material glow = LoadMaterial("M_Vfx_Ship_Glow");
        Material flare = LoadMaterial("M_Vfx_Ship_Flare");

        // 奥の空気が赤く照らされて見える光
        ParticleSystem back = CreateSystem(root, "Glow", glow, new Vector3(0f, 9f, 44f), 4f, 4f, 0f, 0f, 70f, 90f, new Color(1f, 0.36f, 0.08f, 0.55f), 1.2f, 60f);
        SetFade(back, 0f, 1f, 0f);

        ParticleSystem smoke = CreateFire(root, "Smoke", fire, new Vector3(0f, 17f, 42f), new Vector3(80f, 8f, 4f), 5f, 8f, 2f, 4f, 20f, 32f, 5f, 0.5f, 0.98f);
        ParticleSystem.MainModule smokeMain = smoke.main;
        smokeMain.startColor = new Color(0.62f, 0.45f, 0.38f, 0.8f);

        CreateFire(root, "FireBack", fire, new Vector3(0f, 3f, 36f), new Vector3(70f, 7f, 5f), 2.4f, 4f, 2f, 5f, 11f, 19f, 17f, 0f, 0.8f);
        CreateFire(root, "FireLeft", fire, new Vector3(-12f, 1.4f, 20f), new Vector3(10f, 2f, 6f), 1.8f, 3f, 1.5f, 3.5f, 5f, 9f, 6f, 0f, 0.75f);
        CreateFire(root, "FireRight", fire, new Vector3(12f, 1.4f, 18f), new Vector3(9f, 2f, 6f), 1.8f, 3f, 1.5f, 3.5f, 5f, 9f, 6f, 0f, 0.75f);
        CreateFire(root, "FireNearLeft", fire, new Vector3(-7.2f, 0.4f, 8f), new Vector3(1.5f, 0.5f, 3f), 1.4f, 2.4f, 1f, 2f, 2.6f, 4.2f, 4f, 0f, 0.75f);

        // 奥でときどき起きる誘爆
        ParticleSystem burst = CreateFire(root, "BurstFire", fire, new Vector3(0f, 4f, 30f), new Vector3(36f, 5f, 2f), 1.4f, 2.2f, 3f, 8f, 9f, 15f, 0f, 0f, 0.9f);
        SetRepeatingBurst(burst, 6, 3.4f);
        ParticleSystem flash = CreateSystem(root, "BurstFlash", flare, new Vector3(0f, 5f, 29f), 0.35f, 0.5f, 0f, 0f, 26f, 40f, new Color(1f, 0.55f, 0.25f, 0.8f), 0f, 20f);
        SetBox(flash, new Vector3(36f, 5f, 2f));
        SetRepeatingBurst(flash, 1, 3.4f);
        SetFade(flash, 1f, 0.6f, 0f);

        // 手前まで舞う火の粉
        ParticleSystem embers = CreateSystem(root, "Embers", flare, new Vector3(0f, 0.2f, 9f), 2.5f, 5f, 1f, 3f, 0.05f, 0.14f, new Color(1f, 0.62f, 0.25f, 1f), 46f, 30f);
        SetBox(embers, new Vector3(22f, 18f, 0.5f));
        SetFade(embers, 0f, 1f, 0f);
        SetStretch(embers, 0.05f, 1.2f);
        SetNoise(embers, 0.9f, 0.35f);

        ParticleSystem sparks = CreateSystem(root, "Sparks", flare, new Vector3(0f, 2f, 27f), 1f, 2.2f, 12f, 26f, 0.16f, 0.34f, new Color(1f, 0.72f, 0.35f, 1f), 0f, 25f);
        SetBox(sparks, new Vector3(34f, 6f, 2f));
        SetRepeatingBurst(sparks, 46, 3.4f);
        ParticleSystem.MainModule sparksMain = sparks.main;
        sparksMain.gravityModifier = 0.8f;
        ParticleSystem.ShapeModule sparksShape = sparks.shape;
        sparksShape.randomDirectionAmount = 0.55f;
        SetFade(sparks, 1f, 1f, 0f);
        SetStretch(sparks, 0.06f, 1.4f);
    }

    private static ParticleSystem CreateFire(Transform parent, string objectName, Material material, Vector3 position, Vector3 area, float minLife, float maxLife, float minSpeed, float maxSpeed, float minSize, float maxSize, float rate, float sheetStart, float sheetEnd)
    {
        ParticleSystem fire = CreateSystem(parent, objectName, material, position, minLife, maxLife, minSpeed, maxSpeed, minSize, maxSize, Color.white, rate, 0f);
        SetBox(fire, new Vector3(area.x, area.z, area.y));

        ParticleSystem.TextureSheetAnimationModule sheet = fire.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = SHEET_TILES;
        sheet.numTilesY = SHEET_TILES;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, sheetStart, 1f, sheetEnd * 0.999f));

        ParticleSystem.SizeOverLifetimeModule size = fire.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1.35f));

        ParticleSystem.RotationOverLifetimeModule rotation = fire.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

        SetFade(fire, 0f, 1f, 0f);
        return fire;
    }

    private static ParticleSystem CreateSystem(Transform parent, string objectName, Material material, Vector3 position, float minLife, float maxLife, float minSpeed, float maxSpeed, float minSize, float maxSize, Color color, float rate, float sortingFudge)
    {
        GameObject child = new GameObject(objectName);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = position;
        ParticleSystem particle = child.AddComponent<ParticleSystem>();
        particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particle.main;
        main.duration = 6.8f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = color;
        main.maxParticles = 400;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.rateOverTime = rate;
        ParticleSystem.ShapeModule shape = particle.shape;
        shape.enabled = false;

        ParticleSystemRenderer renderer = particle.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingFudge = -sortingFudge;
        renderer.maxParticleSize = 5f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return particle;
    }

    /// <summary>横長の箱の中から、上へ向けて出す。area は (横, 奥行き, 高さ)。</summary>
    private static void SetBox(ParticleSystem particle, Vector3 area)
    {
        ParticleSystem.ShapeModule shape = particle.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.scale = area;
    }

    private static void SetRepeatingBurst(ParticleSystem particle, int count, float interval)
    {
        ParticleSystem.EmissionModule emission = particle.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(1.2f, (short)count, (short)count, 2, interval) });
    }

    private static void SetFade(ParticleSystem particle, float start, float middle, float end)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(start, 0f), new GradientAlphaKey(middle, 0.18f), new GradientAlphaKey(middle, 0.7f), new GradientAlphaKey(end, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = particle.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }

    private static void SetStretch(ParticleSystem particle, float velocityScale, float lengthScale)
    {
        ParticleSystemRenderer renderer = particle.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = velocityScale;
        renderer.lengthScale = lengthScale;
    }

    private static void SetNoise(ParticleSystem particle, float strength, float frequency)
    {
        ParticleSystem.NoiseModule noise = particle.noise;
        noise.enabled = true;
        noise.strength = strength;
        noise.frequency = frequency;
    }

    /// <summary>漂うがれきと、床に落ちたがれきを置く。戻り値は漂う方の親。</summary>
    private static Transform BuildDebris(Transform parent)
    {
        Transform floating = new GameObject("FloatingDebris").transform;
        Transform rubble = new GameObject("Rubble").transform;
        floating.SetParent(parent, false);
        rubble.SetParent(parent, false);

        List<Mesh> meshes = new List<Mesh>();

        foreach (string guid in AssetDatabase.FindAssets("Mesh_WallDebris t:Mesh"))
        {
            meshes.Add(AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid)));
        }

        Material[] materials = { LoadMaterial("M_Block_Debris"), LoadMaterial("M_Tile") };
        Random random = new Random(DEBRIS_SEED);

        for (int i = 0; i < DEBRIS_COUNT; i++)
        {
            float z = Range(random, 7f, 26f);
            float side = i % 2 == 0 ? -1f : 1f;
            Vector3 position = new Vector3(side * Range(random, 0.14f, 0.5f) * (z + 5f), Range(random, 1.6f, 0.36f * (z + 5f) + 1f), z);
            CreateDebris(floating, meshes[i % meshes.Count], materials, position, Range(random, 0.6f, 2.3f), random);
        }

        for (int i = 0; i < RUBBLE_COUNT; i++)
        {
            float z = Range(random, 4f, 24f);
            float side = i % 2 == 0 ? -1f : 1f;
            float size = Range(random, 0.5f, 2.2f);
            CreateDebris(rubble, meshes[i % meshes.Count], materials, new Vector3(side * Range(random, 0.2f, 0.7f) * (z + 5f), size * 0.12f, z), size, random);
        }

        return floating;
    }

    private static void CreateDebris(Transform parent, Mesh mesh, Material[] materials, Vector3 position, float size, Random random)
    {
        GameObject piece = new GameObject(mesh.name);
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localRotation = Quaternion.Euler(Range(random, 0f, 360f), Range(random, 0f, 360f), Range(random, 0f, 360f));
        piece.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, mesh.bounds.size.magnitude));
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;

        Material[] slots = new Material[mesh.subMeshCount];

        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = materials[0];
        }

        piece.AddComponent<MeshRenderer>().sharedMaterials = slots;
    }

    private static Light[] BuildLights(Transform parent)
    {
        GameObject sun = GameObject.Find("DirectionalLight_Sun");

        if (sun != null)
        {
            // 手前から弱い光を当て、主人公の背中が真っ黒にならないようにする
            sun.transform.rotation = Quaternion.Euler(28f, 24f, 0f);
            Light fill = sun.GetComponent<Light>();
            fill.color = new Color(1f, 0.86f, 0.78f);
            fill.intensity = 0.4f;
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.25f, 0.17f, 0.16f);

        // 床の奥を炎の色に溶け込ませる
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.8f, 0.31f, 0.09f);
        RenderSettings.fogStartDistance = 12f;
        RenderSettings.fogEndDistance = 85f;

        Light left = CreateLight(parent, "FireLight_Left", new Vector3(-4.5f, 3f, 4.5f), 14f, 60f);
        Light right = CreateLight(parent, "FireLight_Right", new Vector3(4.5f, 3.4f, 4f), 14f, 60f);
        Light back = CreateLight(parent, "FireLight_Back", new Vector3(0f, 5f, 20f), 34f, 420f);
        return new[] { left, right, back };
    }

    private static Light CreateLight(Transform parent, string objectName, Vector3 position, float range, float intensity)
    {
        GameObject child = new GameObject(objectName);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = position;
        Light light = child.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.48f, 0.17f);
        light.range = range;
        light.intensity = intensity;
        return light;
    }

    // ---- 画面 ----

    private static void BuildCanvas(TitleUI titleUI, GameObject blast)
    {
        Transform canvas = titleUI.transform;

        for (int i = canvas.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(canvas.GetChild(i).gameObject);
        }

        TMP_FontAsset heading = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HEADING_FONT_PATH);
        StageInfo[] stages = CreateStageInfos();
        TMP_FontAsset body = GetOrCreateBodyFont(stages);

        RectTransform title = CreateStretch(canvas, "Title");
        RectTransform stageSelect = CreateStretch(canvas, "StageSelect");
        Button startButton = BuildTitle(title, titleUI, heading, body);
        Button firstStage = BuildStageSelect(stageSelect, titleUI, heading, body, stages, blast);
        stageSelect.gameObject.SetActive(false);

        SerializedObject serialized = new SerializedObject(titleUI);
        serialized.FindProperty("_firstSelectedButton").objectReferenceValue = startButton.gameObject;
        serialized.FindProperty("_titleButtonsRoot").objectReferenceValue = title.gameObject;
        serialized.FindProperty("_stageSelectRoot").objectReferenceValue = stageSelect.gameObject;
        serialized.FindProperty("_firstStageButton").objectReferenceValue = firstStage.gameObject;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Button BuildTitle(RectTransform root, TitleUI titleUI, TMP_FontAsset heading, TMP_FontAsset body)
    {
        RectTransform logo = CreateRect(root, "Logo", 62f, 44f, 1500f, 260f);
        Image logoImage = logo.gameObject.AddComponent<Image>();
        logoImage.sprite = LoadSprite(LOGO_PATH);
        logoImage.preserveAspect = true;
        logoImage.raycastTarget = false;
        CanvasGroup logoGroup = logo.gameObject.AddComponent<CanvasGroup>();

        RectTransform tagline = CreateRect(root, "Tagline", 92f, 306f, 640f, 62f);
        AddImage(tagline, DarkColor);
        CreateText(tagline, "Label", body, TAGLINE, 30f, Color.white, TextAlignmentOptions.Center, true);
        CanvasGroup taglineGroup = tagline.gameObject.AddComponent<CanvasGroup>();

        RectTransform menu = CreateRect(root, "Menu", 92f, 0f, 510f, 216f);
        menu.anchorMin = Vector2.zero;
        menu.anchorMax = Vector2.zero;
        menu.pivot = Vector2.zero;
        menu.anchoredPosition = new Vector2(92f, 92f);
        CanvasGroup menuGroup = menu.gameObject.AddComponent<CanvasGroup>();

        Button start = CreateTitleButton(menu, "StartButton", "START", 0f, 108f, 50f, heading);
        Button quit = CreateTitleButton(menu, "QuitButton", "QUIT", 126f, 90f, 38f, heading);
        UnityEventTools.AddPersistentListener(start.onClick, titleUI.OnOpenStageSelect);
        UnityEventTools.AddPersistentListener(quit.onClick, titleUI.OnQuit);
        SetNavigation(start, quit, quit, null, null);
        SetNavigation(quit, start, start, null, null);

        Image flash = CreateFlash(root);

        TitleScreenView view = root.gameObject.AddComponent<TitleScreenView>();
        SerializedObject serialized = new SerializedObject(view);
        serialized.FindProperty("_logo").objectReferenceValue = logo;
        serialized.FindProperty("_logoGroup").objectReferenceValue = logoGroup;
        serialized.FindProperty("_taglineGroup").objectReferenceValue = taglineGroup;
        serialized.FindProperty("_menu").objectReferenceValue = menu;
        serialized.FindProperty("_menuGroup").objectReferenceValue = menuGroup;
        serialized.FindProperty("_flash").objectReferenceValue = flash;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return start;
    }

    private static Button BuildStageSelect(RectTransform root, TitleUI titleUI, TMP_FontAsset heading, TMP_FontAsset body, StageInfo[] stages, GameObject blast)
    {
        StageSelectView view = root.gameObject.AddComponent<StageSelectView>();
        SerializedObject serialized = new SerializedObject(view);

        AddImage(CreateStretch(root, "Background"), MapBackColor).raycastTarget = true;
        GridGraphic grid = CreateStretch(root, "Grid").gameObject.AddComponent<GridGraphic>();
        grid.color = new Color(CyanColor.r, CyanColor.g, CyanColor.b, 0.09f);
        grid.raycastTarget = false;

        RectTransform header = CreateRect(root, "Header", 96f, 58f, 800f, 80f);
        CreateText(header, "Label", heading, "STAGE SELECT", 62f, Color.white, TextAlignmentOptions.Left, true);

        // 建物をつなぐ点線。点は地図の左上を原点にして置く
        RectTransform pathRect = CreateRect(root, "Path", 0f, 0f, 0f, 0f);
        MapPathGraphic path = pathRect.gameObject.AddComponent<MapPathGraphic>();
        path.color = CyanColor;
        path.raycastTarget = false;
        SerializedObject serializedPath = new SerializedObject(path);
        SerializedProperty points = serializedPath.FindProperty("_points");
        points.arraySize = stages.Length;

        for (int i = 0; i < stages.Length; i++)
        {
            points.GetArrayElementAtIndex(i).vector2Value = new Vector2(stages[i].Position.x, -stages[i].Position.y);
        }

        serializedPath.ApplyModifiedPropertiesWithoutUndo();

        SerializedProperty entries = serialized.FindProperty("_stages");
        entries.arraySize = stages.Length;
        Button[] buttons = new Button[stages.Length];

        // 手前 (Stage1) が最後に描かれるように、奥から作る
        for (int i = stages.Length - 1; i >= 0; i--)
        {
            buttons[i] = BuildStage(root, stages[i], heading, entries.GetArrayElementAtIndex(i));
        }

        RectTransform reticle = CreateRect(root, "Reticle", 0f, 0f, 300f, 300f);
        reticle.pivot = new Vector2(0.5f, 0.5f);
        ReticleGraphic reticleGraphic = reticle.gameObject.AddComponent<ReticleGraphic>();
        reticleGraphic.color = Color.white;
        reticleGraphic.raycastTarget = false;

        Button back = BuildPanel(root, serialized, heading, body);
        UnityEventTools.AddPersistentListener(back.onClick, view.OnBack);

        for (int i = 0; i < buttons.Length; i++)
        {
            Button next = i + 1 < buttons.Length ? buttons[i + 1] : back;
            Button previous = i > 0 ? buttons[i - 1] : back;
            SetNavigation(buttons[i], next, previous, previous, next);
        }

        SetNavigation(back, buttons[buttons.Length - 1], buttons[0], buttons[buttons.Length - 1], buttons[0]);

        serialized.FindProperty("_titleUI").objectReferenceValue = titleUI;
        serialized.FindProperty("_path").objectReferenceValue = path;
        serialized.FindProperty("_reticle").objectReferenceValue = reticle;
        serialized.FindProperty("_flash").objectReferenceValue = CreateFlash(root);
        SetArray(serialized.FindProperty("_hiddenWhileOpen"), new Object[] { blast });
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return buttons[0];
    }

    private static Button BuildStage(RectTransform root, StageInfo stage, TMP_FontAsset heading, SerializedProperty entry)
    {
        const float LABEL_WIDTH = 270f;
        const float LABEL_HEIGHT = 74f;

        RectTransform button = CreateRect(root, stage.ObjectName, stage.Position.x - LABEL_WIDTH * 0.5f, stage.Position.y + stage.LabelOffset, LABEL_WIDTH, LABEL_HEIGHT);
        button.pivot = new Vector2(0.5f, 0.5f);
        button.anchoredPosition = new Vector2(stage.Position.x, -(stage.Position.y + stage.LabelOffset + LABEL_HEIGHT * 0.5f));

        RectTransform buildingRect = CreateCentered(button, "Building", new Vector2(0f, stage.LabelOffset + LABEL_HEIGHT * 0.5f), stage.ReticleSize * 0.85f);
        IsoBuildingGraphic building = buildingRect.gameObject.AddComponent<IsoBuildingGraphic>();
        SetBoxes(building, stage.Boxes);

        RectTransform anchor = CreateCentered(button, "ReticleAnchor", new Vector2(0f, stage.LabelOffset + LABEL_HEIGHT * 0.5f + stage.ReticleHeight), stage.ReticleSize);

        RectTransform label = CreateStretch(button, "Label");
        CanvasGroup labelGroup = label.gameObject.AddComponent<CanvasGroup>();
        AddImage(CreateStretch(label, "Border"), CyanColor);
        RectTransform back = CreateStretch(label, "Back");
        back.offsetMin = new Vector2(3f, 3f);
        back.offsetMax = new Vector2(-3f, -3f);
        Image backImage = AddImage(back, MapBackColor);
        backImage.raycastTarget = true;
        TMP_Text text = CreateText(label, "Text", heading, stage.Label, 34f, Color.white, TextAlignmentOptions.Center, true);

        RectTransform clearMark = CreateCentered(label, "ClearMark", new Vector2(0f, -LABEL_HEIGHT * 0.5f - 24f), new Vector2(LABEL_WIDTH, 36f));
        CreateText(clearMark, "Text", heading, CLEAR_LABEL, 26f, OrangeColor, TextAlignmentOptions.Center, true);

        Button component = AddButton(button, backImage, text, MapBackColor, Color.white, CyanColor, MapBackColor);

        entry.FindPropertyRelative("SceneName").stringValue = stage.SceneName;
        entry.FindPropertyRelative("Button").objectReferenceValue = component;
        entry.FindPropertyRelative("Building").objectReferenceValue = building;
        entry.FindPropertyRelative("Label").objectReferenceValue = labelGroup;
        entry.FindPropertyRelative("ReticleAnchor").objectReferenceValue = anchor;
        entry.FindPropertyRelative("Photo").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(stage.PhotoPath);
        entry.FindPropertyRelative("Title").stringValue = stage.Title;
        entry.FindPropertyRelative("ClearMark").objectReferenceValue = clearMark.gameObject;
        return component;
    }

    /// <summary>右側の写真と情報。戻り値は BACK ボタン。</summary>
    private static Button BuildPanel(RectTransform root, SerializedObject serialized, TMP_FontAsset heading, TMP_FontAsset body)
    {
        RectTransform panel = CreateRect(root, "Panel", 0f, 0f, 660f, 0f);
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 0.5f);
        panel.sizeDelta = new Vector2(660f, 0f);
        panel.anchoredPosition = Vector2.zero;
        AddImage(panel, PanelColor);
        CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();

        RectTransform mask = CreateRect(panel, "PhotoFrame", 0f, 0f, 660f, 420f);
        mask.gameObject.AddComponent<RectMask2D>();
        RectTransform photoRect = CreateCentered(mask, "Photo", Vector2.zero, new Vector2(746.7f, 420f));
        RawImage photo = photoRect.gameObject.AddComponent<RawImage>();
        photo.raycastTarget = false;

        RectTransform[] bars = new RectTransform[4];

        for (int i = 0; i < bars.Length; i++)
        {
            bars[i] = CreateCentered(mask, $"NoiseBar_{i + 1}", new Vector2(0f, i * 60f - 90f), new Vector2(760f, 12f));
            AddImage(bars[i], i % 2 == 0 ? new Color(0.37f, 0.91f, 1f, 0.55f) : new Color(0f, 0f, 0f, 0.7f));
            bars[i].gameObject.SetActive(false);
        }

        RectTransform info = CreateStretch(panel, "Info");
        CanvasGroup infoGroup = info.gameObject.AddComponent<CanvasGroup>();
        TMP_Text title = CreateText(CreateRect(info, "Title", 48f, 452f, 340f, 68f), "Label", body, string.Empty, 48f, Color.white, TextAlignmentOptions.Left, true);
        TMP_Text limit = CreateInfoRow(info, "Limit", LIMIT_LABEL, 548f, 44f, body, heading);
        TMP_Text subTarget = CreateInfoRow(info, "SubTarget", SUB_TARGET_LABEL, 622f, 44f, body, heading);
        AddImage(CreateRect(info, "Line", 48f, 706f, 564f, 2f), new Color(CyanColor.r, CyanColor.g, CyanColor.b, 0.35f));

        RectTransform cleared = CreateStretch(info, "Cleared");
        RectTransform badge = CreateRect(cleared, "Badge", 420f, 458f, 192f, 56f);
        AddImage(badge, OrangeColor);
        CreateText(badge, "Label", heading, CLEAR_LABEL, 30f, DarkColor, TextAlignmentOptions.Center, true);
        TMP_Text rank = CreateInfoRow(cleared, "Rank", RANK_LABEL, 726f, 72f, body, heading);
        TMP_Text bestTime = CreateInfoRow(cleared, "BestTime", BEST_TIME_LABEL, 816f, 44f, body, heading);

        RectTransform notCleared = CreateStretch(info, "NotCleared");
        CreateText(CreateRect(notCleared, "Label", 48f, 740f, 564f, 60f), "Label", body, NOT_CLEARED_LABEL, 32f, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.Left, true);

        RectTransform back = CreateRect(panel, "BackButton", 48f, 920f, 564f, 88f);
        back.pivot = new Vector2(0.5f, 0.5f);
        back.anchoredPosition += new Vector2(282f, -44f);
        AddImage(CreateStretch(back, "Border"), CyanColor);
        RectTransform fill = CreateStretch(back, "Back");
        fill.offsetMin = new Vector2(3f, 3f);
        fill.offsetMax = new Vector2(-3f, -3f);
        Image fillImage = AddImage(fill, PanelColor);
        fillImage.raycastTarget = true;
        TMP_Text backText = CreateText(back, "Text", heading, "BACK", 34f, Color.white, TextAlignmentOptions.Center, true);
        Button button = AddButton(back, fillImage, backText, PanelColor, Color.white, CyanColor, MapBackColor);
        SetScale(button, 1.03f);

        serialized.FindProperty("_panel").objectReferenceValue = panel;
        serialized.FindProperty("_panelGroup").objectReferenceValue = group;
        serialized.FindProperty("_photo").objectReferenceValue = photo;
        SetArray(serialized.FindProperty("_noiseBars"), bars);
        serialized.FindProperty("_titleText").objectReferenceValue = title;
        serialized.FindProperty("_limitText").objectReferenceValue = limit;
        serialized.FindProperty("_subTargetText").objectReferenceValue = subTarget;
        serialized.FindProperty("_infoGroup").objectReferenceValue = infoGroup;
        serialized.FindProperty("_clearedRoot").objectReferenceValue = cleared.gameObject;
        serialized.FindProperty("_notClearedRoot").objectReferenceValue = notCleared.gameObject;
        serialized.FindProperty("_rankText").objectReferenceValue = rank;
        serialized.FindProperty("_bestTimeText").objectReferenceValue = bestTime;
        return button;
    }

    /// <summary>左に名前、右に値を並べた 1 行を作る。戻り値は値の文字。</summary>
    private static TMP_Text CreateInfoRow(Transform parent, string objectName, string label, float top, float valueSize, TMP_FontAsset body, TMP_FontAsset heading)
    {
        RectTransform row = CreateRect(parent, objectName, 48f, top, 564f, Mathf.Max(60f, valueSize * 1.15f));
        CreateText(row, "Label", body, label, 30f, CyanColor, TextAlignmentOptions.Left, true);
        return CreateText(row, "Value", heading, string.Empty, valueSize, Color.white, TextAlignmentOptions.Right, true);
    }

    // ---- ステージの中身 ----

    private static StageInfo[] CreateStageInfos()
    {
        return new[]
        {
            new StageInfo
            {
                ObjectName = "1-1Button", Label = "STAGE 1", SceneName = "Sc_tutorial", PhotoPath = TEXTURE_FOLDER + "T_Stage_01.png",
                Title = "ステージ1",
                Position = new Vector2(270f, 800f), ReticleSize = new Vector2(260f, 220f), ReticleHeight = 18f, LabelOffset = 104f,
                Boxes = new[]
                {
                    CreateBox(0f, 0f, 0f, 4f, 0.3f, 4f),
                    CreateBox(0.5f, 0.3f, 0.4f, 1.4f, 1.9f, 1.4f),
                    CreateBox(0.5f, 0.3f, 1.8f, 2.8f, 1.1f, 1.7f),
                },
            },
            new StageInfo
            {
                ObjectName = "1-2Button", Label = "STAGE 2", SceneName = "Sc_Ship", PhotoPath = TEXTURE_FOLDER + "T_Stage_02.png",
                Title = "ステージ2",
                Position = new Vector2(620f, 590f), ReticleSize = new Vector2(360f, 290f), ReticleHeight = 26f, LabelOffset = 146f,
                Boxes = new[]
                {
                    CreateBox(0f, 0f, 0f, 3.4f, 0.3f, 7.4f),
                    CreateBox(0.5f, 0.3f, 0.4f, 2.4f, 1.9f, 1.3f),
                    CreateBox(0.5f, 0.3f, 1.7f, 2.4f, 1.2f, 4.2f),
                    CreateBox(1f, 1.5f, 2.4f, 1.3f, 1f, 1.5f),
                    CreateBox(1f, 0.3f, 5.9f, 1.4f, 0.8f, 1f),
                },
            },
            new StageInfo
            {
                ObjectName = "1-3Button", Label = "STAGE 3", SceneName = "Sc_Hangar", PhotoPath = TEXTURE_FOLDER + "T_Stage_03.png",
                Title = "ステージ3",
                Position = new Vector2(1000f, 400f), ReticleSize = new Vector2(390f, 370f), ReticleHeight = 52f, LabelOffset = 158f,
                Boxes = new[]
                {
                    CreateBox(0f, 0f, 0f, 6f, 0.3f, 6f),
                    CreateBox(0.5f, 0.3f, 0.5f, 5f, 1.8f, 5f),
                    CreateBox(0.9f, 2.1f, 0.9f, 3.6f, 1.6f, 3.6f),
                    CreateBox(1.3f, 3.7f, 1.3f, 1.3f, 1.3f, 1.3f),
                },
            },
        };
    }

    private static IsoBuildingGraphic.Box CreateBox(float x, float y, float z, float width, float height, float depth)
    {
        return new IsoBuildingGraphic.Box { Position = new Vector3(x, y, z), Size = new Vector3(width, height, depth) };
    }

    private static void SetBoxes(IsoBuildingGraphic building, IsoBuildingGraphic.Box[] boxes)
    {
        SerializedObject serialized = new SerializedObject(building);
        SerializedProperty array = serialized.FindProperty("_boxes");
        array.arraySize = boxes.Length;

        for (int i = 0; i < boxes.Length; i++)
        {
            array.GetArrayElementAtIndex(i).FindPropertyRelative("Position").vector3Value = boxes[i].Position;
            array.GetArrayElementAtIndex(i).FindPropertyRelative("Size").vector3Value = boxes[i].Size;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---- UI の部品 ----

    private static Button CreateTitleButton(RectTransform menu, string objectName, string label, float top, float height, float fontSize, TMP_FontAsset font)
    {
        RectTransform rect = CreateRect(menu, objectName, 0f, top, 510f, height);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, -(top + height * 0.5f));
        Color normal = new Color(DarkColor.r, DarkColor.g, DarkColor.b, 0.85f);
        Image image = AddImage(rect, normal);
        image.raycastTarget = true;
        TMP_Text text = CreateText(rect, "Label", font, label, fontSize, Color.white, TextAlignmentOptions.Left, true);
        text.margin = new Vector4(42f, 0f, 0f, 0f);
        Button button = AddButton(rect, image, text, normal, Color.white, OrangeColor, DarkColor);
        SetScale(button, 1.05f);
        return button;
    }

    private static Button AddButton(RectTransform rect, Graphic background, TMP_Text label, Color normal, Color normalLabel, Color selected, Color selectedLabel)
    {
        Button button = rect.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = background;
        rect.gameObject.AddComponent<SelectableScaler>();

        SerializedObject swap = new SerializedObject(rect.gameObject.AddComponent<SelectableColorSwap>());
        swap.FindProperty("_background").objectReferenceValue = background;
        swap.FindProperty("_label").objectReferenceValue = label;
        swap.FindProperty("_normalBackgroundColor").colorValue = normal;
        swap.FindProperty("_normalLabelColor").colorValue = normalLabel;
        swap.FindProperty("_selectedBackgroundColor").colorValue = selected;
        swap.FindProperty("_selectedLabelColor").colorValue = selectedLabel;
        swap.ApplyModifiedPropertiesWithoutUndo();
        return button;
    }

    private static void SetScale(Button button, float scale)
    {
        SerializedObject serialized = new SerializedObject(button.GetComponent<SelectableScaler>());
        serialized.FindProperty("_selectedScale").floatValue = scale;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetNavigation(Button button, Button up, Button down, Button left, Button right)
    {
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down,
            selectOnLeft = left,
            selectOnRight = right,
        };
    }

    private static Image CreateFlash(RectTransform root)
    {
        return AddImage(CreateStretch(root, "Flash"), new Color(1f, 0.86f, 0.6f, 0f));
    }

    private static TMP_Text CreateText(Transform parent, string objectName, TMP_FontAsset font, string content, float size, Color color, TextAlignmentOptions alignment, bool isBold)
    {
        TextMeshProUGUI text = CreateStretch(parent, objectName).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = isBold ? FontStyles.Bold : FontStyles.Normal;
        text.raycastTarget = false;
        return text;
    }

    private static Image AddImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>親の左上から測った位置に置く。</summary>
    private static RectTransform CreateRect(Transform parent, string objectName, float left, float top, float width, float height)
    {
        RectTransform rect = CreateTransform(parent, objectName);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(left, -top);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static RectTransform CreateCentered(Transform parent, string objectName, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateTransform(parent, objectName);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform CreateStretch(Transform parent, string objectName)
    {
        RectTransform rect = CreateTransform(parent, objectName);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static RectTransform CreateTransform(Transform parent, string objectName)
    {
        GameObject child = new GameObject(objectName, typeof(RectTransform));
        child.layer = parent.gameObject.layer;
        child.transform.SetParent(parent, false);
        return (RectTransform)child.transform;
    }

    // ---- 素材 ----

    /// <summary>
    /// 日本語の文章用のフォント。使う文字だけを入れて固定してあるので、開いただけで中身が変わることが無い。
    /// 入っていない文字は、もとからある NotoSansJP のフォントで表示する。
    /// </summary>
    private static TMP_FontAsset GetOrCreateBodyFont(StageInfo[] stages)
    {
        TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);

        string characters = TAGLINE + LIMIT_LABEL + SUB_TARGET_LABEL + RANK_LABEL + BEST_TIME_LABEL + NOT_CLEARED_LABEL + "0123456789SABC-:";

        foreach (StageInfo stage in stages)
        {
            characters += stage.Title;
        }

        if (existing != null)
        {
            if (existing.HasCharacters(characters))
            {
                return existing;
            }

            // 文章を変えて文字が足りなくなったときは作り直す
            AssetDatabase.DeleteAsset(FONT_PATH);
        }

        TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(FONT_SOURCE_PATH, 0, 72, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
        font.name = "NotoSansJP-Title SDF";

        if (!font.TryAddCharacters(characters, out string missing))
        {
            Debug.LogWarning($"[{nameof(TitleScreenSetupMenu)}] フォントに入らなかった文字: {missing}");
        }

        font.atlasPopulationMode = AtlasPopulationMode.Static;
        font.fallbackFontAssetTable = new List<TMP_FontAsset> { AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_FALLBACK_PATH) };

        AssetDatabase.CreateAsset(font, FONT_PATH);
        font.atlasTexture.name = font.name + " Atlas";
        font.material.name = font.name + " Material";
        AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
        AssetDatabase.AddObjectToAsset(font.material, font);
        AssetDatabase.SaveAssets();
        return font;
    }

    private static Sprite LoadSprite(string path)
    {
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);

        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Material LoadMaterial(string materialName)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_FOLDER + materialName + ".mat");
    }

    private static void SetArray(SerializedProperty property, IReadOnlyList<Object> values)
    {
        property.arraySize = values.Count;

        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static Transform FindChild(Transform root, string objectName)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == objectName)
            {
                return child;
            }
        }

        return null;
    }

    private static void DestroyChild(Transform parent, string objectName)
    {
        Transform child = parent.Find(objectName);

        if (child != null)
        {
            Object.DestroyImmediate(child.gameObject);
        }
    }

    private static Bounds GetBounds(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        Bounds bounds = renderers[0].bounds;

        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        return bounds;
    }

    private static float Range(Random random, float min, float max)
    {
        return Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
