using System.Collections.Generic;
using Bomb.Player;
using UnityEngine;

/// <summary>
/// 導入の起動画面に出す、線だけが光るスーツの絵。
/// プレイヤーの見た目を写した人形をステージの外に置き、専用のカメラで <see cref="Texture"/> に映す。本物のプレイヤーには触らない。
/// </summary>
[DisallowMultipleComponent]
public class OpeningSuitView : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const int TEXTURE_WIDTH = 900;
    private const int TEXTURE_HEIGHT = 1080;
    private const float CAMERA_DISTANCE = 4.9f;
    private const float CAMERA_HEIGHT = 0.98f;
    private const float FIELD_OF_VIEW = 29f;
    private const float SUIT_HEIGHT = 2.2f;
    private const float TURN_DEGREES = 205f;
    private const float TURN_SPEED_DEGREES = -9f;

    /// <summary>ステージが映り込まない、ずっと下の場所。</summary>
    private static readonly Vector3 STAND_POSITION = new Vector3(0f, -500f, 0f);

    private static readonly int RevealHeightId = Shader.PropertyToID("_RevealHeight");
    private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

    private readonly Dictionary<Material, Material> _materials = new Dictionary<Material, Material>();
    private Transform _suit;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>スーツを映した絵。</summary>
    public RenderTexture Texture { get; private set; }

    /// <summary>光っている割合。0 で足元、1 で頭の上まで。</summary>
    public float Reveal { get; set; }

    // ==========================================
    // Unity Messages
    // ==========================================

    private void LateUpdate()
    {
        float height = STAND_POSITION.y + Mathf.Lerp(-0.1f, SUIT_HEIGHT, Reveal);

        foreach (Material material in _materials.Values)
        {
            material.SetFloat(RevealHeightId, height);
        }

        _suit.Rotate(0f, TURN_SPEED_DEGREES * Time.unscaledDeltaTime, 0f);
    }

    private void OnDestroy()
    {
        foreach (Material material in _materials.Values)
        {
            Destroy(material);
        }

        if (Texture != null)
        {
            Texture.Release();
            Destroy(Texture);
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>プレイヤーの見た目から作る。プレイヤーかマテリアルが無ければ null を返す。</summary>
    public static OpeningSuitView Create(Material suitMaterial, Transform parent)
    {
        PlayerAnimation player = FindAnyObjectByType<PlayerAnimation>();
        Animator source = player != null ? player.GetComponentInChildren<Animator>() : null;

        if (source == null || suitMaterial == null)
        {
            Debug.LogWarning($"[{nameof(OpeningSuitView)}] プレイヤーの見た目かマテリアルが無いので、起動画面にスーツを出さない。");
            return null;
        }

        OpeningSuitView view = new GameObject(nameof(OpeningSuitView)).AddComponent<OpeningSuitView>();
        view.transform.SetParent(parent, false);
        view.CopySuit(source, suitMaterial);
        view.CreateCamera();
        return view;
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void CopySuit(Animator source, Material suitMaterial)
    {
        // 止めた親の下に作り、ゲームの動きをするスクリプトが動き出す前に外す
        GameObject stand = new GameObject("SuitStand");
        stand.SetActive(false);
        stand.transform.SetParent(transform, false);
        stand.transform.position = STAND_POSITION;

        Animator copy = Instantiate(source, stand.transform);
        copy.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        copy.updateMode = AnimatorUpdateMode.UnscaledTime;
        copy.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        copy.applyRootMotion = false;

        foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            DestroyImmediate(script);
        }

        foreach (Collider bodyCollider in copy.GetComponentsInChildren<Collider>(true))
        {
            DestroyImmediate(bodyCollider);
        }

        foreach (Renderer suitRenderer in copy.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = suitRenderer.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = GetSuitMaterial(materials[i], suitMaterial);
            }

            suitRenderer.sharedMaterials = materials;
        }

        _suit = stand.transform;
        _suit.rotation = Quaternion.Euler(0f, TURN_DEGREES, 0f);
        stand.SetActive(true);
    }

    /// <summary>元のマテリアルの光る線の絵を引き継いだ、起動画面用のマテリアルを返す。</summary>
    private Material GetSuitMaterial(Material original, Material suitMaterial)
    {
        if (original == null)
        {
            return null;
        }

        if (_materials.TryGetValue(original, out Material material))
        {
            return material;
        }

        material = new Material(suitMaterial);
        material.SetTexture(EmissionMapId, original.HasTexture(EmissionMapId) ? original.GetTexture(EmissionMapId) : null);
        material.SetTexture(BaseMapId, original.HasTexture(BaseMapId) ? original.GetTexture(BaseMapId) : null);
        _materials.Add(original, material);
        return material;
    }

    private void CreateCamera()
    {
        Texture = new RenderTexture(TEXTURE_WIDTH, TEXTURE_HEIGHT, 24) { antiAliasing = 4 };

        Camera suitCamera = new GameObject("SuitCamera").AddComponent<Camera>();
        suitCamera.transform.SetParent(transform, false);
        suitCamera.transform.position = STAND_POSITION + new Vector3(0f, CAMERA_HEIGHT, -CAMERA_DISTANCE);
        suitCamera.fieldOfView = FIELD_OF_VIEW;
        suitCamera.nearClipPlane = 0.1f;
        suitCamera.farClipPlane = CAMERA_DISTANCE * 2f;
        suitCamera.clearFlags = CameraClearFlags.SolidColor;
        suitCamera.backgroundColor = Color.black;
        suitCamera.targetTexture = Texture;
    }
}
