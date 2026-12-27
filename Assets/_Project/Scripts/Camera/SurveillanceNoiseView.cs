using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 監視カメラ風のノイズ画面。砂嵐と走査線を画面に重ね、映像そのものも横にずらす。
/// シーンには置かず、使うときに <see cref="Create"/> で作り、終わったら消す。
/// 時間が止まっていても動くように、実時間で動かす。
/// </summary>
[DisallowMultipleComponent]
public class SurveillanceNoiseView : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>HUD (0〜20) より手前、ポーズ (90) と失敗の画面 (100〜) より奥。</summary>
    public const int SORTING_ORDER = 80;

    /// <summary>走査線のおおよその本数。画面の高さに合わせて、間隔をピクセルにそろえる。</summary>
    private const float SCANLINE_COUNT = 360f;

    /// <summary>映像の乱れ 1 回の長さ (秒)。</summary>
    private const float BURST_SECONDS = 0.12f;

    private const float LABEL_MARGIN = 72f;
    private const float LABEL_FONT_SIZE = 30f;
    private const float REC_BLINK_SECONDS = 1f;

    private static readonly int AmountId = Shader.PropertyToID("_Amount");
    private static readonly int ViewId = Shader.PropertyToID("_View");
    private static readonly int NoiseTimeId = Shader.PropertyToID("_NoiseTime");
    private static readonly int AspectId = Shader.PropertyToID("_Aspect");
    private static readonly int LinePixelsId = Shader.PropertyToID("_LinePixels");
    private static readonly int TearId = Shader.PropertyToID("_Tear");
    private static readonly int MonoId = Shader.PropertyToID("_Mono");
    private static readonly int GainId = Shader.PropertyToID("_Gain");

    private SurveillanceCameraData _data;
    private Canvas _canvas;
    private Material _noiseMaterial;
    private Material _glitchMaterial;
    private SurveillanceGlitchPass _glitchPass;
    private Camera[] _cameras;
    private CanvasGroup _labelGroup;
    private Graphic _recDot;
    private TMP_Text _clockText;
    private float _startTime;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>砂嵐の濃さ。1 で画面が完全に隠れ、0 で何も残らない。</summary>
    public float Amount { get; set; } = 1f;

    /// <summary>監視カメラの画面らしさ (走査線・周辺減光・色あせ・文字)。0 なら砂嵐だけになる。</summary>
    public float ViewStrength { get; set; }

    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
    }

    private void LateUpdate()
    {
        ApplyLook();
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
    }

    private void OnDestroy()
    {
        Destroy(_noiseMaterial);
        Destroy(_glitchMaterial);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>ノイズ画面を作る。作った瞬間から画面は砂嵐で埋まっている。</summary>
    /// <param name="data">調整値。</param>
    /// <param name="screenCameras">映像を乱すカメラ。無ければ砂嵐だけを重ねる。</param>
    /// <returns>作った画面。マテリアルが未設定なら null。</returns>
    public static SurveillanceNoiseView Create(SurveillanceCameraData data, params Camera[] screenCameras)
    {
        if (data == null || data.NoiseMaterial == null || data.GlitchMaterial == null)
        {
            Debug.LogWarning($"[{nameof(SurveillanceNoiseView)}] ノイズの調整値かマテリアルが無いので、ノイズを出さない。");
            return null;
        }

        SurveillanceNoiseView view = new GameObject("SurveillanceNoiseCanvas").AddComponent<SurveillanceNoiseView>();
        view.Build(data, screenCameras);
        return view;
    }

    /// <summary>画面が切り替わる瞬間に、砂嵐で埋めてから現れさせる。終わると自分で消える。</summary>
    public static void PlayCut(SurveillanceCameraData data, Camera screenCamera)
    {
        SurveillanceNoiseView view = Create(data, screenCamera);

        if (view == null)
        {
            return;
        }

        SEEvents.PlayOneShot(SEType.NoiseIn);
        view.StartCoroutine(view.CutRoutine());
    }

    /// <summary>重なる順番を変える。</summary>
    public void SetSortingOrder(int sortingOrder)
    {
        _canvas.sortingOrder = sortingOrder;
    }

    /// <summary>REC・カメラ番号・時刻の文字を足す。文字は <see cref="ViewStrength"/> に合わせて出る。</summary>
    public void AddLabels(string cameraLabel)
    {
        RectTransform root = CreateRect("Labels", _canvas.transform);
        root.offsetMin = new Vector2(LABEL_MARGIN, LABEL_MARGIN * 0.8f);
        root.offsetMax = -root.offsetMin;
        _labelGroup = root.gameObject.AddComponent<CanvasGroup>();
        _labelGroup.alpha = 0f;

        TMP_Text recText = CreateLabel("RecText", root, "REC", TextAlignmentOptions.TopLeft);
        recText.margin = new Vector4(LABEL_FONT_SIZE * 1.1f, 0f, 0f, 0f);
        CreateLabel("CameraText", root, cameraLabel, TextAlignmentOptions.TopRight);
        _clockText = CreateLabel("ClockText", root, string.Empty, TextAlignmentOptions.BottomRight);

        // フォントに丸の字が無いことがあるので、赤い点は絵で作る
        RectTransform dot = CreateRect("RecDot", root);
        dot.anchorMin = dot.anchorMax = new Vector2(0f, 1f);
        dot.pivot = new Vector2(0f, 1f);
        dot.sizeDelta = Vector2.one * (LABEL_FONT_SIZE * 0.68f);
        dot.anchoredPosition = new Vector2(0f, -LABEL_FONT_SIZE * 0.27f);
        _recDot = dot.gameObject.AddComponent<SurveillanceDotGraphic>();
        _recDot.color = new Color(1f, 0.12f, 0.1f, 1f);
        _recDot.raycastTarget = false;
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void Build(SurveillanceCameraData data, Camera[] screenCameras)
    {
        _data = data;
        _cameras = screenCameras;
        _startTime = Time.realtimeSinceStartup;
        _noiseMaterial = new Material(data.NoiseMaterial);
        _glitchMaterial = new Material(data.GlitchMaterial);
        _glitchPass = new SurveillanceGlitchPass(_glitchMaterial);

        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = SORTING_ORDER;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RawImage noise = CreateRect("Noise", transform).gameObject.AddComponent<RawImage>();
        noise.texture = Texture2D.whiteTexture;
        noise.material = _noiseMaterial;
        noise.raycastTarget = false;

        ApplyLook();
    }

    private IEnumerator CutRoutine()
    {
        float elapsedSeconds = 0f;

        while (elapsedSeconds < _data.CutHoldSeconds + _data.CutAppearSeconds)
        {
            Amount = 1f - Mathf.SmoothStep(0f, 1f, (elapsedSeconds - _data.CutHoldSeconds) / _data.CutAppearSeconds);
            yield return null;
            elapsedSeconds = Time.realtimeSinceStartup - _startTime;
        }

        Destroy(gameObject);
    }

    /// <summary>今の濃さを、砂嵐・映像の乱れ・文字に反映する。</summary>
    private void ApplyLook()
    {
        float time = Time.realtimeSinceStartup - _startTime;

        _noiseMaterial.SetFloat(AmountId, Amount);
        _noiseMaterial.SetFloat(ViewId, ViewStrength);
        _noiseMaterial.SetFloat(NoiseTimeId, time);
        _noiseMaterial.SetFloat(AspectId, (float)Screen.width / Mathf.Max(1, Screen.height));
        _noiseMaterial.SetFloat(LinePixelsId, Mathf.Max(2f, Mathf.Round(Screen.height / SCANLINE_COUNT)));

        _glitchMaterial.SetFloat(TearId, Mathf.Max(Amount, GetBurst(time)));
        _glitchMaterial.SetFloat(MonoId, _data.ViewMono * ViewStrength);
        _glitchMaterial.SetFloat(GainId, Mathf.Lerp(1f, _data.ViewGain, ViewStrength));
        _glitchMaterial.SetFloat(NoiseTimeId, time);

        if (_labelGroup == null)
        {
            return;
        }

        _labelGroup.alpha = ViewStrength * (1f - Amount);
        _recDot.enabled = Mathf.Repeat(time, REC_BLINK_SECONDS) < REC_BLINK_SECONDS * 0.6f;
        _clockText.text = $"<mspace=0.78em>{DateTime.Now:HH:mm:ss}</mspace>";
    }

    /// <summary>部屋を映している間に、ときどき短く入る乱れの強さ。</summary>
    private float GetBurst(float time)
    {
        float phase = Mathf.Repeat(time, _data.BurstInterval);
        return phase < BURST_SECONDS ? _data.BurstStrength * ViewStrength : 0f;
    }

    private void HandleBeginCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
    {
        if (Array.IndexOf(_cameras, renderingCamera) < 0)
        {
            return;
        }

        renderingCamera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_glitchPass);
    }

    private TMP_Text CreateLabel(string objectName, Transform parent, string text, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label = CreateRect(objectName, parent).gameObject.AddComponent<TextMeshProUGUI>();

        if (_data.Font != null)
        {
            label.font = _data.Font;
        }

        label.text = text;
        label.fontSize = LABEL_FONT_SIZE;
        label.alignment = alignment;
        label.color = new Color(0.92f, 1f, 0.96f, 0.95f);
        label.raycastTarget = false;
        return label;
    }

    /// <summary>親いっぱいに広がる四角を作る。</summary>
    private static RectTransform CreateRect(string objectName, Transform parent)
    {
        RectTransform rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}
