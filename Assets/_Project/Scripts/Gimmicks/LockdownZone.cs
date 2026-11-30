using System.Collections;
using Bomb.Core;
using UnityEngine;

/// <summary>
/// 逃げるときに時間で煽る罠「閉じ込め」。
/// 逃げるフェーズ (メインに爆弾を置いたあと) にプレイヤーが範囲に入ると、警告灯が明滅し、
/// まわり4方向の硬い壁 (<see cref="HardWall"/>) がせり上がって閉じ込める。
/// 壁は決まった回数グレネードが当たると砕ける。出られなくなるのを防ぐため、設定によっては一定時間で壁が下がる。
/// 範囲の大きさ (自分の BoxCollider) を変えたら、右クリックメニューの「Fit Walls To Zone」で壁を範囲のふちへ並べ直せる。
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class LockdownZone : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("作動する条件やせり上がる速さの調整値")]
    private LockdownData _data;

    [SerializeField, Tooltip("まわりの壁 (前・後ろ・左・右の順)")]
    private HardWall[] _walls;

    [SerializeField, Tooltip("明滅する警告灯 (赤いライト)")]
    private Light _alarmLight;

    [SerializeField, Tooltip("爆弾を置いたことを知らせるイベント。空ならシーンから探す")]
    private BombEvent _bombEvent;

    [SerializeField, Tooltip("壁の厚さ (m)。Fit Walls To Zone で使う")]
    [Min(0.05f)]
    private float _wallThickness = 0.5f;

    [Header("Floor Marker")]
    [SerializeField, Tooltip("床の目印 (スイッチの板としま模様の線) の光り方を切り替える。空なら目印なし")]
    private TrapFloorMarker _floorMarker;

    [SerializeField, Tooltip("範囲の真ん中に置くスイッチの板")]
    private Transform _floorPad;

    [SerializeField, Tooltip("範囲のふちに沿って置く、しま模様の線 (前・後ろ・左・右の順)")]
    private Renderer[] _floorEdges;

    [SerializeField, Tooltip("しま模様の線の幅 (m)")]
    [Min(0.05f)]
    private float _floorEdgeWidth = 0.6f;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>開いた壁を、壁の高さよりこれだけ深く床下へ沈める (m)。</summary>
    private const float OPEN_DEPTH_MARGIN = 0.2f;

    /// <summary>床の目印を、床とちらつかないようにこれだけ浮かせる (m)。</summary>
    private const float FLOOR_MARKER_LIFT = 0.02f;

    /// <summary>床の目印の厚さ (m)。</summary>
    private const float FLOOR_MARKER_THICKNESS = 0.03f;

    private BoxCollider _zone;
    private bool _isArmed;
    private bool _isTriggered;
    private bool _hasFinished;
    private bool _isAlarmOn;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _zone = GetComponent<BoxCollider>();
        _zone.isTrigger = true;

        if (_bombEvent == null)
        {
            _bombEvent = FindFirstObjectByType<BombEvent>();
        }

        _isArmed = _data == null || !_data.ActiveOnlyAfterPlant;
        SetAlarm(false);

        // 範囲の大きさがシーンごとに違っても、目印が範囲に合うよう、起動時に並べ直す。
        LayoutFloorMarker();
        SetMarkerState(_isArmed ? TrapFloorMarker.State.Armed : TrapFloorMarker.State.Idle);
    }

    private void OnEnable()
    {
        if (_bombEvent == null)
        {
            return;
        }

        _bombEvent.OnPlant += HandlePlant;
        _bombEvent.OnExplosion += HandleExplosion;
    }

    private void OnDisable()
    {
        if (_bombEvent == null)
        {
            return;
        }

        _bombEvent.OnPlant -= HandlePlant;
        _bombEvent.OnExplosion -= HandleExplosion;
    }

    private void LateUpdate()
    {
        if (_isAlarmOn && _alarmLight != null && _data != null)
        {
            float blink = Mathf.PingPong(Time.time * _data.AlarmBlinkPerSecond * 2f, 1f);
            _alarmLight.intensity = _data.AlarmIntensity * blink;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!_isArmed || _isTriggered || _hasFinished || _data == null)
        {
            return;
        }

        if (other.GetComponentInParent<PlayerController>() == null)
        {
            return;
        }

        StartCoroutine(LockdownRoutine());
    }

    private void OnDrawGizmos()
    {
        BoxCollider zone = GetComponent<BoxCollider>();

        if (zone == null)
        {
            return;
        }

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.2f, 0.1f, 0.15f);
        Gizmos.DrawCube(zone.center, zone.size);
        Gizmos.color = new Color(1f, 0.2f, 0.1f, 0.8f);
        Gizmos.DrawWireCube(zone.center, zone.size);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void HandlePlant()
    {
        _isArmed = true;

        if (!_isTriggered && !_hasFinished)
        {
            SetMarkerState(TrapFloorMarker.State.Armed);
        }
    }

    /// <summary>メインターゲットが爆発したら、もう作動しない。閉まっている壁は HardWall が自分で砕ける。</summary>
    private void HandleExplosion()
    {
        _hasFinished = true;
        _isArmed = false;
        StopAllCoroutines();
        SetAlarm(false);
        SetMarkerState(TrapFloorMarker.State.Off);
    }

    /// <summary>せり上げる → (設定によっては) 一定時間で下げる。</summary>
    private IEnumerator LockdownRoutine()
    {
        _isTriggered = true;
        SetAlarm(true);
        SetMarkerState(TrapFloorMarker.State.Fired);
        SEEvents.PlayOneShot(SEType.Alarm, transform.position);

        if (_data.TriggerDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(_data.TriggerDelaySeconds);
        }

        foreach (HardWall wall in _walls)
        {
            if (wall != null)
            {
                wall.Close(_data.RiseSeconds);
            }
        }

        if (_data.AutoReleases)
        {
            float elapsedSeconds = 0f;

            while (elapsedSeconds < _data.AutoReleaseSeconds && !IsEscaped())
            {
                elapsedSeconds += Time.deltaTime;
                yield return null;
            }

            foreach (HardWall wall in _walls)
            {
                if (wall != null)
                {
                    wall.Open(_data.LowerSeconds);
                }
            }
        }
        else
        {
            while (!IsEscaped())
            {
                yield return null;
            }
        }

        SetAlarm(false);

        if (_data.TriggersOnce)
        {
            _hasFinished = true;
            SetMarkerState(TrapFloorMarker.State.Off);
            yield break;
        }

        // 壁が下がりきってから、また入れば作動するようにする。
        yield return new WaitForSeconds(_data.LowerSeconds);
        _isTriggered = false;
        SetMarkerState(TrapFloorMarker.State.Armed);
    }

    private void SetMarkerState(TrapFloorMarker.State state)
    {
        if (_floorMarker != null)
        {
            _floorMarker.SetState(state);
        }
    }

    /// <summary>
    /// 床の目印を範囲 (BoxCollider) に合わせて並べる。スイッチの板は範囲の真ん中、しま模様の線は壁のすぐ内側に沿わせる。
    /// 範囲の床 (下の面) の高さに置く。
    /// </summary>
    private void LayoutFloorMarker()
    {
        BoxCollider zone = GetComponent<BoxCollider>();

        if (zone == null)
        {
            return;
        }

        Vector3 size = zone.size;
        Vector3 center = zone.center;
        float floorY = center.y - size.y * 0.5f + FLOOR_MARKER_LIFT;

        if (_floorPad != null)
        {
            _floorPad.localPosition = new Vector3(center.x, floorY, center.z);
        }

        if (_floorEdges == null || _floorEdges.Length < 4)
        {
            return;
        }

        // 壁の内側に沿わせるので、ふちから (壁の厚さ + 線の幅) の半分だけ内へ寄せる。
        float inset = (_wallThickness + _floorEdgeWidth) * 0.5f;
        float lengthX = Mathf.Max(0.1f, size.x - _wallThickness);
        float lengthZ = Mathf.Max(0.1f, size.z - _wallThickness);

        Vector3[] positions =
        {
            new Vector3(center.x, floorY, center.z + size.z * 0.5f - inset),
            new Vector3(center.x, floorY, center.z - size.z * 0.5f + inset),
            new Vector3(center.x - size.x * 0.5f + inset, floorY, center.z),
            new Vector3(center.x + size.x * 0.5f - inset, floorY, center.z),
        };

        float[] lengths = { lengthX, lengthX, lengthZ, lengthZ };

        for (int i = 0; i < 4; i++)
        {
            Renderer edge = _floorEdges[i];

            if (edge == null)
            {
                continue;
            }

            // 線は自分の X 方向に長い。左右の線は 90 度回して Z 方向に向ける。
            Transform edgeTransform = edge.transform;
            edgeTransform.localPosition = positions[i];
            edgeTransform.localRotation = i < 2 ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            edgeTransform.localScale = new Vector3(lengths[i], FLOOR_MARKER_THICKNESS, _floorEdgeWidth);

            if (_floorMarker != null && Application.isPlaying)
            {
                _floorMarker.SetTiling(edge, new Vector2(lengths[i] / _floorEdgeWidth, 1f));
            }
        }
    }

    /// <summary>どれか1枚でも壁が砕けていれば、そこから出られるので true。</summary>
    private bool IsEscaped()
    {
        foreach (HardWall wall in _walls)
        {
            if (wall != null && wall.IsBroken)
            {
                return true;
            }
        }

        return false;
    }

    private void SetAlarm(bool isOn)
    {
        _isAlarmOn = isOn;

        if (_alarmLight != null)
        {
            _alarmLight.enabled = isOn;
        }
    }

    /// <summary>
    /// 壁を範囲 (BoxCollider) のふちへ並べ直す。範囲の大きさを変えたあとに、Inspector の右クリックメニューから使う。
    /// 壁の高さは範囲の高さ、幅は範囲の辺の長さに合わせる。開いた位置は床下 (高さ分下) にする。
    /// </summary>
    [ContextMenu("Fit Walls To Zone")]
    private void FitWallsToZone()
    {
        BoxCollider zone = GetComponent<BoxCollider>();

        if (zone == null || _walls == null || _walls.Length < 4)
        {
            Debug.LogWarning($"[{nameof(LockdownZone)}] 壁が4枚そろっていないので並べ直せない。", this);
            return;
        }

        Vector3 size = zone.size;
        Vector3 center = zone.center;
        float halfX = size.x * 0.5f;
        float halfZ = size.z * 0.5f;

        // 前・後ろ・左・右。前後は X 方向に長く、左右は Z 方向に長い。
        Vector3[] positions =
        {
            new Vector3(center.x, center.y, center.z + halfZ),
            new Vector3(center.x, center.y, center.z - halfZ),
            new Vector3(center.x - halfX, center.y, center.z),
            new Vector3(center.x + halfX, center.y, center.z),
        };

        Vector3[] scales =
        {
            new Vector3(size.x + _wallThickness, size.y, _wallThickness),
            new Vector3(size.x + _wallThickness, size.y, _wallThickness),
            new Vector3(_wallThickness, size.y, size.z + _wallThickness),
            new Vector3(_wallThickness, size.y, size.z + _wallThickness),
        };

        for (int i = 0; i < 4; i++)
        {
            if (_walls[i] == null)
            {
                continue;
            }

#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(_walls[i].transform, "Fit Walls To Zone");
            UnityEditor.Undo.RecordObject(_walls[i], "Fit Walls To Zone");
#endif
            _walls[i].transform.localPosition = positions[i];
            _walls[i].transform.localRotation = Quaternion.identity;
            _walls[i].transform.localScale = scales[i];

            // 開いているときは、壁の高さより少し下 (床下) に沈めておく。
            _walls[i].SetOpenOffset(Vector3.down * (size.y + OPEN_DEPTH_MARGIN));

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(_walls[i]);
#endif
        }

        LayoutFloorMarker();
    }
}
