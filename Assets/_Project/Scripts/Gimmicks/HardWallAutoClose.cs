using UnityEngine;

/// <summary>
/// 開始と同時に <see cref="HardWall"/> を閉じる。罠に関係なく、最初から道をふさいでおきたい壁に付ける。
/// HardWall は Awake で「置いた位置」を閉まった位置として覚え、開いた位置 (Open Offset) に隠れるので、ここで閉じ直す。
/// </summary>
[RequireComponent(typeof(HardWall))]
public class HardWallAutoClose : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Min(0f), Tooltip("閉まりきるまでの時間 (秒)。0 なら最初から閉まった状態で始まる")]
    private float _closeSeconds = 0f;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Start()
    {
        GetComponent<HardWall>().Close(_closeSeconds);
    }
}