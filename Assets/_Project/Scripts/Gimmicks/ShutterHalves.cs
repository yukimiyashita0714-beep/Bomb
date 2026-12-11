using UnityEngine;

/// <summary>
/// <see cref="HardWall"/> が閉まる・開くのに合わせて、シャッターの2枚 (ShutterA / ShutterB) を上下から近づける・離す。
/// HardWall は自分の位置は動かさず (Open Offset を 0 にしておく)、閉まっているかどうかだけを見る。
/// 開いているとき、見た目は HardWall が消す。ここは動きだけを受け持つ。
/// </summary>
[RequireComponent(typeof(HardWall))]
public class ShutterHalves : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("1枚目 (ShutterA)")]
    private Transform _partA;

    [SerializeField, Tooltip("1枚目が開いているときの、閉まった位置からのずれ (ワールドの m)。上から入るなら上向き")]
    private Vector3 _partAOpenOffset = new Vector3(0f, 3f, 0f);

    [SerializeField, Tooltip("2枚目 (ShutterB)")]
    private Transform _partB;

    [SerializeField, Tooltip("2枚目が開いているときの、閉まった位置からのずれ (ワールドの m)。下から入るなら下向き")]
    private Vector3 _partBOpenOffset = new Vector3(0f, -3f, 0f);

    [SerializeField, Min(0.01f), Tooltip("閉まる・開くのにかける時間 (秒)。HardWall を呼ぶ側の秒数と同じにする")]
    private float _moveSeconds = 0.4f;

    // ==========================================
    // Private Fields
    // ==========================================

    private HardWall _hardWall;
    private Vector3 _closedLocalPositionA;
    private Vector3 _closedLocalPositionB;

    /// <summary>0 なら閉まった位置、1 なら開いた位置。</summary>
    private float _openRatio = 1f;

    private bool _isFirstFrame = true;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _hardWall = GetComponent<HardWall>();

        // 置いてある位置を「閉まった位置」として覚え、最初は開いた位置に離しておく。
        if (_partA != null)
        {
            _closedLocalPositionA = _partA.localPosition;
        }

        if (_partB != null)
        {
            _closedLocalPositionB = _partB.localPosition;
        }

        ApplyPositions();
    }

    private void Update()
    {
        // 砕けたあとは、HardWall が見た目を消しているので動かさない。
        if (_hardWall.IsBroken)
        {
            return;
        }

        float target = _hardWall.IsClosed ? 0f : 1f;

        if (_isFirstFrame)
        {
            // 最初のフレームで、すでに閉まっていれば (開始と同時に閉じる設定) 動かさずにその位置にする。
            _openRatio = target;
            _isFirstFrame = false;
        }
        else
        {
            _openRatio = Mathf.MoveTowards(_openRatio, target, Time.deltaTime / _moveSeconds);
        }

        ApplyPositions();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void ApplyPositions()
    {
        float openAmount = Mathf.SmoothStep(0f, 1f, _openRatio);

        MovePart(_partA, _closedLocalPositionA, _partAOpenOffset, openAmount);
        MovePart(_partB, _closedLocalPositionB, _partBOpenOffset, openAmount);
    }

    /// <summary>
    /// ワールドのずれを、親の座標に直して動かす。親 (ShutterSet) の Scale が大きくても、ずれの大きさがそのまま m になる。
    /// 位置はローカルで決めるので、当たったときの揺れ (親を揺らす) もそのまま見える。
    /// </summary>
    private static void MovePart(Transform part, Vector3 closedLocalPosition, Vector3 worldOpenOffset, float openAmount)
    {
        if (part == null)
        {
            return;
        }

        Vector3 localOffset = part.parent != null ? part.parent.InverseTransformVector(worldOpenOffset) : worldOpenOffset;
        part.localPosition = closedLocalPosition + localOffset * openAmount;
    }
}