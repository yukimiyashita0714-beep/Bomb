using UnityEditor;
using UnityEngine;

/// <summary>
/// Sc_Ship_Explosion 用の爆発エフェクトを作るエディタ拡張。引いた全体の画面から見て、熱く大きく見えるようにしてある。
/// 素材とプレハブは無いときだけ作り、あれば上書きしない (手で調整した物を残すため)。作り直すときは先に消す。
/// </summary>
public static class ShipExplosionVfxBuilder
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>本爆発のプレハブが等倍で想定している半径 (m)。</summary>
    public const float MAIN_BASE_RADIUS = 60f;

    /// <summary>サブの爆発のプレハブが等倍で想定している半径 (m)。</summary>
    public const float SUB_BASE_RADIUS = 10f;

    private const string MAIN_PREFAB_PATH = "Assets/_Project/Prefabs/Vfx_ShipExplosion_Main.prefab";
    private const string SUB_PREFAB_PATH = "Assets/_Project/Prefabs/Vfx_ShipExplosion_Sub.prefab";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/";
    private const string TEXTURE_FOLDER = "Assets/_Project/Textures/";
    private const string ADDITIVE_SOURCE_PATH = MATERIAL_FOLDER + "M_Vfx_Explosion_Fire.mat";
    private const string ALPHA_SOURCE_PATH = MATERIAL_FOLDER + "M_Vfx_Explosion_Smoke.mat";

    /// <summary>炎が黒煙に変わる連番画像の、縦と横のコマ数。</summary>
    private const int SHEET_TILES = 8;

    /// <summary>連番のうち、ここから先はほとんど煙だけになる (0〜1)。</summary>
    private const float SMOKE_START_RATIO = 0.55f;

    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>本爆発。閃光 → 何段にも膨らむ炎 → 衝撃波と火柱 → 火花と燃える破片 → 残る黒煙と残り火。</summary>
    public static GameObject GetOrCreateMain()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(MAIN_PREFAB_PATH);

        if (existing != null)
        {
            return existing;
        }

        var root = new GameObject("Vfx_ShipExplosion_Main");
        Transform parent = root.transform;

        AddFlash(parent, 210f, 0.45f, new Color(1f, 0.44f, 0.17f, 0.95f));
        AddGlow(parent, 210f, 2.4f, new Color(1f, 0.32f, 0.07f, 0.7f));

        // 少しずつ遅れて外側が膨らむと、何度も燃え広がって見える
        AddFire(parent, "Fire_01", 14, 0f, 8f, 12f, 30f, 34f, 50f, 1.7f, 2.4f);
        AddFire(parent, "Fire_02", 22, 0.12f, 24f, 16f, 40f, 32f, 50f, 1.9f, 2.8f);
        AddFire(parent, "Fire_03", 28, 0.28f, 38f, 18f, 46f, 26f, 44f, 1.9f, 3f);

        AddPillar(parent);
        AddRing(parent, "ShockRing_01", 0f, 320f, 1.4f, new Color(1f, 0.5f, 0.22f, 0.95f));
        AddRing(parent, "ShockRing_02", 0.18f, 230f, 1.7f, new Color(1f, 0.28f, 0.06f, 0.7f));
        AddDustWave(parent);
        AddSparks(parent, 260, 35f, 110f, 0.35f, 0.9f, 1.2f, 2.6f, 1.6f);
        AddBurningChunks(parent, 34);
        AddLingeringSmoke(parent);
        AddFloorFires(parent);

        return SavePrefab(root, MAIN_PREFAB_PATH);
    }

    /// <summary>サブの爆発と誘爆。本爆発より小さく短い。</summary>
    public static GameObject GetOrCreateSub()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(SUB_PREFAB_PATH);

        if (existing != null)
        {
            return existing;
        }

        var root = new GameObject("Vfx_ShipExplosion_Sub");
        Transform parent = root.transform;

        AddFlash(parent, 28f, 0.22f, new Color(1f, 0.44f, 0.17f, 0.85f));
        AddGlow(parent, 34f, 1.1f, new Color(1f, 0.32f, 0.07f, 0.6f));
        AddFire(parent, "Fire_01", 8, 0f, 1.5f, 2f, 6f, 8f, 12f, 1.2f, 1.8f);
        AddFire(parent, "Fire_02", 9, 0.1f, 4f, 3f, 8f, 7f, 11f, 1.3f, 2.1f);
        AddSparks(parent, 45, 10f, 32f, 0.12f, 0.3f, 0.6f, 1.4f, 1.2f);

        return SavePrefab(root, SUB_PREFAB_PATH);
    }

    /// <summary>屋根を抜けて外へ漏れる、タメの光。長さは再生時に FinalExplosionDirector が合わせる。</summary>
    public static ParticleSystem CreateChargeGlow(Transform root)
    {
        ParticleSystem halo = CreateSystem(root, "Vfx_ShipChargeGlow", GetFlareMaterial(), 30f);
        SetMain(halo, 1.7f, 1.7f, 0f, 0f, 78f, 78f, new Color(1f, 0.42f, 0.13f, 1f));
        SetBurst(halo, 1, 0f);
        SetGrowth(halo, 0.08f, 1f);
        SetFade(halo, 0.15f, 1f, 1f);
        ParticleSystem.RotationOverLifetimeModule haloRotation = halo.rotationOverLifetime;
        haloRotation.enabled = true;
        haloRotation.z = 0.5f;

        // 空へ伸びる太い光の柱と、天井のすき間から漏れる細い光
        AddBeam(halo.transform, "Beam_Core", 1, 0f, 14f, 120f, new Color(1f, 0.6f, 0.28f, 0.9f));
        AddBeam(halo.transform, "Beam_Wide", 1, 0f, 34f, 95f, new Color(1f, 0.36f, 0.1f, 0.5f));
        AddBeam(halo.transform, "Beam_Leaks", 20, 180f, 6f, 62f, new Color(1f, 0.5f, 0.2f, 0.7f));

        ParticleSystem bloom = CreateSystem(halo.transform, "Bloom", GetSoftGlowMaterial(), 28f);
        SetMain(bloom, 1.7f, 1.7f, 0f, 0f, 110f, 110f, new Color(1f, 0.32f, 0.07f, 0.85f));
        SetBurst(bloom, 1, 0f);
        SetGrowth(bloom, 0.1f, 1f);
        SetFade(bloom, 0f, 0.8f, 1f);

        SetPlayOnAwake(halo, false);
        return halo;
    }

    /// <summary>マップの上を通って、メインへ吸い込まれていく光の筋。</summary>
    public static ParticleSystem CreateChargeGather(Transform root)
    {
        ParticleSystem particle = CreateSystem(root, "Vfx_ShipChargeGather", GetFlareMaterial(), 20f);
        SetMain(particle, 0.75f, 0.75f, -62f, -62f, 0.7f, 1.5f, new Color(1f, 0.62f, 0.3f, 1f));

        ParticleSystem.MainModule main = particle.main;
        main.loop = true;
        main.maxParticles = 600;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.rateOverTime = 220f;

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 48f;
        shape.radiusThickness = 0.1f;

        SetFade(particle, 0f, 1f, 1f);
        SetStretch(particle, 0.09f, 1f);
        SetPlayOnAwake(particle, false);
        return particle;
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private static void AddFlash(Transform parent, float size, float seconds, Color color)
    {
        ParticleSystem flash = CreateSystem(parent, "Flash", GetFlareMaterial(), 60f);
        SetMain(flash, seconds, seconds, 0f, 0f, size, size, color);
        SetBurst(flash, 2, 0f);
        SetGrowth(flash, 0.55f, 1.15f);
        SetFade(flash, 1f, 0.6f, 0f);
    }

    /// <summary>炎のまわりの空気が赤く照らされて見える、やわらかい光。</summary>
    private static void AddGlow(Transform parent, float size, float seconds, Color color)
    {
        ParticleSystem glow = CreateSystem(parent, "Glow", GetSoftGlowMaterial(), 50f);
        SetMain(glow, seconds, seconds, 0f, 0f, size, size, color);
        SetBurst(glow, 1, 0f);
        SetGrowth(glow, 0.6f, 1.2f);
        SetFade(glow, 1f, 0.7f, 0f);
    }

    private static void AddFire(Transform parent, string fireName, int count, float delay, float radius, float minSpeed, float maxSpeed, float minSize, float maxSize, float minLife, float maxLife)
    {
        ParticleSystem fire = CreateSystem(parent, fireName, GetFireballMaterial(), 0f);
        SetMain(fire, minLife, maxLife, minSpeed, maxSpeed, minSize, maxSize, Color.white);
        SetBurst(fire, count, delay);
        SetShape(fire, ParticleSystemShapeType.Hemisphere, radius);
        SetSheet(fire, 0f, 1f);
        SetGrowth(fire, 0.75f, 1.35f);
        SetDrag(fire, maxSpeed * 0.12f);
        SetSpin(fire, 0.35f);
        SetRise(fire, minSize * 0.12f);
    }

    /// <summary>まっすぐ上へ吹き上がる火柱。</summary>
    private static void AddPillar(Transform parent)
    {
        ParticleSystem pillar = CreateSystem(parent, "FirePillar", GetFireballMaterial(), -5f);
        SetMain(pillar, 1.6f, 2.6f, 30f, 58f, 16f, 28f, Color.white);

        ParticleSystem.MainModule main = pillar.main;
        main.duration = 1.1f;

        ParticleSystem.EmissionModule emission = pillar.emission;
        emission.rateOverTime = 26f;

        SetCone(pillar, 9f, 5f);
        SetSheet(pillar, 0f, 1f);
        SetGrowth(pillar, 0.6f, 1.5f);
        SetDrag(pillar, 6f);
        SetSpin(pillar, 0.4f);
    }

    /// <summary>マップの上を走っていく衝撃波の輪。</summary>
    private static void AddRing(Transform parent, string ringName, float delay, float size, float seconds, Color color)
    {
        ParticleSystem ring = CreateSystem(parent, ringName, GetAdditiveMaterial("M_Vfx_Ship_Ring", "T_Vfx_ShockRing", 1.15f), 10f);
        SetMain(ring, seconds, seconds, 0f, 0f, size, size, color);
        SetBurst(ring, 1, delay);
        SetFade(ring, 1f, 0.55f, 0f);

        ParticleSystem.SizeOverLifetimeModule growth = ring.sizeOverLifetime;
        growth.enabled = true;
        growth.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.03f, 0f, 2.2f),
            new Keyframe(1f, 1f, 0.35f, 0f)));

        ring.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
    }

    /// <summary>衝撃波に押されて、床の上を外へ広がる煙。</summary>
    private static void AddDustWave(Transform parent)
    {
        ParticleSystem dust = CreateSystem(parent, "DustWave", GetFireballMaterial(), 5f);
        SetMain(dust, 1.6f, 2.8f, 45f, 75f, 9f, 17f, new Color(0.85f, 0.72f, 0.62f, 0.55f));
        SetBurst(dust, 64, 0.08f);

        ParticleSystem.ShapeModule shape = dust.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.radius = 10f;
        shape.radiusThickness = 0.2f;

        SetSheet(dust, SMOKE_START_RATIO, 1f);
        SetGrowth(dust, 0.6f, 2f);
        SetDrag(dust, 9f);
        SetSpin(dust, 0.5f);
    }

    private static void AddSparks(Transform parent, int count, float minSpeed, float maxSpeed, float minSize, float maxSize, float minLife, float maxLife, float gravity)
    {
        ParticleSystem sparks = CreateSystem(parent, "Sparks", GetFlareMaterial(), 20f);
        SetMain(sparks, minLife, maxLife, minSpeed, maxSpeed, minSize, maxSize, new Color(1f, 0.66f, 0.3f, 1f));
        ParticleSystem.MainModule main = sparks.main;
        main.gravityModifier = gravity;

        SetBurst(sparks, count, 0f);
        SetShape(sparks, ParticleSystemShapeType.Hemisphere, minSize * 4f);
        SetFade(sparks, 1f, 1f, 0f);
        SetStretch(sparks, 0.07f, 1.5f);
    }

    /// <summary>尾を引いて飛び、弧を描いて落ちていく燃える破片。</summary>
    private static void AddBurningChunks(Transform parent, int count)
    {
        ParticleSystem chunks = CreateSystem(parent, "BurningChunks", GetFlareMaterial(), 15f);
        SetMain(chunks, 2f, 3.6f, 26f, 52f, 1.6f, 3f, new Color(1f, 0.55f, 0.2f, 1f));
        ParticleSystem.MainModule main = chunks.main;
        main.gravityModifier = 2.6f;

        SetBurst(chunks, count, 0.05f);
        SetCone(chunks, 52f, 8f);
        SetFade(chunks, 1f, 1f, 0f);

        ParticleSystem.TrailModule trails = chunks.trails;
        trails.enabled = true;
        trails.lifetime = 0.2f;
        trails.minVertexDistance = 0.8f;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.55f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        trails.inheritParticleColor = true;
        trails.colorOverTrail = CreateGradient(new Color(1f, 0.8f, 0.5f), new Color(1f, 0.25f, 0.05f), 0.9f, 0.4f, 0f, 0f);
        chunks.GetComponent<ParticleSystemRenderer>().trailMaterial = GetAdditiveMaterial("M_Vfx_Ship_Trail", null, 1.4f);
    }

    /// <summary>爆発のあとに立ちのぼる黒煙。壊れていくマップを隠しすぎないよう、薄めにしてある。</summary>
    private static void AddLingeringSmoke(Transform parent)
    {
        ParticleSystem smoke = CreateSystem(parent, "LingeringSmoke", GetFireballMaterial(), 8f);
        SetMain(smoke, 4f, 6.5f, 7f, 16f, 28f, 46f, new Color(0.7f, 0.6f, 0.55f, 0.75f));

        ParticleSystem.MainModule main = smoke.main;
        main.duration = 4.5f;
        main.startDelay = 0.9f;

        ParticleSystem.EmissionModule emission = smoke.emission;
        emission.rateOverTime = 9f;

        SetCone(smoke, 28f, 26f);
        SetSheet(smoke, SMOKE_START_RATIO, 1f);
        SetGrowth(smoke, 0.6f, 1.6f);
        SetSpin(smoke, 0.2f);
    }

    /// <summary>吹き飛んだあとの床に残る火。メインの前に広がるマップ全体に散らばる。</summary>
    private static void AddFloorFires(Transform parent)
    {
        ParticleSystem fires = CreateSystem(parent, "FloorFires", GetFireballMaterial(), 0f);
        SetMain(fires, 1.6f, 3f, 1f, 4f, 8f, 17f, Color.white);

        ParticleSystem.MainModule main = fires.main;
        main.duration = 7f;
        main.startDelay = 1.3f;

        ParticleSystem.EmissionModule emission = fires.emission;
        emission.rateOverTime = 20f;

        ParticleSystem.ShapeModule shape = fires.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.position = new Vector3(0f, -7f, -48f);
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.scale = new Vector3(64f, 100f, 1f);

        SetSheet(fires, 0.08f, 0.8f);
        SetGrowth(fires, 0.7f, 1.4f);
        SetSpin(fires, 0.3f);
    }

    /// <summary>根元から上へ伸びる光の筋。maxAngle を付けると、扇のように散らばる。</summary>
    private static void AddBeam(Transform parent, string beamName, int count, float maxAngle, float width, float height, Color color)
    {
        ParticleSystem beam = CreateSystem(parent, beamName, GetAdditiveMaterial("M_Vfx_Ship_Beam", "T_Vfx_Beam", 1.5f), 25f);
        SetMain(beam, 1.7f, 1.7f, 0f, 0f, 1f, 1f, color);

        ParticleSystem.MainModule main = beam.main;
        main.startSize3D = true;
        main.startSizeX = count > 1 ? new ParticleSystem.MinMaxCurve(width * 0.5f, width) : width;
        main.startSizeY = count > 1 ? new ParticleSystem.MinMaxCurve(height * 0.45f, height) : height;
        main.startSizeZ = 1f;
        main.startRotation = new ParticleSystem.MinMaxCurve(-maxAngle * Mathf.Deg2Rad, maxAngle * Mathf.Deg2Rad);

        SetBurst(beam, count, 0f);
        SetFade(beam, 0f, 1f, 1f);

        ParticleSystem.SizeOverLifetimeModule growth = beam.sizeOverLifetime;
        growth.enabled = true;
        growth.separateAxes = true;
        growth.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.7f, 1f, 2.4f, 0f), new Keyframe(1f, 1f)));
        growth.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.7f, 1f), new Keyframe(1f, 1f)));
        growth.z = 1f;

        ParticleSystemRenderer renderer = beam.GetComponent<ParticleSystemRenderer>();
        renderer.pivot = new Vector3(0f, 0.48f, 0f);
        renderer.maxParticleSize = 5f;
    }

    private static ParticleSystem CreateSystem(Transform parent, string systemName, Material material, float sortingFudge)
    {
        var child = new GameObject(systemName);
        child.transform.SetParent(parent, false);

        ParticleSystem particle = child.AddComponent<ParticleSystem>();
        particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particle.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = true;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.enabled = false;

        // sortingFudge は小さいほど手前に描かれる
        ParticleSystemRenderer renderer = particle.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingFudge = -sortingFudge;
        renderer.maxParticleSize = 5f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return particle;
    }

    private static void SetMain(ParticleSystem particle, float minLife, float maxLife, float minSpeed, float maxSpeed, float minSize, float maxSize, Color color)
    {
        ParticleSystem.MainModule main = particle.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = color;
    }

    private static void SetPlayOnAwake(ParticleSystem root, bool isPlayedOnAwake)
    {
        foreach (ParticleSystem particle in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particle.main;
            main.playOnAwake = isPlayedOnAwake;
        }
    }

    private static void SetBurst(ParticleSystem particle, int count, float delay)
    {
        ParticleSystem.EmissionModule emission = particle.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(delay, (short)count) });
    }

    /// <summary>上向きの半球などから、外へ飛び出させる。</summary>
    private static void SetShape(ParticleSystem particle, ParticleSystemShapeType type, float radius)
    {
        ParticleSystem.ShapeModule shape = particle.shape;
        shape.enabled = true;
        shape.shapeType = type;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.radius = radius;
    }

    private static void SetCone(ParticleSystem particle, float angle, float radius)
    {
        SetShape(particle, ParticleSystemShapeType.Cone, radius);
        ParticleSystem.ShapeModule shape = particle.shape;
        shape.angle = angle;
    }

    private static void SetSheet(ParticleSystem particle, float startRatio, float endRatio)
    {
        ParticleSystem.TextureSheetAnimationModule sheet = particle.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = SHEET_TILES;
        sheet.numTilesY = SHEET_TILES;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, startRatio, 1f, endRatio * 0.999f));
    }

    private static void SetGrowth(ParticleSystem particle, float start, float end)
    {
        ParticleSystem.SizeOverLifetimeModule size = particle.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, start, 0f, (end - start) * 2f),
            new Keyframe(1f, end, 0f, 0f)));
    }

    /// <summary>勢いよく飛び出してから、空気に押されて止まるように見せる。</summary>
    private static void SetDrag(ParticleSystem particle, float finalSpeed)
    {
        ParticleSystem.LimitVelocityOverLifetimeModule limit = particle.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = finalSpeed;
        limit.dampen = 0.07f;
    }

    private static void SetSpin(ParticleSystem particle, float maxRadiansPerSecond)
    {
        ParticleSystem.RotationOverLifetimeModule rotation = particle.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-maxRadiansPerSecond, maxRadiansPerSecond);
    }

    /// <summary>熱で上へ昇っていく動きを足す。</summary>
    private static void SetRise(ParticleSystem particle, float speed)
    {
        ParticleSystem.VelocityOverLifetimeModule velocity = particle.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0f);
        velocity.y = new ParticleSystem.MinMaxCurve(speed);
        velocity.z = new ParticleSystem.MinMaxCurve(0f);
    }

    private static void SetStretch(ParticleSystem particle, float velocityScale, float lengthScale)
    {
        ParticleSystemRenderer renderer = particle.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = velocityScale;
        renderer.lengthScale = lengthScale;
    }

    private static void SetFade(ParticleSystem particle, float start, float middle, float end)
    {
        ParticleSystem.ColorOverLifetimeModule color = particle.colorOverLifetime;
        color.enabled = true;
        color.color = CreateGradient(Color.white, Color.white, start, middle, end, 0.5f);
    }

    private static Gradient CreateGradient(Color startColor, Color endColor, float start, float middle, float end, float middleTime)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
            new[] { new GradientAlphaKey(start, 0f), new GradientAlphaKey(middle, Mathf.Max(0.3f, middleTime)), new GradientAlphaKey(end, 1f) });
        return gradient;
    }

    private static Material GetFlareMaterial()
    {
        return GetAdditiveMaterial("M_Vfx_Ship_Flare", "T_Vfx_Flare", 1.5f);
    }

    private static Material GetSoftGlowMaterial()
    {
        return GetAdditiveMaterial("M_Vfx_Ship_Glow", "T_Vfx_Soft", 1.2f);
    }

    private static Material GetAdditiveMaterial(string materialName, string textureName, float brightness)
    {
        return GetOrCreateMaterial(materialName, ADDITIVE_SOURCE_PATH, textureName, brightness);
    }

    private static Material GetFireballMaterial()
    {
        return GetOrCreateMaterial("M_Vfx_Ship_Fireball", ALPHA_SOURCE_PATH, "T_Vfx_FireballSheet", 1.35f);
    }

    /// <summary>もとのエフェクト用マテリアルを写して、画像と明るさだけを変える。</summary>
    private static Material GetOrCreateMaterial(string materialName, string sourcePath, string textureName, float brightness)
    {
        string path = MATERIAL_FOLDER + materialName + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material != null)
        {
            return material;
        }

        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(sourcePath));
        material.SetTexture("_BaseMap", textureName != null ? LoadTexture(textureName) : null);
        material.SetColor("_BaseColor", new Color(brightness, brightness, brightness, 1f));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Texture2D LoadTexture(string textureName)
    {
        string path = TEXTURE_FOLDER + textureName + ".png";

        if (AssetImporter.GetAtPath(path) is TextureImporter importer
            && (importer.wrapMode != TextureWrapMode.Clamp || !importer.alphaIsTransparency))
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static GameObject SavePrefab(GameObject root, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }
}
