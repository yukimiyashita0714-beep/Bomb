using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// タイトル画面のボタン処理。「START」でステージ選択を開き、選んだステージ (チュートリアル / Ship) のシーンへ進む。「QUIT」でゲームを終える。
/// ステージ選択が組まれていない (Stage Select Root が空) ときは、「START」でそのまま Game Scene Name のシーンへ進む。
/// </summary>
/// <remarks>
/// タイトル画面ではボタンを押せるように、CursorLocker を止めてカーソルを出しておく。
/// シーンごとの作成は ScreenSetupMenu.SetupTitleScene で自動で行える (今はメニューを外してある)。
/// </remarks>
[DisallowMultipleComponent]
public class TitleUI : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("References")]
    [SerializeField, Tooltip("タイトル画面が出たときに最初に選ばれるボタン")]
    private GameObject _firstSelectedButton;

    [SerializeField, Tooltip("フェードアウトを呼び出す")]
    private FadeOutUI _fadeOutUI;

    [Header("Stage Select")]
    [SerializeField, Tooltip("タイトルのボタン (START / QUIT) の親。ステージ選択を開いている間は隠す")]
    private GameObject _titleButtonsRoot;

    [SerializeField, Tooltip("ステージ選択の画面。最初は隠しておく。空なら「START」でそのままゲームへ進む")]
    private GameObject _stageSelectRoot;

    [SerializeField, Tooltip("ステージ選択を開いたときに最初に選ばれるボタン")]
    private GameObject _firstStageButton;

    [Header("Behaviour")]
    [SerializeField, Tooltip("「START」ボタンで進むゲームのシーンの名前")]
    private string _gameSceneName = "Sc_Ship";

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>連打で何度も読み込まないようにする。</summary>
    private bool _isLoading;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (_fadeOutUI == null)
        {
            _fadeOutUI = FindFirstObjectByType<FadeOutUI>();
        }
    }

    private void Start()
    {
        // ゲームオーバーから戻ってきたときに時間が止まったままにならないようにする
        Time.timeScale = 1f;
        SetCursorLocked(false);

        // 最初はタイトルのボタンを出し、ステージ選択は隠しておく
        if (_stageSelectRoot != null)
        {
            SetStageSelectVisible(false);
            return;
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(_firstSelectedButton);
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>「START」ボタン用。ステージ選択を開く。ステージ選択が無ければ、そのままゲームへ進む。</summary>
    public void OnOpenStageSelect()
    {
        if (_isLoading)
        {
            return;
        }

        if (_stageSelectRoot == null)
        {
            OnStartGame();
            return;
        }

        SetStageSelectVisible(true);
    }

    /// <summary>ステージ選択の「BACK」ボタン用。タイトルのボタンに戻る。</summary>
    public void OnCloseStageSelect()
    {
        if (_isLoading || _stageSelectRoot == null)
        {
            return;
        }

        SetStageSelectVisible(false);
    }

    /// <summary>ステージのボタン用。引数のシーン (Sc_tutorial / Sc_Ship など) へ進む。</summary>
    public void OnStartStage(string sceneName)
    {
        if (_isLoading || string.IsNullOrEmpty(sceneName))
        {
            return;
        }

        _gameSceneName = sceneName;
        OnStartGame();
    }

    /// <summary> 「START」ボタン用。ゲームのシーンへ進む。ここでフェードアウトにStartGameメソッドを入れる </summary>
    public void OnStartGame()
    {
        if (_isLoading)
        {
            return;
        }

        // Build Settings に無いシーンは読み込めないので、落とさずに直し方をログに出す
        if (!Application.CanStreamedLevelBeLoaded(_gameSceneName))
        {
            Debug.LogWarning(
                $"[{nameof(TitleUI)}] {_gameSceneName} が Build Settings に無いため読み込めない。" +
                "File > Build Profiles でシーンを追加する。",
                this);
            return;
        }

        FadeOutUI fadeOutUI = GetFadeOutUI();

        // フェードが見つからないときは、押しても何も起きない状態にしないよう直接読み込む
        if (fadeOutUI == null)
        {
            StartCoroutine(StartGame());
            return;
        }

        fadeOutUI.StartFadeOut(StartGame);
    }

    /// <summary>「QUIT」ボタン用。ゲームを終える。エディタでは再生を止める。</summary>
    public void OnQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>ステージ選択とタイトルのボタンを切り替えて、出した方の最初のボタンを選ぶ。</summary>
    private void SetStageSelectVisible(bool isVisible)
    {
        _stageSelectRoot.SetActive(isVisible);

        if (_titleButtonsRoot != null)
        {
            _titleButtonsRoot.SetActive(!isVisible);
        }

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(isVisible ? _firstStageButton : _firstSelectedButton);
        }
    }

    /// <summary>
    /// フェイドアウト中に呼び出す
    /// 「START」ボタン用。ゲームのシーンへ進む。
    /// </summary>
    private IEnumerator StartGame()
    {
        _isLoading = true;
        SetCursorLocked(true);

        AsyncOperation operation = SceneManager.LoadSceneAsync(_gameSceneName);

        operation.allowSceneActivation = true;

        yield return operation;
    }

    /// <summary>
    /// 使うフェードを返す。
    /// FadeOutUI は DontDestroyOnLoad で残り続けるので、2回目にタイトルへ戻ると
    /// このシーンに置いた方は FadeOutUI 側の Awake で消される。
    /// そのため、残っている方 (FadeOutUI.Instance) を優先して使う。
    /// </summary>
    private FadeOutUI GetFadeOutUI()
    {
        if (FadeOutUI.Instance != null)
        {
            return FadeOutUI.Instance;
        }

        return _fadeOutUI;
    }

    /// <summary>
    /// CursorLocker を止めたり戻したりする。
    /// 止めておかないと、ボタンをクリックした瞬間にカーソルが固定されてしまう。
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
}
