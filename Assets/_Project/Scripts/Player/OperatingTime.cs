using System;
using Bomb.Core;
using UnityEngine;

/// <summary>
/// HP と制限時間を合わせた「稼働時間」のルールを、GameTimer・ダメージにつなぐ。
/// 稼働時間そのものは GameTimer の残り時間を使い、ここでは秒数への換算と、爆弾を付けたあとの扱いだけを決める。
/// 表示はしない。時間も自分では減らさない。
/// </summary>
/// <remarks>
/// シーンへの配置は Bomb/Setup/Operating Time (Open Scene) メニューで行う。
/// 置いていないシーンでは、今まで通り HP と制限時間が別々に動く。
/// 仕様は Docs/Specs/OperatingTime.md。
/// </remarks>
[DisallowMultipleComponent]
public class OperatingTime : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("稼働時間の設定。空なら稼働時間を使わない")]
    private OperatingTimeData _data;

    [SerializeField, Tooltip("稼働時間の残りを持つタイマー。空ならシーンから探す")]
    private GameTimer _gameTimer;

    [SerializeField, Tooltip("プレイヤーのダメージの窓口。空ならシーンから探す")]
    private PlayerDamageReceiver _damageReceiver;

    [SerializeField, Tooltip("爆弾を付けたことを知らせるイベント。空ならシーンから探す")]
    private BombEvent _bombEvent;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>爆弾を付けた瞬間の脱出ルール。付けたあとにメニューで変えても、その回は変わらない。</summary>
    private OperatingTimeEscapeRule _plantedRule;

    private bool _hasPlantedRule;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>設定とタイマーがそろっていれば true。</summary>
    public bool IsEnabled => _data != null && _gameTimer != null;

    /// <summary>今の脱出ルール。爆弾を付けたあとは、付けた瞬間のルールで固定する。</summary>
    public OperatingTimeEscapeRule EscapeRule
    {
        get
        {
            if (_hasPlantedRule)
            {
                return _plantedRule;
            }

            return _data != null ? _data.EscapeRule : OperatingTimeEscapeRule.SeparateTimer;
        }
    }

    /// <summary>今のフェーズの残り（秒）。付ける前は稼働時間、付けたあとは脱出の残り。</summary>
    public float RemainingSeconds
    {
        get
        {
            if (!IsEnabled)
            {
                return 0f;
            }

            return _gameTimer.IsPlantBomb ? _gameTimer.EscapeRemainingSeconds : _gameTimer.PlantRemainingSeconds;
        }
    }

    /// <summary>ゲージ（HP バー）の割合。0〜1。</summary>
    public float GaugeRatio
    {
        get
        {
            if (!IsEnabled || MaximumSeconds <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(RemainingSeconds / MaximumSeconds);
        }
    }

    /// <summary>脱出タイマーを別にするルールで、爆弾を付けたあと（予備電源で動いている）なら true。</summary>
    private bool UsesReservePower => _gameTimer.IsPlantBomb && EscapeRule == OperatingTimeEscapeRule.SeparateTimer;

    /// <summary>今のフェーズで増やせる上限（秒）。</summary>
    private float MaximumSeconds => UsesReservePower ? _gameTimer.BombLimitTime : _gameTimer.LimitTime;

    // ==========================================
    // Events
    // ==========================================

    /// <summary>回復で実際に増えた秒数を送る。満タンで増えなかったときは送らない。</summary>
    public event Action<float> OnRecovered;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (_gameTimer == null)
        {
            _gameTimer = GameTimer.FindOrCreate();
        }

        if (_damageReceiver == null)
        {
            _damageReceiver = FindAnyObjectByType<PlayerDamageReceiver>();
        }

        if (_bombEvent == null)
        {
            _bombEvent = FindAnyObjectByType<BombEvent>();
        }

        if (!IsEnabled)
        {
            Debug.LogWarning("OperatingTimeData か GameTimer が見つからないため、稼働時間を使わず今まで通り動かします。", this);
            return;
        }

        _gameTimer.SetOperatingTimeMode(true);

        if (_damageReceiver != null)
        {
            _damageReceiver.OnDamaged += HandleDamage;
        }

        if (_bombEvent != null)
        {
            _bombEvent.OnPlant += HandlePlant;
        }
    }

    private void OnDestroy()
    {
        if (_damageReceiver != null)
        {
            _damageReceiver.OnDamaged -= HandleDamage;
        }

        if (_bombEvent != null)
        {
            _bombEvent.OnPlant -= HandlePlant;
        }

        if (IsEnabled)
        {
            _gameTimer.SetOperatingTimeMode(false);
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>アイテムの回復量（HP の単位）を秒に直して足す。</summary>
    public void Recover(float hpAmount)
    {
        if (hpAmount <= 0f)
        {
            return;
        }

        float added = ChangeTime(hpAmount);

        if (added > 0f)
        {
            OnRecovered?.Invoke(added);
        }
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void HandleDamage(float damage)
    {
        if (damage <= 0f)
        {
            return;
        }

        ChangeTime(-damage);
    }

    /// <summary>HP の単位の増減を、今のフェーズとルールに合わせて秒に直し、タイマーに渡す。実際に変わった秒数を返す。</summary>
    private float ChangeTime(float hpAmount)
    {
        if (!IsEnabled)
        {
            return 0f;
        }

        float secondsPerDamage = UsesReservePower ? _data.EscapeSecondsPerDamage : _data.SecondsPerDamage;
        float seconds = hpAmount * secondsPerDamage;

        if (seconds == 0f)
        {
            return 0f;
        }

        if (_gameTimer.IsPlantBomb)
        {
            return _gameTimer.AddEscapeSeconds(seconds, MaximumSeconds);
        }

        return _gameTimer.AddPlantSeconds(seconds);
    }

    private void HandlePlant()
    {
        if (!IsEnabled || _hasPlantedRule)
        {
            return;
        }

        _plantedRule = _data.EscapeRule;
        _hasPlantedRule = true;

        if (_plantedRule == OperatingTimeEscapeRule.ContinueOperatingTime)
        {
            _gameTimer.SetEscapeRemainingSeconds(_gameTimer.PlantRemainingSeconds);
        }
    }
}
