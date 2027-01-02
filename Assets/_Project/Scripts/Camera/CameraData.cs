using UnityEngine;

[CreateAssetMenu(fileName = "CameraData", menuName = "Bomb/CameraData")]
public class CameraData : ScriptableObject
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("メインカメラ")]
    [SerializeField, Range(0, 100f), Tooltip("カメラの感度X")] private float _cameraGainX;
    [SerializeField, Range(0, -100f), Tooltip("カメラの感度Y")] private float _cameraGainY;
    [Space(10)]
    [SerializeField, Tooltip("カメラの位置")] private Vector3 _cameraPos;
    [SerializeField, Tooltip("カメラのターゲット位置")] private Vector3 _targetPos;
    [SerializeField, Tooltip("カメラの移動半径")] private float _cameraRadius;

    [Header("監視カメラ")]
    [SerializeField, Tooltip("最初にメインターゲットの部屋を映す、監視カメラ風の演出の調整値。空なら今までのカメラの演出を使う")]
    private SurveillanceCameraData _surveillance;

    [Header("導入")]
    [SerializeField, Tooltip("最初のステージに入ったときに流す、スーツの起動と任務の説明の調整値。空なら流さない")]
    private OpeningIntroData _opening;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary> カメラの感度X </summary>
    public float CameraGainX => _cameraGainX;

    /// <summary> カメラの感度Y </summary>
    public float CameraGainY => _cameraGainY;

    /// <summary> カメラの位置 </summary>
    public Vector3 CameraPos => _cameraPos;

    /// <summary> カメラのターゲット位置 </summary>
    public Vector3 TargetPos => _targetPos;

    /// <summary> カメラの移動半径 </summary>
    public float CameraRadius => _cameraRadius;

    /// <summary> 監視カメラ風の演出の調整値 </summary>
    public SurveillanceCameraData Surveillance => _surveillance;

    /// <summary> 導入の調整値 </summary>
    public OpeningIntroData Opening => _opening;
}
