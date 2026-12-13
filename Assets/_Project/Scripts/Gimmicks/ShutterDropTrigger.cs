using Bomb.Core;
using UnityEngine;

/// <summary>
/// 逃げるフェーズ (メインに爆弾を付けたあと) に、プレイヤーがシャッターのあった場所を通り過ぎると、
/// 後ろに上からシャッターを落として「ガシャン！」と鳴らす。この当たり判定 (Is Trigger) は、穴を通り抜けた先 (EXIT 側) に置く。
/// 落とすシャッターは HardWall で、最初は天井側に隠れている (Open Offset を上向きにしておく)。壊せばまた通れる。
/// 元のシャッターがまだ壊れていない場所には落とさない (同じ場所に2枚重ならないように)。1回だけ働く。
/// </summary>
[RequireComponent(typeof(Collider))]
public class ShutterDropTrigger : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("爆弾の設置を知らせるイベント。空ならシーンから探す")]
    private BombEvent _bombEvent;

    [SerializeField, Tooltip("落とすシャッター。最初は天井側に隠れている HardWall")]
    private HardWall[] _dropShutters;

    [SerializeField, Tooltip("元のシャッター。_dropShutters と同じ順番に並べる。空の所は、元の状態を見ずに落とす")]
    private HardWall[] _originalShutters;

    [SerializeField, Min(0f), Tooltip("落ちきるまでの時間 (秒)")]
    private float _dropSeconds = 0.2f;

    // ==========================================
    // Private Fields
    // ==========================================

    private bool _isArmed;
    private bool _hasDropped;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (_bombEvent == null)
        {
            _bombEvent = FindAnyObjectByType<BombEvent>();
        }
    }

    private void OnEnable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnPlant += HandlePlant;
        }
    }

    private void OnDisable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnPlant -= HandlePlant;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!_isArmed || _hasDropped)
        {
            return;
        }

        if (other.GetComponentInParent<PlayerController>() == null)
        {
            return;
        }

        DropShutters();
    }

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    private void HandlePlant()
    {
        _isArmed = true;
    }

    private void DropShutters()
    {
        _hasDropped = true;
        bool isAnyDropped = false;

        for (int i = 0; i < _dropShutters.Length; i++)
        {
            HardWall dropShutter = _dropShutters[i];

            if (dropShutter == null)
            {
                continue;
            }

            HardWall original = _originalShutters != null && i < _originalShutters.Length ? _originalShutters[i] : null;

            // 元のシャッターが残っている (閉まったまま) なら、そこはもうふさがっているので落とさない。
            if (original != null && original.IsClosed)
            {
                continue;
            }

            dropShutter.Close(_dropSeconds);
            isAnyDropped = true;
        }

        if (isAnyDropped)
        {
            SEEvents.PlayOneShot(SEType.ShutterSlam, transform.position);
        }
    }
}
