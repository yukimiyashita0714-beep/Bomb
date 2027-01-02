using System.Collections.Generic;
using Bomb.Battle;
using UnityEngine;

/// <summary>
/// 導入で「壁は壊せる」と見せるための、見た目だけの壁の爆発。
/// 本物の壁は隠すだけで、<see cref="Clear"/> で元に戻す。時間が止まっていても動く。
/// </summary>
[DisallowMultipleComponent]
public class OpeningWallBurst : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const int DEBRIS_PER_RENDERER = 14;
    private const float DEBRIS_MIN_SIZE = 0.15f;
    private const float DEBRIS_MAX_SIZE = 0.65f;
    private const float DEBRIS_SPEED = 9f;
    private const float DEBRIS_UP_SPEED = 4f;
    private const float DEBRIS_SPIN_DEGREES = 420f;
    private const float GRAVITY = -14f;
    private const float FLASH_SECONDS = 0.45f;
    private const float FLASH_INTENSITY = 900f;
    private const float FLASH_RANGE = 22f;
    private const float SHAKE_SECONDS = 0.5f;
    private const float SHAKE_AMPLITUDE = 0.16f;

    private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
    private readonly List<Debris> _debris = new List<Debris>();
    private Light _flash;
    private float _elapsedSeconds;
    private float _floorHeight;

    private class Debris
    {
        public Transform Body;
        public Vector3 Velocity;
        public Vector3 SpinAxis;
    }

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>爆発で揺れているカメラのずれ (m)。</summary>
    public Vector3 CameraShake { get; private set; }

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Update()
    {
        float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        _elapsedSeconds += deltaTime;

        _flash.intensity = FLASH_INTENSITY * Mathf.Pow(1f - Mathf.Clamp01(_elapsedSeconds / FLASH_SECONDS), 2f);
        float shake = SHAKE_AMPLITUDE * (1f - Mathf.Clamp01(_elapsedSeconds / SHAKE_SECONDS));
        CameraShake = GameSettings.IsCameraShakeEnabled ? Random.insideUnitSphere * shake : Vector3.zero;

        foreach (Debris debris in _debris)
        {
            MoveDebris(debris, deltaTime);
        }
    }

    private void OnDestroy()
    {
        ShowWall();
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>壁を吹き飛ばす。破片はカメラの側へ飛ぶ。</summary>
    public static OpeningWallBurst Create(OpeningShot shot, Vector3 cameraPosition, GameObject explosionPrefab, Transform parent)
    {
        OpeningWallBurst burst = new GameObject(nameof(OpeningWallBurst)).AddComponent<OpeningWallBurst>();
        burst.transform.SetParent(parent, false);
        burst.transform.position = shot.BurstPosition;
        burst.Burst(shot, cameraPosition, explosionPrefab);
        return burst;
    }

    /// <summary>隠した壁を元に戻して、破片を消す。</summary>
    public void Clear()
    {
        ShowWall();
        Destroy(gameObject);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void Burst(OpeningShot shot, Vector3 cameraPosition, GameObject explosionPrefab)
    {
        Vector3 towardCamera = cameraPosition - shot.BurstPosition;
        towardCamera.y = 0f;
        towardCamera.Normalize();
        _floorHeight = shot.BurstPosition.y;

        foreach (DestructibleBlock block in FindObjectsByType<DestructibleBlock>(FindObjectsSortMode.None))
        {
            foreach (Renderer wall in block.GetComponentsInChildren<Renderer>())
            {
                if (!wall.enabled || Vector3.Distance(wall.bounds.center, shot.BurstPosition) > shot.BurstRadius)
                {
                    continue;
                }

                wall.enabled = false;
                _hiddenRenderers.Add(wall);
                _floorHeight = Mathf.Min(_floorHeight, wall.bounds.min.y);
                CreateDebris(wall, shot.BurstPosition, towardCamera);
            }
        }

        if (_hiddenRenderers.Count == 0)
        {
            Debug.LogWarning($"[{nameof(OpeningWallBurst)}] {shot.BurstPosition} の近くに壊せる壁が無い。SO_OpeningIntroData の Burst Position を直す。");
        }

        _flash = new GameObject("Flash").AddComponent<Light>();
        _flash.transform.SetParent(transform, false);
        _flash.transform.position = shot.BurstPosition + towardCamera;
        _flash.color = new Color(1f, 0.62f, 0.25f);
        _flash.range = FLASH_RANGE;
        _flash.intensity = FLASH_INTENSITY;

        PlayExplosion(shot.BurstPosition, explosionPrefab);
    }

    private void CreateDebris(Renderer wall, Vector3 center, Vector3 towardCamera)
    {
        Bounds bounds = wall.bounds;

        for (int i = 0; i < DEBRIS_PER_RENDERER; i++)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = wall.sharedMaterial;
            body.transform.SetParent(transform, false);
            body.transform.position = new Vector3(
                Random.Range(bounds.min.x, bounds.max.x),
                Random.Range(bounds.min.y, bounds.max.y),
                Random.Range(bounds.min.z, bounds.max.z));
            body.transform.rotation = Random.rotation;
            body.transform.localScale = new Vector3(
                Random.Range(DEBRIS_MIN_SIZE, DEBRIS_MAX_SIZE),
                Random.Range(DEBRIS_MIN_SIZE, DEBRIS_MAX_SIZE),
                Random.Range(DEBRIS_MIN_SIZE, DEBRIS_MAX_SIZE) * 0.5f);

            Vector3 outward = (body.transform.position - center) * 1.6f;
            _debris.Add(new Debris
            {
                Body = body.transform,
                Velocity = outward + towardCamera * (DEBRIS_SPEED * Random.Range(0.3f, 1f)) + Vector3.up * (DEBRIS_UP_SPEED * Random.Range(0f, 1f)),
                SpinAxis = Random.onUnitSphere,
            });
        }
    }

    private void MoveDebris(Debris debris, float deltaTime)
    {
        if (debris.Velocity == Vector3.zero)
        {
            return;
        }

        debris.Velocity += Vector3.up * (GRAVITY * deltaTime);
        Vector3 position = debris.Body.position + debris.Velocity * deltaTime;

        if (position.y <= _floorHeight + DEBRIS_MIN_SIZE)
        {
            position.y = _floorHeight + DEBRIS_MIN_SIZE;
            debris.Velocity = Vector3.zero;
        }

        debris.Body.position = position;
        debris.Body.Rotate(debris.SpinAxis, DEBRIS_SPIN_DEGREES * deltaTime, Space.World);
    }

    private void PlayExplosion(Vector3 position, GameObject explosionPrefab)
    {
        if (explosionPrefab == null)
        {
            return;
        }

        GameObject explosion = Instantiate(explosionPrefab, position, Quaternion.identity, transform);

        foreach (ParticleSystem particle in explosion.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particle.main;
            main.useUnscaledTime = true;
        }
    }

    private void ShowWall()
    {
        foreach (Renderer wall in _hiddenRenderers)
        {
            if (wall != null)
            {
                wall.enabled = true;
            }
        }

        _hiddenRenderers.Clear();
    }
}
