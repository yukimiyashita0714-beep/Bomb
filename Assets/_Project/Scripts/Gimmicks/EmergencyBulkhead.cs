using System.Collections;
using Bomb.Core;
using TMPro;
using UnityEngine;

/// <summary>
/// 逃げるときに時間で煽る罠「緊急隔壁」。
/// メインに爆弾を置くと (BombEvent.OnPlant)、警告灯が明滅し、隔壁の上に「CLOSING 5…」とカウントダウンが出る。
/// 0 になると隔壁が降りて道をふさぐ。間に合えば走り抜けられ、間に合わなければグレネードで壊すか遠回りする。
/// 隔壁は <see cref="HardWall"/> なので、決まった回数グレネードが当たると砕ける。
/// 出られなくなるのを防ぐため、設定によっては一定時間で隔壁が上がる。
/// </summary>
public class EmergencyBulkhead : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("カウントダウンの秒数や閉まる速さの調整値")]
    private EmergencyBulkheadData _data;

    [SerializeField, Tooltip("降りてくる隔壁")]
    private HardWall[] _walls;

    [SerializeField, Tooltip("隔壁の上に出すカウントダウンの文字 (3D)")]
    private TMP_Text _countdownText;

    [SerializeField, Tooltip("明滅する警告灯 (赤いライト)")]
    private Light _alarmLight;

    [SerializeField, Tooltip("爆弾を置いたことを知らせるイベント。空ならシーンから探す")]
    private BombEvent _bombEvent;

    [SerializeField, Tooltip("この隔壁だけ、カウントダウンが始まるまでの時間を足す (秒)。出口に近い隔壁ほど早く閉めたいときは、遠い隔壁を大きくする")]
    [Min(0f)]
    private float _extraDelaySeconds;

    [Header("Floor Marker")]
    [SerializeField, Tooltip("床の目印 (隔壁が降りてくる線のしま模様) の光り方を切り替える。空なら目印なし")]
    private TrapFloorMarker _floorMarker;

    [SerializeField, Tooltip("隔壁が降りてくる線に沿って床に置く、しま模様の帯")]
    private Renderer _floorStripe;

    [SerializeField, Tooltip("しま模様の帯の奥行き (m)")]
    [Min(0.05f)]
    private float _floorStripeDepth = 1.2f;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>床の目印を、床とちらつかないようにこれだけ浮かせる (m)。</summary>
    private const float FLOOR_MARKER_LIFT = 0.02f;

    /// <summary>床の目印の厚さ (m)。</summary>
    private const float FLOOR_MARKER_THICKNESS = 0.03f;

    private Camera _camera;
    private bool _isAlarmOn;
    private bool _isFinished;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (_bombEvent == null)
        {
            _bombEvent = FindFirstObjectByType<BombEvent>();
        }

        SetCountdownVisible(false);
        SetAlarm(false);

        // 隔壁の幅がシーンごとに違っても、帯が隔壁に合うよう、起動時に並べ直す。
        LayoutFloorStripe();
        SetMarkerState(TrapFloorMarker.State.Idle);
    }

    private void OnEnable()
    {
        if (_bombEvent == null)
        {
            Debug.LogWarning($"[{nameof(EmergencyBulkhead)}] シーンに BombEvent が無いので作動しない。", this);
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

        FaceCountdownToCamera();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void HandlePlant()
    {
        if (_isFinished || _data == null)
        {
            return;
        }

        StopAllCoroutines();
        StartCoroutine(CloseSequenceRoutine());
    }

    /// <summary>メインターゲットが爆発したら、表示と警告灯を止める。閉まっている隔壁は HardWall が自分で砕ける。</summary>
    private void HandleExplosion()
    {
        _isFinished = true;
        StopAllCoroutines();
        SetCountdownVisible(false);
        SetAlarm(false);
        SetMarkerState(TrapFloorMarker.State.Off);
    }

    /// <summary>待つ → カウントダウン → 閉める → (設定によっては) 一定時間で開く。</summary>
    private IEnumerator CloseSequenceRoutine()
    {
        yield return new WaitForSeconds(_data.StartDelaySeconds + _extraDelaySeconds);

        SetAlarm(true);
        SetCountdownVisible(true);
        SetMarkerState(TrapFloorMarker.State.Armed);

        for (int remaining = _data.CountdownSeconds; remaining > 0; remaining--)
        {
            SetCountdownText(_data.GetCountdownText(remaining));
            yield return new WaitForSeconds(1f);
        }

        SetCountdownText(_data.LockedText);
        SetMarkerState(TrapFloorMarker.State.Fired);

        foreach (HardWall wall in _walls)
        {
            if (wall != null)
            {
                wall.Close(_data.CloseSeconds);
            }
        }

        if (!_data.AutoReleases)
        {
            yield break;
        }

        float elapsedSeconds = 0f;

        while (elapsedSeconds < _data.AutoReleaseSeconds)
        {
            // 全部壊されたら、もう開ける物が無いので終わる。
            if (AreAllWallsBroken())
            {
                break;
            }

            elapsedSeconds += Time.deltaTime;
            yield return null;
        }

        foreach (HardWall wall in _walls)
        {
            if (wall != null)
            {
                wall.Open(_data.OpenSeconds);
            }
        }

        SetCountdownVisible(false);
        SetAlarm(false);
        SetMarkerState(TrapFloorMarker.State.Off);
        _isFinished = true;
    }

    private void SetMarkerState(TrapFloorMarker.State state)
    {
        if (_floorMarker != null)
        {
            _floorMarker.SetState(state);
        }
    }

    /// <summary>隔壁の真下の床に、隔壁と同じ幅のしま模様の帯を置く。</summary>
    private void LayoutFloorStripe()
    {
        if (_floorStripe == null || _walls == null || _walls.Length == 0 || _walls[0] == null)
        {
            return;
        }

        float width = Mathf.Abs(_walls[0].transform.localScale.x);
        Transform stripeTransform = _floorStripe.transform;
        stripeTransform.localPosition = new Vector3(_walls[0].transform.localPosition.x, FLOOR_MARKER_LIFT, 0f);
        stripeTransform.localRotation = Quaternion.identity;
        stripeTransform.localScale = new Vector3(width, FLOOR_MARKER_THICKNESS, _floorStripeDepth);

        if (_floorMarker != null)
        {
            _floorMarker.SetTiling(_floorStripe, new Vector2(width / _floorStripeDepth, 1f));
        }
    }

    private bool AreAllWallsBroken()
    {
        foreach (HardWall wall in _walls)
        {
            if (wall != null && !wall.IsBroken)
            {
                return false;
            }
        }

        return true;
    }

    private void SetCountdownText(string text)
    {
        if (_countdownText != null)
        {
            _countdownText.text = text;
        }
    }

    private void SetCountdownVisible(bool isVisible)
    {
        if (_countdownText != null)
        {
            _countdownText.gameObject.SetActive(isVisible);
        }
    }

    private void SetAlarm(bool isOn)
    {
        _isAlarmOn = isOn;

        if (_alarmLight != null)
        {
            _alarmLight.enabled = isOn;
        }
    }

    /// <summary>カウントダウンの文字を、カメラの方へ向ける (どこから見ても読めるように)。</summary>
    private void FaceCountdownToCamera()
    {
        if (_countdownText == null || !_countdownText.gameObject.activeInHierarchy)
        {
            return;
        }

        if (_camera == null)
        {
            _camera = Camera.main;

            if (_camera == null)
            {
                return;
            }
        }

        Transform textTransform = _countdownText.transform;
        textTransform.rotation = Quaternion.LookRotation(textTransform.position - _camera.transform.position, Vector3.up);
    }
}
