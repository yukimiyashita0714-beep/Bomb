using UnityEngine;

/// <summary>
/// プレイヤーがこのエリアに入ったら、指定した <see cref="HardWall"/> (シャッター) を閉める。
/// 2枚の動きは ShutterHalves が自動で合わせるので、ここでは閉める指示だけを出す。
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ShutterAreaTrigger : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("閉めるシャッター (HardWall が付いたオブジェクト)")]
    private HardWall _shutter;

    [SerializeField, Min(0f), Tooltip("閉まる時間 (秒)。ShutterHalves の Move Seconds と同じにする")]
    private float _closeSeconds = 0.4f;

    [SerializeField, Tooltip("反応する相手のタグ")]
    private string _targetTag = "Player";

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Reset()
    {
        // アタッチした時に自動で Is Trigger を ON にする
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(_targetTag))
        {
            return;
        }

        if (_shutter == null)
        {
            Debug.LogWarning("閉めるシャッターが設定されていません", this);
            return;
        }

        // すでに閉まっている・壊れている場合は、HardWall 側で無視される
        _shutter.Close(_closeSeconds);
    }
}