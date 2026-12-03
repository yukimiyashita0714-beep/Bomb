using System;
using System.Collections;
using Bomb.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// ゲーム中に Esc（ゲームパッドは START / OPTIONS）でポーズメニューを開閉する。
/// 開いている間は時間と操作を止め、「RESUME」「RETRY」「TITLE」を選べるようにする。
/// 見た目は白と水色の「グリッチ」風。開くと画面がノイズでずれ、PAUSED の文字がバラバラの記号から正しい文字に変わる。
/// 開いている間も、ときどき短く画面がずれる。
/// </summary>
/// <remarks>
/// 時間を止めても入力は読めるので、このコンポーネント自身は Time.timeScale に頼らず動く。演出の時間も Time.unscaledDeltaTime で数える。
/// 表示の切り替えは CanvasGroup で行い、GameObject は有効のままにしておく（無効にすると Esc を受け取れなくなるため）。
/// 演出の途中でもボタンは押せる。閉じるときは演出なしですぐ消す。
/// シーンへの配置は Bomb/Setup/Pause Menu メニューで自動で行える。
/// </remarks>
[DisallowMultipleComponent]
public class PauseMenuUI : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("References")]
    [SerializeField, Tooltip("画面全体の表示/非表示に使う")]
    private CanvasGroup _canvasGroup;

    [SerializeField, Tooltip("ポーズメニューを開いたときに最初に選ばれるボタン")]
    private GameObject _firstSelectedButton;

    [SerializeField, Tooltip("ゲームオーバー中は開かないようにするため。未設定ならシーンから探す")]
    private GameOverUI _gameOverUI;

    [SerializeField, Tooltip("爆破後のリザルト中は開かないようにするため。未設定なら気にしない")]
    private BombEvent _bombEvent;

    [SerializeField, Tooltip("経過時間を出すため。未設定ならシーンから探す")]
    private TimerUI _timerUI;

    [SerializeField, Tooltip("ポーズ中に止めておきたい追加のコンポーネント（カメラの入力など）")]
    private Behaviour[] _disableWhilePaused;

    [Header("Look (グリッチ)")]
    [SerializeField, Tooltip("画面全体に重ねる砂嵐。少しずつずらしてチラつかせる")]
    private RawImage _noise;

    [SerializeField, Tooltip("グリッチのときに横にガタッとずらす中身（背景以外）")]
    private RectTransform _contentRoot;

    [SerializeField, Tooltip("左から滑り込むメニューのまとまり")]
    private RectTransform _sidePanel;

    [SerializeField, Tooltip("右からふわっと出るミッション情報のパネル")]
    private CanvasGroup _infoPanel;

    [SerializeField] private TMP_Text _titleText;

    [SerializeField, Tooltip("PAUSED の後ろに重ねる色ずれ用の文字（水色と濃い青）。グリッチのときに左右にずれる")]
    private TMP_Text[] _titleGhosts;

    [SerializeField, Tooltip("グリッチのときに一瞬だけ出る横長の帯")]
    private Image[] _glitchBars;

    [SerializeField, Tooltip("ミッション情報の中身（経過時間など）を書き込むテキスト")]
    private TMP_Text _statusText;

    [SerializeField, Tooltip("点滅させる「STANDBY」のランプ")]
    private Graphic _standbyLamp;

    [SerializeField, Tooltip("上から順に1つずつ滑り込ませるボタン")]
    private RectTransform[] _buttonItems;

    [Header("Animation (秒。すべて実時間)")]
    [SerializeField, Range(0.02f, 1f), Tooltip("背景が暗くなるまでの時間")]
    private float _fadeInSeconds = 0.12f;

    [SerializeField, Range(0.02f, 1f), Tooltip("左のパネルが滑り込むまでの時間")]
    private float _panelInSeconds = 0.22f;

    [SerializeField, Range(0.05f, 2f), Tooltip("PAUSED の文字がバラバラの記号から正しい文字になるまでの時間")]
    private float _decodeSeconds = 0.45f;

    [SerializeField, Range(0.05f, 1f), Tooltip("開いた瞬間のグリッチの長さ")]
    private float _openGlitchSeconds = 0.3f;

    [SerializeField, Range(0.5f, 10f), Tooltip("開いている間、次の小さなグリッチまでの最短の間隔")]
    private float _idleGlitchMinInterval = 4f;

    [SerializeField, Range(0.5f, 10f), Tooltip("開いている間、次の小さなグリッチまでの最長の間隔")]
    private float _idleGlitchMaxInterval = 8f;

    [SerializeField, Range(0.02f, 0.5f), Tooltip("開いている間の小さなグリッチの長さ")]
    private float _idleGlitchSeconds = 0.12f;

    [SerializeField, Range(0f, 0.3f), Tooltip("ふだんの砂嵐の濃さ")]
    private float _noiseIdleAlpha = 0.02f;

    [SerializeField, Range(0f, 0.5f), Tooltip("グリッチ中の砂嵐の濃さ")]
    private float _noiseGlitchAlpha = 0.12f;

    [SerializeField, Range(1f, 60f), Tooltip("砂嵐が 1 秒に何回切り替わるか。小さいほどチラつきが落ち着く")]
    private float _noiseRefreshRate = 12f;

    [SerializeField, Range(0f, 60f), Tooltip("グリッチで中身が横にずれる最大の量（UI のピクセル）")]
    private float _glitchShift = 24f;

    [SerializeField, Range(0f, 20f), Tooltip("ふだんの色ずれの量（UI のピクセル）")]
    private float _ghostOffset = 4f;

    [SerializeField, Range(0.02f, 1f), Tooltip("ボタン 1 つが滑り込むまでの時間")]
    private float _buttonInSeconds = 0.16f;

    [SerializeField, Range(0f, 0.3f), Tooltip("ボタンとボタンが出てくる間隔")]
    private float _buttonStaggerSeconds = 0.05f;

    [SerializeField, Range(0f, 80f), Tooltip("選んでいるボタンを右にずらす量（UI のピクセル）")]
    private float _selectedShift = 28f;

    [SerializeField, Range(1f, 40f), Tooltip("選んだボタンがずれる速さ")]
    private float _selectedShiftSpeed = 18f;

    [Header("Sound")]
    [SerializeField, Tooltip("ポーズを開いたときの音。None なら鳴らさない")]
    private SEType _openSE = SEType.ResultOpen;

    [Header("Behaviour")]
    [SerializeField, Tooltip("「TITLE」ボタンで戻るシーンの名前")]
    private string _titleSceneName = "Sc_Title";

    // ==========================================
    // Private Fields
    // ==========================================

    private const float PANEL_SLIDE_OFFSET = 160f;
    private const float BUTTON_SLIDE_OFFSET = 120f;
    private const float INFO_SLIDE_OFFSET = 60f;
    private const float LAMP_BLINK_SPEED = 1.5f;
    private const int NOISE_WIDTH = 160;
    private const int NOISE_HEIGHT = 90;
    private const float GHOST_GLITCH_SCALE = 5f;
    private const float GLITCH_BAR_CHANCE = 0.35f;

    /// <summary>デコード中に出すバラバラの記号。</summary>
    private const string SCRAMBLE_CHARACTERS = "!<>-_\\/[]{}=+*^?#$%&01ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private bool _isPaused;

    /// <summary>爆破やゲームオーバーの後は、もうポーズさせない。</summary>
    private bool _isLocked;

    private bool _isLoading;

    private Coroutine _resumeRoutine;
    private Coroutine _openRoutine;
    private Texture2D _noiseTexture;
    private Color _noiseBaseColor;
    private Vector2 _contentBasePosition;
    private Vector2[] _ghostBasePositions;
    private string _titleWord;

    /// <summary>グリッチ中なら残り時間。0 以下ならグリッチしていない。</summary>
    private float _glitchTimer;

    /// <summary>次の小さなグリッチまでの時間。</summary>
    private float _nextIdleGlitchTimer;

    /// <summary>次に砂嵐を切り替えるまでの時間。</summary>
    private float _noiseRefreshTimer;

    private Vector2 _sidePanelBasePosition;
    private Vector2 _infoPanelBasePosition;
    private Vector2[] _buttonBasePositions;
    private CanvasGroup[] _buttonGroups;

    /// <summary>登場の演出でのずれ（0 = 出きった）。</summary>
    private float[] _buttonSlides;

    /// <summary>選ばれているときに右へずらす量。なめらかに動かす。</summary>
    private float[] _buttonShifts;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>ポーズメニューを開いている間 true。</summary>
    public bool IsPaused => _isPaused;

    /// <summary>ポーズしたときに発火する。</summary>
    public event Action OnPaused;

    /// <summary>ポーズを解除したときに発火する。</summary>
    public event Action OnResumed;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        SetVisible(false);

        if (_gameOverUI == null)
        {
            _gameOverUI = FindAnyObjectByType<GameOverUI>();
        }

        if (_timerUI == null)
        {
            _timerUI = FindAnyObjectByType<TimerUI>();
        }

        if (_sidePanel != null)
        {
            _sidePanelBasePosition = _sidePanel.anchoredPosition;
        }

        if (_infoPanel != null)
        {
            _infoPanelBasePosition = ((RectTransform)_infoPanel.transform).anchoredPosition;
        }

        if (_contentRoot != null)
        {
            _contentBasePosition = _contentRoot.anchoredPosition;
        }

        _titleWord = _titleText != null ? _titleText.text : string.Empty;
        CacheGhosts();
        CacheButtons();
        CreateNoiseTexture();
    }

    private void OnEnable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion += HandleExplosion;
        }
    }

    private void Update()
    {
        if (_isPaused)
        {
            UpdateGlitch();
            BlinkLamp();
            UpdateButtonShifts();
        }

        if (!WasPauseKeyPressed())
        {
            return;
        }

        if (_isPaused)
        {
            Resume();
        }
        else
        {
            Pause();
        }
    }

    private void OnDisable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion -= HandleExplosion;
        }
    }

    private void OnDestroy()
    {
        if (_isPaused)
        {
            Time.timeScale = 1f;
        }

        if (_noiseTexture != null)
        {
            Destroy(_noiseTexture);
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>ポーズメニューを開き、時間と操作を止める。</summary>
    public void Pause()
    {
        if (!CanPause())
        {
            return;
        }

        // 閉じた直後に開き直したときに、前回の「1フレーム後に操作を戻す」が走らないようにする
        if (_resumeRoutine != null)
        {
            StopCoroutine(_resumeRoutine);
            _resumeRoutine = null;
        }

        _isPaused = true;
        Time.timeScale = 0f;
        SetGameplayEnabled(false);
        SetCursorLocked(false);
        SetVisible(true);
        WriteStatus();
        SelectFirstButton();
        BgmEvents.SetDucked(true);
        SEEvents.PlayOneShot(_openSE);

        StopOpenRoutine();
        _openRoutine = StartCoroutine(OpenRoutine());

        OnPaused?.Invoke();
    }

    /// <summary>ポーズメニューを閉じてゲームに戻る。</summary>
    public void Resume()
    {
        if (!_isPaused || _isLoading)
        {
            return;
        }

        _isPaused = false;
        Time.timeScale = 1f;
        StopOpenRoutine();
        EndGlitch();
        SetVisible(false);

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        _resumeRoutine = StartCoroutine(ResumeRoutine());
        BgmEvents.SetDucked(false);

        OnResumed?.Invoke();
    }

    /// <summary>「RETRY」ボタン用。今のシーンを最初からやり直す。</summary>
    public void OnRetry()
    {
        LoadScene(SceneManager.GetActiveScene().name, true);
    }

    /// <summary>「TITLE」ボタン用。タイトル画面に戻る。</summary>
    public void OnBackToTitle()
    {
        LoadScene(_titleSceneName, false);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private bool CanPause()
    {
        if (_isPaused || _isLocked || _isLoading)
        {
            return false;
        }

        if (_gameOverUI != null && _gameOverUI.IsShown)
        {
            return false;
        }

        // ほかの画面がすでに時間を止めているときは、そちらの表示を優先する
        return Time.timeScale > 0f;
    }

    private void HandleExplosion()
    {
        _isLocked = true;
    }

    /// <summary>
    /// 開くときの演出。背景 → 大きなグリッチと同時にメニューが滑り込み、PAUSED がバラバラの記号から正しい文字になる → ボタンが順に出る。
    /// ボタンは最初から押せるので、演出を待たずに RESUME してよい。
    /// </summary>
    private IEnumerator OpenRoutine()
    {
        PrepareForOpen();

        // 1. 背景が暗くなる
        yield return TweenRoutine(_fadeInSeconds, t => _canvasGroup.alpha = t);

        // 2. 画面が大きくガタつく中、メニューが滑り込み、右の情報がふわっと出る
        StartGlitch(_openGlitchSeconds);
        StartCoroutine(InfoInRoutine());
        StartCoroutine(DecodeRoutine());
        yield return TweenRoutine(_panelInSeconds, t => SetSidePanelProgress(EaseOutCubic(t)));

        // 4. ボタンが左から 1 つずつ滑り込む
        for (int i = 0; i < _buttonItems.Length; i++)
        {
            StartCoroutine(ButtonInRoutine(i));
            yield return WaitRoutine(_buttonStaggerSeconds);
        }

        yield return WaitRoutine(_buttonInSeconds);
        _openRoutine = null;
    }

    /// <summary>演出の前に、パネル・文字・ボタンを最初の状態にそろえる。</summary>
    private void PrepareForOpen()
    {
        _canvasGroup.alpha = 0f;
        SetSidePanelProgress(0f);
        SetInfoProgress(0f);
        SetTitle(string.Empty);
        _nextIdleGlitchTimer = NextIdleGlitchInterval();

        for (int i = 0; i < _buttonItems.Length; i++)
        {
            _buttonSlides[i] = 1f;
            _buttonShifts[i] = 0f;
            ApplyButtonPosition(i);
        }
    }

    /// <summary>演出を途中で止め、すべて出し切った状態にする。</summary>
    private void StopOpenRoutine()
    {
        if (_openRoutine == null)
        {
            return;
        }

        // DecodeRoutine などの子の演出もまとめて止める（ResumeRoutine はこの後で始めるので巻き込まない）
        StopAllCoroutines();
        _openRoutine = null;

        SetSidePanelProgress(1f);
        SetInfoProgress(1f);
        SetTitle(_titleWord);
        EndGlitch();

        for (int i = 0; i < _buttonItems.Length; i++)
        {
            _buttonSlides[i] = 0f;
            ApplyButtonPosition(i);
        }
    }

    private IEnumerator InfoInRoutine()
    {
        yield return TweenRoutine(_panelInSeconds, t => SetInfoProgress(EaseOutCubic(t)));
    }

    private IEnumerator ButtonInRoutine(int index)
    {
        yield return TweenRoutine(_buttonInSeconds, t =>
        {
            _buttonSlides[index] = 1f - EaseOutCubic(t);
            ApplyButtonPosition(index);
        });
    }

    private void SetSidePanelProgress(float progress)
    {
        if (_sidePanel != null)
        {
            _sidePanel.anchoredPosition = _sidePanelBasePosition + Vector2.left * (PANEL_SLIDE_OFFSET * (1f - progress));
        }
    }

    private void SetInfoProgress(float progress)
    {
        if (_infoPanel == null)
        {
            return;
        }

        ((RectTransform)_infoPanel.transform).anchoredPosition = _infoPanelBasePosition + Vector2.right * (INFO_SLIDE_OFFSET * (1f - progress));
        _infoPanel.alpha = progress;
    }

    /// <summary>登場のずれと、選ばれているときのずれを足して、ボタンの位置と透明度を決める。</summary>
    private void ApplyButtonPosition(int index)
    {
        RectTransform item = _buttonItems[index];

        if (item == null)
        {
            return;
        }

        float offsetX = -BUTTON_SLIDE_OFFSET * _buttonSlides[index] + _buttonShifts[index];
        item.anchoredPosition = _buttonBasePositions[index] + new Vector2(offsetX, 0f);
        _buttonGroups[index].alpha = 1f - _buttonSlides[index];
    }

    /// <summary>選ばれているボタンだけ、なめらかに右へずらす。</summary>
    private void UpdateButtonShifts()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        float lerp = 1f - Mathf.Exp(-_selectedShiftSpeed * Time.unscaledDeltaTime);

        for (int i = 0; i < _buttonItems.Length; i++)
        {
            if (_buttonItems[i] == null)
            {
                continue;
            }

            float target = _buttonItems[i].gameObject == selected ? _selectedShift : 0f;
            _buttonShifts[i] = Mathf.Lerp(_buttonShifts[i], target, lerp);
            ApplyButtonPosition(i);
        }
    }

    /// <summary>右のパネルに、今のミッションの状況を書き込む。</summary>
    private void WriteStatus()
    {
        if (_statusText == null)
        {
            return;
        }

        string elapsed = _timerUI != null ? FormatTime(_timerUI.ElapsedSeconds) : "--:--";
        string remaining = _timerUI != null ? FormatTime(_timerUI.RemainingSeconds) : "--:--";

        _statusText.text =
            $"ELAPSED<pos=55%>{elapsed}\n" +
            $"TIME LEFT<pos=55%>{remaining}\n" +
            "UNIT<pos=55%>TEAM A\n" +
            "STATUS<pos=55%>SUSPENDED";
    }

    private void BlinkLamp()
    {
        if (_standbyLamp == null)
        {
            return;
        }

        Color color = _standbyLamp.color;
        color.a = Mathf.PingPong(Time.unscaledTime * LAMP_BLINK_SPEED, 1f) > 0.5f ? 1f : 0.2f;
        _standbyLamp.color = color;
    }

    /// <summary>
    /// 操作とカーソル固定を戻すのは1フレーム後にする。
    /// 同じフレームに戻すと、閉じるのに使った Esc を CursorLocker が拾ってカーソル固定を外したり、
    /// 決定に使った Space でジャンプしたりしてしまうため。
    /// </summary>
    private IEnumerator ResumeRoutine()
    {
        yield return null;

        SetGameplayEnabled(true);
        SetCursorLocked(true);
        _resumeRoutine = null;
    }

    /// <summary>
    /// PAUSED を、バラバラの記号から左の文字から順に正しい文字へ変えていく。
    /// まだ決まっていない文字は、フレームごとに別の記号に入れ替える。
    /// </summary>
    private IEnumerator DecodeRoutine()
    {
        yield return TweenRoutine(_decodeSeconds, t =>
        {
            int fixedCount = Mathf.FloorToInt(t * _titleWord.Length);
            char[] characters = new char[_titleWord.Length];

            for (int i = 0; i < characters.Length; i++)
            {
                bool isFixed = i < fixedCount || char.IsWhiteSpace(_titleWord[i]);
                characters[i] = isFixed
                    ? _titleWord[i]
                    : SCRAMBLE_CHARACTERS[UnityEngine.Random.Range(0, SCRAMBLE_CHARACTERS.Length)];
            }

            SetTitle(new string(characters));
        });
    }

    /// <summary>seconds 秒かけて apply に 0→1 を渡す。時間が止まっていても進む。</summary>
    private static IEnumerator TweenRoutine(float seconds, Action<float> apply)
    {
        float elapsed = 0f;

        while (elapsed < seconds)
        {
            apply(Mathf.Clamp01(elapsed / seconds));
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        apply(1f);
    }

    private static IEnumerator WaitRoutine(float seconds)
    {
        float elapsed = 0f;

        while (elapsed < seconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
    }

    /// <summary>ボタンの元の位置を覚え、フェード用の CanvasGroup を付けておく。</summary>
    private void CacheButtons()
    {
        if (_buttonItems == null)
        {
            _buttonItems = new RectTransform[0];
        }

        int count = _buttonItems.Length;
        _buttonBasePositions = new Vector2[count];
        _buttonGroups = new CanvasGroup[count];
        _buttonSlides = new float[count];
        _buttonShifts = new float[count];

        for (int i = 0; i < count; i++)
        {
            if (_buttonItems[i] == null)
            {
                continue;
            }

            _buttonBasePositions[i] = _buttonItems[i].anchoredPosition;

            if (!_buttonItems[i].TryGetComponent(out _buttonGroups[i]))
            {
                _buttonGroups[i] = _buttonItems[i].gameObject.AddComponent<CanvasGroup>();
            }
        }
    }

    private bool WasPauseKeyPressed()
    {
        // キーボードやゲームパッドが接続されていない環境では current が null になる
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            return true;
        }

        return Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
    }

    private void SelectFirstButton()
    {
        if (EventSystem.current == null)
        {
            return;
        }

        // 同じボタンを選び直しても見た目が更新されないため、一度外してから選ぶ
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(_firstSelectedButton);
    }

    private void SetVisible(bool isVisible)
    {
        if (_canvasGroup == null)
        {
            return;
        }

        _canvasGroup.alpha = isVisible ? 1f : 0f;
        _canvasGroup.interactable = isVisible;
        _canvasGroup.blocksRaycasts = isVisible;
    }

    /// <summary>
    /// プレイヤーの移動・ジャンプ・投げの入力を止めたり戻したりする。
    /// 時間を止めても入力は読めてしまい、投げの長押しなどが進んでしまうため。
    /// </summary>
    private void SetGameplayEnabled(bool isEnabled)
    {
        PlayerInputReceiver[] receivers = FindObjectsByType<PlayerInputReceiver>(FindObjectsSortMode.None);

        foreach (PlayerInputReceiver receiver in receivers)
        {
            receiver.enabled = isEnabled;
        }

        PlayerThrower[] throwers = FindObjectsByType<PlayerThrower>(FindObjectsSortMode.None);

        foreach (PlayerThrower thrower in throwers)
        {
            thrower.enabled = isEnabled;
        }

        if (_disableWhilePaused == null)
        {
            return;
        }

        foreach (Behaviour behaviour in _disableWhilePaused)
        {
            if (behaviour != null)
            {
                behaviour.enabled = isEnabled;
            }
        }
    }

    private void LoadScene(string sceneName, bool isCursorLocked)
    {
        if (_isLoading)
        {
            return;
        }

        // Build Settings に無いシーンは読み込めないので、落とさずに直し方をログに出す
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning(
                $"[{nameof(PauseMenuUI)}] {sceneName} が Build Settings に無いため読み込めない。" +
                "File > Build Profiles でシーンを追加する。",
                this);
            return;
        }

        _isLoading = true;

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

    // ------------------------------------------
    // グリッチ
    // ------------------------------------------

    private void StartGlitch(float seconds)
    {
        _glitchTimer = Mathf.Max(_glitchTimer, seconds);
    }

    /// <summary>グリッチを止め、ずらしたものを元の位置に戻す。</summary>
    private void EndGlitch()
    {
        _glitchTimer = 0f;
        ApplyGlitch(false);
    }

    /// <summary>グリッチ中なら画面をガタつかせ、そうでなければ次の小さなグリッチまでの時間を数える。</summary>
    private void UpdateGlitch()
    {
        UpdateNoise();

        if (_glitchTimer > 0f)
        {
            _glitchTimer -= Time.unscaledDeltaTime;
            ApplyGlitch(_glitchTimer > 0f);
            return;
        }

        _nextIdleGlitchTimer -= Time.unscaledDeltaTime;

        if (_nextIdleGlitchTimer <= 0f)
        {
            _nextIdleGlitchTimer = NextIdleGlitchInterval();
            StartGlitch(_idleGlitchSeconds);
        }
    }

    /// <summary>中身・色ずれの文字・帯を、グリッチ中ならランダムにずらし、そうでなければ元に戻す。</summary>
    private void ApplyGlitch(bool isGlitching)
    {
        if (_contentRoot != null)
        {
            float shiftX = isGlitching ? UnityEngine.Random.Range(-_glitchShift, _glitchShift) : 0f;
            _contentRoot.anchoredPosition = _contentBasePosition + new Vector2(shiftX, 0f);
        }

        if (_titleGhosts != null)
        {
            float scale = isGlitching ? GHOST_GLITCH_SCALE : 1f;

            for (int i = 0; i < _titleGhosts.Length; i++)
            {
                if (_titleGhosts[i] == null)
                {
                    continue;
                }

                // 1 つ目は左、2 つ目は右にずらす。グリッチ中は大きく、ランダムに
                float direction = i % 2 == 0 ? -1f : 1f;
                float jitter = isGlitching ? UnityEngine.Random.Range(0.5f, 1.5f) : 1f;
                _titleGhosts[i].rectTransform.anchoredPosition =
                    _ghostBasePositions[i] + new Vector2(direction * _ghostOffset * scale * jitter, 0f);
            }
        }

        if (_glitchBars == null)
        {
            return;
        }

        foreach (Image bar in _glitchBars)
        {
            if (bar == null)
            {
                continue;
            }

            bool isVisible = isGlitching && UnityEngine.Random.value < GLITCH_BAR_CHANCE;
            bar.enabled = isVisible;

            if (isVisible)
            {
                RectTransform rect = bar.rectTransform;
                rect.anchoredPosition = new Vector2(UnityEngine.Random.Range(-200f, 200f), UnityEngine.Random.Range(-500f, 500f));
                rect.sizeDelta = new Vector2(UnityEngine.Random.Range(300f, 1400f), UnityEngine.Random.Range(2f, 18f));
            }
        }
    }

    private float NextIdleGlitchInterval()
    {
        return UnityEngine.Random.Range(_idleGlitchMinInterval, Mathf.Max(_idleGlitchMinInterval, _idleGlitchMaxInterval));
    }

    /// <summary>砂嵐をずらしてチラつかせ、グリッチ中は濃くする。</summary>
    private void UpdateNoise()
    {
        if (_noise == null)
        {
            return;
        }

        // ふだんは決まった間隔でだけ切り替えてチラつきを抑える。グリッチ中は毎フレーム切り替えて荒らす
        bool isGlitching = _glitchTimer > 0f;
        _noiseRefreshTimer -= Time.unscaledDeltaTime;

        if (isGlitching || _noiseRefreshTimer <= 0f)
        {
            _noiseRefreshTimer = 1f / _noiseRefreshRate;

            Rect rect = _noise.uvRect;
            rect.x = UnityEngine.Random.value;
            rect.y = UnityEngine.Random.value;
            _noise.uvRect = rect;
        }

        Color color = _noiseBaseColor;
        color.a = isGlitching ? _noiseGlitchAlpha : _noiseIdleAlpha;
        _noise.color = color;
    }

    /// <summary>白と透明のランダムな点で、砂嵐のテクスチャを作る。</summary>
    private void CreateNoiseTexture()
    {
        if (_noise == null)
        {
            return;
        }

        _noiseTexture = new Texture2D(NOISE_WIDTH, NOISE_HEIGHT, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point,
        };

        Color[] pixels = new Color[NOISE_WIDTH * NOISE_HEIGHT];

        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color(1f, 1f, 1f, UnityEngine.Random.value);
        }

        _noiseTexture.SetPixels(pixels);
        _noiseTexture.Apply();

        _noise.texture = _noiseTexture;
        _noise.uvRect = new Rect(0f, 0f, 1f, 1f);
        _noiseBaseColor = _noise.color;
    }

    /// <summary>色ずれ用の文字の元の位置を覚えておく。</summary>
    private void CacheGhosts()
    {
        if (_titleGhosts == null)
        {
            _titleGhosts = new TMP_Text[0];
        }

        _ghostBasePositions = new Vector2[_titleGhosts.Length];

        for (int i = 0; i < _titleGhosts.Length; i++)
        {
            if (_titleGhosts[i] != null)
            {
                _ghostBasePositions[i] = _titleGhosts[i].rectTransform.anchoredPosition;
            }
        }
    }

    /// <summary>PAUSED と、その色ずれ用の文字をまとめて書き換える。</summary>
    private void SetTitle(string text)
    {
        if (_titleText != null)
        {
            _titleText.text = text;
        }

        foreach (TMP_Text ghost in _titleGhosts)
        {
            if (ghost != null)
            {
                ghost.text = text;
            }
        }
    }

    private static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return $"{total / 60:00}:{total % 60:00}";
    }

    private static float EaseOutCubic(float t)
    {
        float inverse = 1f - t;
        return 1f - inverse * inverse * inverse;
    }
}
