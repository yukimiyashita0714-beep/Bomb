using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 監視カメラ風のノイズ画面と、最初にメインターゲットの部屋を映す演出の調整値。
/// SO_CameraData (最初の映像) と SO_FinalExplosionData (最後の爆発) から渡す。
/// </summary>
[CreateAssetMenu(fileName = "SO_SurveillanceCameraData", menuName = "Bomb/SurveillanceCameraData")]
public class SurveillanceCameraData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Look (ノイズの見た目)")]
    [SerializeField, Tooltip("砂嵐・走査線の見た目。粒の細かさや明るさはこのマテリアルで変える")]
    private Material _noiseMaterial;

    [SerializeField, Tooltip("映像の横ずれ・色ずれの見た目。色あせの色はこのマテリアルで変える")]
    private Material _glitchMaterial;

    [SerializeField, Tooltip("REC・カメラ番号・時刻の文字")]
    private TMP_FontAsset _font;

    [SerializeField, Range(0f, 1f), Tooltip("部屋を映している間の色あせの強さ。0 ならゲームの色のまま")]
    private float _viewMono = 0.5f;

    [SerializeField, Range(0.5f, 3f), Tooltip("部屋を映している間の明るさの倍率")]
    private float _viewGain = 1.15f;

    [SerializeField, Range(0f, 0.6f), Tooltip("部屋を映している間に、ときどき入る映像の乱れの強さ")]
    private float _burstStrength = 0.3f;

    [SerializeField, Range(0.2f, 5f), Tooltip("映像の乱れが入る間隔 (秒)")]
    private float _burstInterval = 0.9f;

    [Header("Intro (最初の映像)")]
    [SerializeField, Range(0f, 1f), Tooltip("始まりに、画面がノイズで埋まっている時間 (秒)")]
    private float _introHoldSeconds = 0.25f;

    [SerializeField, Range(0.1f, 2f), Tooltip("ノイズの中から部屋が現れるまでの時間 (秒)")]
    private float _introAppearSeconds = 0.7f;

    [SerializeField, Range(0.5f, 8f), Tooltip("部屋を映している時間 (秒)")]
    private float _introViewSeconds = 2.5f;

    [SerializeField, Range(0.05f, 2f), Tooltip("ノイズで埋まるまでの時間 (秒)")]
    private float _introCoverSeconds = 0.35f;

    [SerializeField, Range(0.05f, 1f), Tooltip("ノイズの裏で、いつものカメラに切り替えている時間 (秒)")]
    private float _introSwitchSeconds = 0.2f;

    [SerializeField, Range(0.05f, 2f), Tooltip("ノイズが引いて、操作できるようになるまでの時間 (秒)")]
    private float _introClearSeconds = 0.4f;

    [SerializeField, Tooltip("ステージごとのカメラの位置。ここに無いシーンでは、今までのカメラの演出を使う")]
    private List<SurveillanceStageView> _stageViews = new List<SurveillanceStageView>();

    [Header("Cut (最後の爆発への切り替え)")]
    [SerializeField, Range(0f, 0.5f), Tooltip("切り替わった瞬間に、画面がノイズで埋まっている時間 (秒)")]
    private float _cutHoldSeconds = 0.12f;

    [SerializeField, Range(0.1f, 1f), Tooltip("ノイズの中から現れるまでの時間 (秒)。上の時間と足して 0.8 秒を超えると、最初のサブの爆発が隠れる")]
    private float _cutAppearSeconds = 0.5f;

    // ==========================================
    // Private Fields
    // ==========================================


    // ==========================================
    // Properties
    // ==========================================

    public Material NoiseMaterial => _noiseMaterial;
    public Material GlitchMaterial => _glitchMaterial;
    public TMP_FontAsset Font => _font;
    public float ViewMono => _viewMono;
    public float ViewGain => _viewGain;
    public float BurstStrength => _burstStrength;
    public float BurstInterval => _burstInterval;
    public float IntroHoldSeconds => _introHoldSeconds;
    public float IntroAppearSeconds => _introAppearSeconds;
    public float IntroViewSeconds => _introViewSeconds;
    public float IntroCoverSeconds => _introCoverSeconds;
    public float IntroSwitchSeconds => _introSwitchSeconds;
    public float IntroClearSeconds => _introClearSeconds;
    public float CutHoldSeconds => _cutHoldSeconds;
    public float CutAppearSeconds => _cutAppearSeconds;

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>そのシーンのカメラの位置を返す。登録が無ければ false。</summary>
    public bool TryGetStageView(string sceneName, out SurveillanceStageView stageView)
    {
        stageView = _stageViews.Find(view => view.SceneName == sceneName);
        return stageView != null;
    }

    // ==========================================
    // Private Methods
    // ==========================================
}

/// <summary>1 つのステージの、監視カメラの置き方。</summary>
[Serializable]
public class SurveillanceStageView
{
    [Tooltip("シーンの名前")]
    public string SceneName;

    [Tooltip("画面に出すカメラの番号")]
    public string CameraLabel = "CAM 01";

    [Tooltip("メインターゲットから見たカメラの位置 (m)。壁や天井に入らない場所にする")]
    public Vector3 CameraOffset = new Vector3(8f, 6f, -8f);

    [Tooltip("カメラが見る場所の、メインターゲットからのずれ (m)")]
    public Vector3 LookOffset;

    [Range(20f, 100f), Tooltip("カメラの画角 (度)")]
    public float FieldOfView = 60f;

    [Range(-40f, 40f), Tooltip("映している間に首を振る角度 (度)。真ん中でメインターゲットを向く。マイナスで逆回り")]
    public float PanDegrees = 12f;
}
