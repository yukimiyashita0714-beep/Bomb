using UnityEngine;

/// <summary>タイトルの背景の動き。がれきを漂わせ、炎の明かりを揺らし、カメラをゆっくり寄せる。</summary>
/// <remarks>炎と火の粉は ParticleSystem がくり返し出している。</remarks>
[DisallowMultipleComponent]
public class TitleBlastAmbience : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Debris")]
    [SerializeField, Tooltip("漂わせるがれきの親。子を 1 つずつ動かす")]
    private Transform _debrisRoot;

    [SerializeField, Tooltip("がれきが回る速さ (度/秒)")]
    private float _debrisSpinSpeed = 9f;

    [SerializeField, Tooltip("がれきが上下に動く幅 (m)")]
    private float _debrisBobDistance = 0.35f;

    [Header("Light")]
    [SerializeField, Tooltip("炎に合わせて揺らす明かり")]
    private Light[] _fireLights = new Light[0];

    [SerializeField, Tooltip("明るさが揺れる割合")]
    private float _flickerRatio = 0.25f;

    [SerializeField, Tooltip("明るさが揺れる速さ")]
    private float _flickerSpeed = 3.5f;

    [Header("Camera")]
    [SerializeField] private Transform _camera;

    [SerializeField, Tooltip("カメラが前へ寄る距離 (m)")]
    private float _pushDistance = 0.9f;

    [SerializeField, Tooltip("寄りきるまでの秒数")]
    private float _pushSeconds = 14f;

    [SerializeField, Tooltip("寄ったあとも残る、手持ちのような揺れの幅 (m)")]
    private float _swayDistance = 0.05f;

    // ==========================================
    // Private Fields
    // ==========================================

    private Transform[] _debris;
    private Vector3[] _debrisPositions;
    private Vector3[] _debrisAxes;
    private float[] _lightIntensities;
    private Vector3 _cameraPosition;
    private float _elapsed;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _debris = new Transform[_debrisRoot.childCount];
        _debrisPositions = new Vector3[_debris.Length];
        _debrisAxes = new Vector3[_debris.Length];

        for (int i = 0; i < _debris.Length; i++)
        {
            _debris[i] = _debrisRoot.GetChild(i);
            _debrisPositions[i] = _debris[i].localPosition;
            _debrisAxes[i] = Random.onUnitSphere;
        }

        _lightIntensities = new float[_fireLights.Length];

        for (int i = 0; i < _fireLights.Length; i++)
        {
            _lightIntensities[i] = _fireLights[i].intensity;
        }

        _cameraPosition = _camera.position;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        UpdateDebris();
        UpdateLights();
        UpdateCamera();
    }

    // ==========================================
    // Public Methods
    // ==========================================


    // ==========================================
    // Private Methods
    // ==========================================

    private void UpdateDebris()
    {
        for (int i = 0; i < _debris.Length; i++)
        {
            float bob = Mathf.Sin(_elapsed * 0.5f + i * 1.7f) * _debrisBobDistance;
            _debris[i].localPosition = _debrisPositions[i] + Vector3.up * bob;
            _debris[i].Rotate(_debrisAxes[i], _debrisSpinSpeed * (0.6f + i % 5 * 0.2f) * Time.deltaTime, Space.Self);
        }
    }

    private void UpdateLights()
    {
        for (int i = 0; i < _fireLights.Length; i++)
        {
            float noise = Mathf.PerlinNoise(_elapsed * _flickerSpeed, i * 7.3f) * 2f - 1f;
            _fireLights[i].intensity = _lightIntensities[i] * (1f + noise * _flickerRatio);
        }
    }

    private void UpdateCamera()
    {
        float push = UiTween.EaseOut(_elapsed / Mathf.Max(0.01f, _pushSeconds)) * _pushDistance;
        Vector3 sway = new Vector3(Mathf.Sin(_elapsed * 0.4f), Mathf.Sin(_elapsed * 0.55f + 1f), 0f) * _swayDistance;
        _camera.position = _cameraPosition + _camera.forward * push + _camera.rotation * sway;
    }
}
