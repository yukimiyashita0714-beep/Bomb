using Bomb.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>設置・脱出の残り時間を管理し、節目と時間切れを知らせる。</summary>
[DisallowMultipleComponent]
public class GameTimer : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("爆弾の設置と爆発を知らせるイベント。空ならシーンから探す")]
    private BombEvent _bombEvent;

    [SerializeField, Tooltip("制限時間")]
    private float _limitTime = 180f;

    [SerializeField, Tooltip("爆弾付けてからの時間")]
    private float _bombLimitTime = 40f;

    [SerializeField, Tooltip("時間切れの場合のGameOverディレイ")]
    private float _gameOverDelay;

    // ==========================================
    // Private Fields
    // ==========================================

    private Dictionary<float, Action> _timerEvents;
    private Dictionary<float, Action> _bombTimerEvents;

    private float _limitTimer;
    private float _prevLimitTimer;

    private float _bombLimitTimer;
    private float _prevBombLimitTimer;

    private bool _isTimeUp = false;
    private bool _isBombTimeUp = false;

    /// <summary>稼働時間モードなら true。OperatingTime が設定する。</summary>
    private bool _isOperatingTimeMode;

    /// <summary>稼働時間モードで数える経過時間（秒）。回復などで残り時間から逆算できないため。</summary>
    private float _elapsedSeconds;

    /// <summary>爆発・時間切れのあとは時間を動かさない。</summary>
    private bool IsStopped => _isExploded || _isTimeUp || _isBombTimeUp;

    private bool _isPlantBomb = false;

    /// <summary>爆発したら true。出口で起爆した後に時間切れ (失敗) が来ないよう、時間を止める。</summary>
    private bool _isExploded = false;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>稼働時間を使うときは true。</summary>
    public bool IsOperatingTimeMode => _isOperatingTimeMode;

    /// <summary>インスペクターの制限時間（秒）。稼働時間の最大値。</summary>
    public float LimitTime => _limitTime;

    /// <summary>インスペクターの、爆弾を付けてからの時間（秒）。</summary>
    public float BombLimitTime => _bombLimitTime;

    /// <summary>爆弾を付けたら true。</summary>
    public bool IsPlantBomb => _isPlantBomb;

    /// <summary>爆発したら true。</summary>
    public bool IsExploded => _isExploded;

    /// <summary>残り時間が 0 になったら true。</summary>
    public bool IsTimeUp => _isTimeUp;

    /// <summary>残り時間が 0 になったら true。</summary>
    public bool IsBombTimeUp => _isBombTimeUp;

    /// <summary>始まってからかかった時間（秒）。爆弾を付けた後の時間も足す。リザルトの MISSION TIME に使う。</summary>
    public float ElapsedSeconds => _isOperatingTimeMode ? _elapsedSeconds :
        (_limitTime - _limitTimer) + (_isPlantBomb ? _bombLimitTime - _bombLimitTimer : 0f);

    /// <summary>制限時間の残り（秒）。爆弾を付けた後は付けた瞬間の値で止まる。リザルトのスコアに使う。</summary>
    public float RemainingSeconds => _limitTimer;

    /// <summary>設置フェーズ（爆弾を付けるまで）の残り時間（秒）。爆弾を付けた後は付けた瞬間の値で止まる。</summary>
    public float PlantRemainingSeconds => _limitTimer;

    /// <summary>脱出フェーズ（爆弾を付けてから出口まで）の残り時間（秒）。爆弾を付ける前は脱出の制限時間そのもの。</summary>
    public float EscapeRemainingSeconds => _bombLimitTimer;

    /// <summary>時間切れの爆発を長く見せたいときに、失敗の画面が出るまでの時間に足す秒数。</summary>
    public float ExtraGameOverDelaySeconds { get; set; }

    // ==========================================
    // Events
    // ==========================================

    /// <summary> 残り時間がその時間になったらEventを送る </summary>
    public event Action OnTenSecond;
    public event Action OnThirtySecond;
    public event Action OnOneMinute;
    public event Action OnFiveMinute;

    /// <summary> 残り時間が 0 になった瞬間に一度だけ送る。</summary>
    public event Action OnTimeUp;

    /// <summary> 爆弾残り時間がその時間になったらEventを送る </summary>
    public event Action OnBombTenSecond;
    public event Action OnBombThirtySecond;
    public event Action OnBombOneMinute;
    public event Action OnBombFiveMinute;

    /// <summary> 爆弾の残り時間が 0 になった瞬間に一度だけ送る。</summary>
    public event Action OnBombTimeUp;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        InitializeTimers();
    }

    private void OnEnable()
    {
        SubscribeBombEvents();
    }

    private void Start()
    {
        if (_bombEvent == null)
        {
            SubscribeBombEvents();
        }
    }

    private void OnDisable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnPlant -= HandlePlant;
            _bombEvent.OnExplosion -= HandleExplosion;
        }
    }

    private void Update()
    {
        if (IsStopped)
        {
            return;
        }

        if (_isOperatingTimeMode)
        {
            _elapsedSeconds += Time.deltaTime;
        }

        if (_isPlantBomb)
        {
            AddEscapeSeconds(-Time.deltaTime, float.PositiveInfinity);
        }
        else
        {
            AddPlantSeconds(-Time.deltaTime);
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>シーンのタイマーを返す。旧シーンでは非表示の TimerUI も含めて設定を引き継ぐ。</summary>
    public static GameTimer FindOrCreate()
    {
        GameTimer timer = FindAnyObjectByType<GameTimer>();
        if (timer != null)
        {
            return timer;
        }

        TimerUI legacy = FindAnyObjectByType<TimerUI>(FindObjectsInactive.Include);
        if (legacy == null)
        {
            Debug.LogWarning("GameTimer も旧設定の TimerUI も見つかりません。");
            return null;
        }

        timer = new GameObject("GameTimer (Auto)").AddComponent<GameTimer>();
        timer.Configure(legacy.LegacyLimitTime, legacy.LegacyBombLimitTime, legacy.LegacyGameOverDelay);
        return timer;
    }

    /// <summary>制限時間と爆発後の待ち時間を設定し、残り時間を初期化する。</summary>
    public void Configure(float limitTime, float bombLimitTime, float gameOverDelay)
    {
        _limitTime = limitTime;
        _bombLimitTime = bombLimitTime;
        _gameOverDelay = gameOverDelay;
        InitializeTimers();
    }

    /// <summary>稼働時間モードでは残り時間とは別に経過時間を数える。</summary>
    public void SetOperatingTimeMode(bool isEnabled)
    {
        _isOperatingTimeMode = isEnabled;
    }

    /// <summary>
    /// 設置フェーズ（爆弾を付ける前）の残りを増減する。負で減らす。0〜制限時間に収める。
    /// またいだ通知を送り、0 になったら時間切れにする。実際に変わった秒数を返す。
    /// </summary>
    public float AddPlantSeconds(float seconds)
    {
        if (IsStopped || _isPlantBomb)
        {
            return 0f;
        }

        _prevLimitTimer = _limitTimer;
        _limitTimer = Mathf.Clamp(_limitTimer + seconds, 0f, Mathf.Max(_limitTime, _limitTimer));
        float change = _limitTimer - _prevLimitTimer;

        NotifyThresholds(_timerEvents, _prevLimitTimer, _limitTimer);

        if (_limitTimer <= 0f)
        {
            _isTimeUp = true;
            OnTimeUp?.Invoke();
        }

        return change;
    }

    /// <summary>
    /// 脱出フェーズの残りを増減する。負で減らす。0〜maxSeconds に収める（今の残りが上限を超えていても、増やすときに減らしはしない）。
    /// またいだ通知を送り、0 になったら爆発させる。実際に変わった秒数を返す。
    /// </summary>
    public float AddEscapeSeconds(float seconds, float maxSeconds)
    {
        if (IsStopped)
        {
            return 0f;
        }

        _prevBombLimitTimer = _bombLimitTimer;
        float upper = Mathf.Max(Mathf.Max(0f, maxSeconds), _bombLimitTimer);
        _bombLimitTimer = Mathf.Clamp(_bombLimitTimer + seconds, 0f, upper);
        float change = _bombLimitTimer - _prevBombLimitTimer;

        CheckEscapeTime(_prevBombLimitTimer);

        return change;
    }

    /// <summary>脱出の残りを外から入れる（脱出中も稼働時間を使い続けるルール用）。10 秒以下なら 10 秒の通知を送る。</summary>
    public void SetEscapeRemainingSeconds(float seconds)
    {
        if (IsStopped)
        {
            return;
        }

        _bombLimitTimer = Mathf.Max(0f, seconds);
        _prevBombLimitTimer = _bombLimitTimer;

        CheckEscapeTime(_prevBombLimitTimer, true);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void SubscribeBombEvents()
    {
        if (_bombEvent == null)
        {
            _bombEvent = FindFirstObjectByType<BombEvent>();
        }

        if (_bombEvent != null)
        {
            _bombEvent.OnPlant += HandlePlant;
            _bombEvent.OnExplosion += HandleExplosion;
        }
    }

    private void HandlePlant()
    {
        _isPlantBomb = true;
    }

    private void InitializeTimers()
    {
        _limitTimer = _limitTime;
        _prevLimitTimer = _limitTimer;

        _bombLimitTimer = _bombLimitTime;
        _prevBombLimitTimer = _bombLimitTimer;

        _timerEvents = new Dictionary<float, Action>
        {
            { 10, () => OnTenSecond?.Invoke() },
            { 30, () => OnThirtySecond?.Invoke() },
            { 60, () => OnOneMinute?.Invoke() },
            { 300, () => OnFiveMinute?.Invoke() }
        };

        _bombTimerEvents = new Dictionary<float, Action>
        {
            { 10, () => OnBombTenSecond?.Invoke() },
            { 30, () => OnBombThirtySecond?.Invoke() },
            { 60, () => OnBombOneMinute?.Invoke() },
            { 300, () => OnBombFiveMinute?.Invoke() }
        };
    }

    /// <summary>previous から current へ減ったときに、またいだ秒数の通知を送る。</summary>
    private static void NotifyThresholds(Dictionary<float, Action> events, float previous, float current)
    {
        foreach (var timerEvent in events)
        {
            if (current <= timerEvent.Key && timerEvent.Key < previous)
            {
                timerEvent.Value?.Invoke();
            }
        }
    }

    /// <summary>脱出の通知を送り、0 になったら爆発させる。isInitial なら外から入れた直後として扱う。</summary>
    private void CheckEscapeTime(float previous, bool isInitial = false)
    {
        _isBombTimeUp = _bombLimitTimer <= 0f;
        if (isInitial && _bombLimitTimer <= 10f)
        {
            OnBombTenSecond?.Invoke();
        }
        else
        {
            NotifyThresholds(_bombTimerEvents, previous, _bombLimitTimer);
        }

        if (_isBombTimeUp)
        {
            StartCoroutine(BombExplosion());
        }
    }

    /// <summary>
    /// 出口に着く前に時間切れになった。爆発に巻き込まれて失敗。
    /// 爆発を見せてから、少し待って OnBombTimeUp (ゲームオーバー) を送る。
    /// </summary>
    private IEnumerator BombExplosion()
    {
        if (_bombEvent != null)
        {
            _bombEvent.Play(BombEvent.EventKind.Explosion);
        }

        yield return new WaitForSeconds(_gameOverDelay + ExtraGameOverDelaySeconds);

        OnBombTimeUp?.Invoke();
    }

    private void HandleExplosion()
    {
        _isExploded = true;
    }

    // ==========================================
    // Debug
    // ==========================================

    [ContextMenu("TimeUp")]
    private void TimeUpDebug()
    {
        // 再生中に右クリックメニューから呼ぶと、次のフレームで時間切れになる
        _limitTimer = 0f;
    }
}
