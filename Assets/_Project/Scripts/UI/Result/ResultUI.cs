using Bomb.Battle;
using Bomb.Core;
using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class ResultUI : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private Animator _animator;

    [SerializeField] private BombEvent _bombEvent;

    [SerializeField, Tooltip("リザルト出た場合に最初に選択されるボタン")]
    private GameObject _setButton;

    [SerializeField, Tooltip("タイトルのシーン名")]
    private string _titleName = "Sc_Title";

    [SerializeField, Tooltip("リザルトのボタン選択の遅れ")]
    [Range(0, 5f)]
    private float _setButtonDelay = 1;

    [SerializeField, Tooltip("リザルトのアニメーションの遅れ")]
    [Range(0, 5f)]
    private float _setAnimatorDelay = 1;

    [SerializeField, Tooltip("サブ目標のテキスト")]
    private TextMeshProUGUI _subTargetText;

    [SerializeField, Tooltip("壊れた物の個数のテキスト")]
    private TextMeshProUGUI _destroyBlockText;

    [Header("Result Screen")]
    [SerializeField, Tooltip("SF 報告書風のリザルト画面。設定されていれば、古い Animator の画面の代わりにこちらを出す")]
    private ResultScreenView _screenView;

    [SerializeField, Tooltip("設置と脱出の残り時間を読むタイマー。未設定ならシーンから探す")]
    private GameTimer _timer;

    [SerializeField, Tooltip("ON なら、サブを全部壊して、下の秒数以内に出口で起爆した人だけを S ランクにする。どちらかが足りなければ、点数が高くても A まで")]
    private bool _requiresFullClearForRankS = false;

    [SerializeField, Tooltip("S ランクになれる、開始から出口で起爆するまでの時間 (秒)。上が ON のときだけ使う")]
    [Range(10f, 600f)]
    private float _rankSMaxSeconds = 120f;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>
    /// サブ目標の数。マップによって数が違う (Sc_Ship は 1 つ) ので、初めて使うときにシーンから数える。
    /// まだ数えていなければ -1。
    /// </summary>
    private int _subTargetMaxCount = -1;

    private int _subTargetCount = 0;

    private int _destroyBlockCount = 0;

    /// <summary>リザルト画面を出す準備を始めたら true。二重に出さないため。</summary>
    private bool _isResultStarted = false;

    /// <summary>脱出した瞬間の設置フェーズの残り時間（秒）。リザルトの残り時間ボーナスに使う。</summary>
    private float _plantRemainingSeconds;

    /// <summary>脱出した瞬間の脱出フェーズの残り時間（秒）。リザルトの残り時間ボーナスに使う。</summary>
    private float _escapeRemainingSeconds;

    /// <summary>開始から出口で起爆するまでにかかった時間 (秒)。</summary>
    private float _clearSeconds;

    /// <summary>古い Animator のリザルト画面を、出すときまで見えなくしておくのに使う。</summary>
    private CanvasGroup _canvasGroup;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>壊したブロックの数。</summary>
    public int DestroyBlockCount => _destroyBlockCount;

    /// <summary>爆弾を付けたサブターゲットの数。</summary>
    public int SubTargetCount => _subTargetCount;

    /// <summary>シーンにあるサブターゲットの数。</summary>
    public int SubTargetMaxCount => GetSubTargetMaxCount();

    /// <summary>クリアのリザルト画面を出し始めたら true。この後にゲームオーバーを出さないために使う。</summary>
    public bool IsResultStarted => _isResultStarted;

    /// <summary>
    /// クリアのリザルトを出してよくなったら true を返す処理。
    /// 最後の爆発の演出 (FinalExplosionDirector) があるシーンだけが入れる。
    /// null なら今まで通り、爆発で物が飛び終わるのを待って出す。
    /// </summary>
    public System.Func<bool> ResultGate { get; set; }

    // ==========================================
    // Private Fields
    // ==========================================

    private void Awake()
    {
        // 待っている間のボタンは画面のすぐ下にあり、縦に長い画面 (16:10 や 4:3) だと下からはみ出して見えるので、出すまで隠す
        if (!TryGetComponent(out _canvasGroup))
        {
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        SetVisible(false);
    }

    private void OnEnable()
    {
        if (_bombEvent == null)
        {
            Debug.LogWarning("BombEventをアタッチして～");
            return;
        }
    }

    private void OnDisable()
    {
        if (_bombEvent == null)
        {
            Debug.LogWarning("BombEventをアタッチして～");
            return;
        }

        _bombEvent.OnEscape -= Result;

        if (_timer != null)
        {
            _timer.OnBombTimeUp -= Result;
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    public void OnRestart()
    {
        LoadScene(SceneManager.GetActiveScene().name, true);
    }


    public void OnTitle()
    {
        LoadScene(_titleName, false);
    }

    public void AddSubTargetCount()
    {
        _subTargetCount++;
        ScoreEvents.Raise(ScoreKind.SubTarget);
        UpdateSubTargetText();
    }

    public void AddDestroyBlockCount()
    {
        _destroyBlockCount++;
        _destroyBlockText.text = $"Destroy Block Count : {_destroyBlockCount}";
    }

    public void RemoveDestroyBlockCount()
    {
        _destroyBlockCount--;
        _destroyBlockText.text = $"Destroy Block Count : {_destroyBlockCount}";
    }

    /// <summary>
    /// 出口の中にいるかを切り替える。中にいる間は、起爆したときに加えて、
    /// 脱出の時間が切れたときもクリアのリザルトを出す。
    /// </summary>
    public void SetClear(bool set)
    {
        if (_timer == null)
        {
            _timer = GameTimer.FindOrCreate();
        }

        // 出入りをくり返しても二重に登録されないよう、いったん外してから付け直す
        _bombEvent.OnEscape -= Result;

        if (_timer != null)
        {
            _timer.OnBombTimeUp -= Result;
        }

        if (!set)
        {
            return;
        }

        _bombEvent.OnEscape += Result;

        if (_timer != null)
        {
            _timer.OnBombTimeUp += Result;
        }
    }

    /// <summary>
    /// シーンにあるサブ目標 (メインでない MainTarget) の数を数える。ステージ選択に出す数も、ここで数えた値を使う。
    /// 1つの物に MainTarget が2つ付いていることがあるので、物ごとに1つと数える。非表示の物は数えない。
    /// チュートリアルのように 1 つも無いシーンでは 0 を返す。
    /// </summary>
    public static int CountSubTargets()
    {
        MainTarget[] targets = FindObjectsByType<MainTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        return targets
            .GroupBy(target => target.gameObject)
            .Count(group => !group.Any(target => target.MainBomb));
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void LoadScene(string sceneName, bool isCursorLocked)
    {
        // Build Settings に無いシーンは読み込めないので、落とさずに直し方をログに出す
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning(
                $"[{nameof(GameOverUI)}] {sceneName} が Build Settings に無いため読み込めない。" +
                "File > Build Profiles でシーンを追加する。",
                this);
            return;
        }

        // 止めたまま読み込むと次のシーンも止まったまま始まってしまう
        Time.timeScale = 1f;
        SetCursorLocked(isCursorLocked);
        SceneManager.LoadScene(sceneName);
    }

    /// <summary>
    /// CursorLocker を止めたり戻したりする。
    /// 止めておかないと、ボタンをクリックした瞬間にカーソルが再び固定されてしまう。
    /// </summary>
    private void SetCursorLocked(bool isLocked)
    {
        CursorLocker locker = FindAnyObjectByType<CursorLocker>();

        if (locker == null)
        {
            Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !isLocked;
            return;
        }

        // 無効にすると CursorLocker 側の OnDisable で固定が外れる
        locker.enabled = isLocked;

        if (isLocked)
        {
            locker.Lock();
        }
    }

    private IEnumerator SetAnimator(bool enabled)
    {
        yield return new WaitForSeconds(enabled ? _setAnimatorDelay : 0);

        SetVisible(enabled);
        _animator.SetBool("Display", enabled);
    }

    private IEnumerator SetButton(bool enabled)
    {
        yield return new WaitForSeconds(enabled ? _setButtonDelay : 0);

        if (enabled)
        {
            EventSystem.current.SetSelectedGameObject(_setButton);
        }
        else
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void Result()
    {
        UpdateSubTargetText();

        if (_screenView != null)
        {
            if (_isResultStarted)
            {
                return;
            }

            _isResultStarted = true;
            CaptureRemainingSeconds();
            StartCoroutine(ShowScreenAfterExplosionRoutine());
            return;
        }

        SetDisplay(true);
    }

    /// <summary>
    /// メインの爆発で物が飛び終わるのを待ってから、SF 報告書風のリザルト画面を出す。
    /// 爆発の終わりが届かなくても、決めた秒数たったら出す。爆発中は時間が止まることがあるので実時間で数える。
    /// </summary>
    private IEnumerator ShowScreenAfterExplosionRoutine()
    {
        ResultScreenData data = _screenView.Data;
        float maxWaitSeconds = data != null ? data.MaxWaitAfterEscapeSeconds : 0f;
        float delaySeconds = data != null ? data.DelayAfterExplosionSeconds : 0f;

        bool isExplosionFinished = false;
        System.Action handleFinished = () => isExplosionFinished = true;
        MainTarget mainTarget = FindMainTarget();

        if (mainTarget != null)
        {
            mainTarget.OnExplosionFinished += handleFinished;
        }

        // 演出の側が出す時を決めるシーンでは、それに任せる。演出が消えたら下の今まで通りの待ち方に戻る
        bool isGated = ResultGate != null;

        while (ResultGate != null && !ResultGate())
        {
            yield return null;
        }

        if (isGated && ResultGate != null)
        {
            isExplosionFinished = true;
            delaySeconds = 0f;
        }

        float elapsed = 0f;

        while (!isExplosionFinished && elapsed < maxWaitSeconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        if (mainTarget != null)
        {
            mainTarget.OnExplosionFinished -= handleFinished;
        }

        yield return new WaitForSecondsRealtime(delaySeconds);

        StopPlayerInput();
        SetCursorLocked(false);

        ResultScreenInfo info = new ResultScreenInfo
        {
            IsCleared = true,
            Reason = string.Empty,
            EnemyKills = EnemyKillCounter.Count,
            SubTargets = _subTargetCount,
            SubTargetMax = GetSubTargetMaxCount(),
            PlantRemainingSeconds = _plantRemainingSeconds,
            EscapeRemainingSeconds = _escapeRemainingSeconds,
            IsRankSLocked = IsRankSLocked(),
        };

        StageRecord.SaveClear(SceneManager.GetActiveScene().name, _screenView.GetRank(info), _clearSeconds);
        _screenView.Play(info);
    }

    /// <summary>
    /// S ランクの条件（サブを全部壊す・基準の秒数以内に起爆する）を満たしていなければ true。
    /// 条件を使わないシーンでは、いつも false。
    /// </summary>
    private bool IsRankSLocked()
    {
        if (!_requiresFullClearForRankS)
        {
            return false;
        }

        return _subTargetCount < GetSubTargetMaxCount() || _clearSeconds > _rankSMaxSeconds;
    }

    /// <summary>
    /// 脱出した瞬間の 2 つの残り時間を覚えておく。
    /// 爆発の演出を待っている間もタイマーが進むことがあるので、リザルトを出すときではなくここで読む。
    /// </summary>
    private void CaptureRemainingSeconds()
    {
        if (_timer == null)
        {
            _timer = GameTimer.FindOrCreate();
        }

        _plantRemainingSeconds = _timer != null ? _timer.PlantRemainingSeconds : 0f;
        _escapeRemainingSeconds = _timer != null ? _timer.EscapeRemainingSeconds : 0f;
        _clearSeconds = _timer != null ? _timer.ElapsedSeconds : float.MaxValue;
    }

    /// <summary>シーンにあるメインの MainTarget。無ければ null。</summary>
    private MainTarget FindMainTarget()
    {
        MainTarget[] targets = FindObjectsByType<MainTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        foreach (MainTarget target in targets)
        {
            if (target.MainBomb)
            {
                return target;
            }
        }

        return null;
    }

    /// <summary>リザルト中にプレイヤーが動かないよう、入力を止める。</summary>
    private void StopPlayerInput()
    {
        PlayerInputReceiver[] receivers = FindObjectsByType<PlayerInputReceiver>(FindObjectsSortMode.None);

        foreach (PlayerInputReceiver receiver in receivers)
        {
            receiver.enabled = false;
        }
    }

    private void UpdateSubTargetText()
    {
        if (_subTargetText != null)
        {
            _subTargetText.text = $"SubTarget : {_subTargetCount} / {GetSubTargetMaxCount()}";
        }
    }

    /// <summary>シーンにあるサブ目標の数。初めて使うときに数えて覚えておく。</summary>
    private int GetSubTargetMaxCount()
    {
        if (_subTargetMaxCount >= 0)
        {
            return _subTargetMaxCount;
        }

        _subTargetMaxCount = CountSubTargets();
        return _subTargetMaxCount;
    }

    /// <summary>古い Animator のリザルト画面を見せるか隠す。隠している間は、ボタンも選べないようにする。</summary>
    private void SetVisible(bool isVisible)
    {
        _canvasGroup.alpha = isVisible ? 1f : 0f;
        _canvasGroup.interactable = isVisible;
        _canvasGroup.blocksRaycasts = isVisible;
    }

    /// <summary>
    /// 表示非表示
    /// </summary>
    /// <param name="enabled"></param>
    private void SetDisplay(bool enabled)
    {
        StartCoroutine(SetButton(enabled));
        StartCoroutine(SetAnimator(enabled));
    }

    // ==========================================
    // Debug
    // ==========================================

    [ContextMenu("Result")]
    private void ResultDebug()
    {
        if (_screenView != null)
        {
            Result();
            return;
        }

        SetDisplay(true);
    }
}
