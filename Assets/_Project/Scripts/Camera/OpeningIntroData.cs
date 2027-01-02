using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 最初のステージに入ったときに流す導入 (スーツの起動 → 任務の説明) の調整値。
/// SO_CameraData から渡す。文字・長さ・カメラの位置は、すべてここで変えられる。
/// </summary>
[CreateAssetMenu(fileName = "SO_OpeningIntroData", menuName = "Bomb/OpeningIntroData")]
public class OpeningIntroData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("When (いつ流すか)")]
    [SerializeField, Tooltip("導入を流す。オフにすると、今までの監視カメラの映像から始まる")]
    private bool _isEnabled = true;

    [SerializeField, Tooltip("導入を流すシーンの名前")]
    private string _sceneName = "Sc_tutorial";

    [Header("Look (見た目)")]
    [SerializeField, Tooltip("日本語の文字のフォント。ここに入っていない字は □ になる")]
    private TMP_FontAsset _font;

    [SerializeField, Tooltip("英字と数字のフォント (起動の文字・電池・任務の見出し)")]
    private TMP_FontAsset _labelFont;

    [SerializeField, Tooltip("起動中のスーツの見た目 (Bomb/SuitHologram のマテリアル)")]
    private Material _suitMaterial;

    [SerializeField, Tooltip("光る文字と線の色")]
    private Color _accentColor = new Color(0.25f, 0.95f, 0.9f, 1f);

    [Header("Boot (スーツの起動)")]
    [SerializeField, Tooltip("上から順に出す起動の文字")]
    private string[] _bootLines =
    {
        "SYSTEM BOOT ........ OK",
        "SUIT LINK .......... OK",
        "GRENADE UNIT ....... OK",
        "BATTERY CHARGE",
    };

    [SerializeField, Range(0.05f, 1f), Tooltip("起動の文字を 1 行ずつ出す間隔 (秒)")]
    private float _bootLineInterval = 0.32f;

    [SerializeField, Range(0.5f, 6f), Tooltip("スーツの線が、足元から頭まで光るのにかかる時間 (秒)")]
    private float _suitRevealSeconds = 2.2f;

    [SerializeField, Range(0.3f, 5f), Tooltip("電池が 0% から 100% になるまでの時間 (秒)")]
    private float _chargeSeconds = 1.5f;

    [SerializeField, Tooltip("電池の名前")]
    private string _batteryLabel = "BATTERY";

    [SerializeField, Tooltip("電池がいっぱいになったあとに出す文字")]
    private string _batteryMessage = "稼働時間には限りがある";

    [SerializeField, Range(0.3f, 5f), Tooltip("上の文字を出してから、次の映像に切り替わるまでの時間 (秒)")]
    private float _batteryMessageSeconds = 1.5f;

    [Header("Mission (任務の説明)")]
    [SerializeField, Tooltip("順に映す映像と、そこに出す文字")]
    private List<OpeningShot> _shots = new List<OpeningShot>();

    [SerializeField, Range(0.05f, 1f), Tooltip("映像が切り替わるときの、ノイズの長さ (秒)")]
    private float _cutSeconds = 0.3f;

    [SerializeField, Range(0.01f, 0.2f), Tooltip("文字を 1 文字ずつ出す間隔 (秒)")]
    private float _characterInterval = 0.05f;

    [SerializeField, Tooltip("壁が吹き飛ぶときに出す爆発")]
    private GameObject _explosionPrefab;

    // ==========================================
    // Private Fields
    // ==========================================


    // ==========================================
    // Properties
    // ==========================================

    public bool IsEnabled => _isEnabled;
    public string SceneName => _sceneName;
    public TMP_FontAsset Font => _font;
    public TMP_FontAsset LabelFont => _labelFont;
    public Material SuitMaterial => _suitMaterial;
    public Color AccentColor => _accentColor;
    public IReadOnlyList<string> BootLines => _bootLines;
    public float BootLineInterval => _bootLineInterval;
    public float SuitRevealSeconds => _suitRevealSeconds;
    public float ChargeSeconds => _chargeSeconds;
    public string BatteryLabel => _batteryLabel;
    public string BatteryMessage => _batteryMessage;
    public float BatteryMessageSeconds => _batteryMessageSeconds;
    public IReadOnlyList<OpeningShot> Shots => _shots;
    public float CutSeconds => _cutSeconds;
    public float CharacterInterval => _characterInterval;
    public GameObject ExplosionPrefab => _explosionPrefab;

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================


    // ==========================================
    // Private Methods
    // ==========================================
}

/// <summary>導入で映す 1 つの映像。位置はすべてステージの中の座標 (m)。</summary>
[Serializable]
public class OpeningShot
{
    [Tooltip("大きい文字の上に出す、小さい文字")]
    public string Label = "MISSION";

    [Tooltip("大きく出す文字")]
    public string Message;

    [Range(0.5f, 8f), Tooltip("映している時間 (秒)")]
    public float Seconds = 2.4f;

    [Tooltip("カメラの始まりの位置")]
    public Vector3 StartPosition;

    [Tooltip("カメラの終わりの位置")]
    public Vector3 EndPosition;

    [Tooltip("カメラが見る場所")]
    public Vector3 LookPosition;

    [Range(20f, 100f), Tooltip("カメラの画角 (度)")]
    public float FieldOfView = 55f;

    [Tooltip("映している途中で、壁が吹き飛ぶ。見た目だけで、本物の壁は壊れない")]
    public bool HasWallBurst;

    [Tooltip("壁が吹き飛ぶ場所")]
    public Vector3 BurstPosition;

    [Range(0.5f, 10f), Tooltip("吹き飛ぶ壁の範囲 (m)")]
    public float BurstRadius = 3f;

    [Range(0f, 8f), Tooltip("映し始めてから、壁が吹き飛ぶまでの時間 (秒)")]
    public float BurstDelay = 0.8f;
}
