using Bomb.Battle;
using Bomb.Core;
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

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>シーンのサブ目標が見つからなかったときの数 (Sc_Main と同じ 3 つ)。</summary>
    private const int DEFAULT_SUB_TARGET_MAX_COUNT = 3;

    /// <summary>
    /// サブ目標の数。マップによって数が違う (Sc_Ship は 1 つ) ので、初めて使うときにシーンから数える。
    /// まだ数えていなければ -1。
    /// </summary>
    private int _subTargetMaxCount = -1;

    private int _subTargetCount = 0;

    private int _destroyBlockCount = 0;

    // ==========================================
    // Private Fields
    // ==========================================

    private void OnEnable()
    {
        if (_bombEvent == null)
        {
            Debug.LogWarning("BombEventをアタッチして～");
            return;
        }

        _bombEvent.OnEscape += Result;
    }

    private void OnDisable()
    {
        if (_bombEvent == null)
        {
            Debug.LogWarning("BombEventをアタッチして～");
            return;
        }

        _bombEvent.OnEscape -= Result;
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
        SetDisplay(true);
    }

    private void UpdateSubTargetText()
    {
        if (_subTargetText != null)
        {
            _subTargetText.text = $"SubTarget : {_subTargetCount} / {GetSubTargetMaxCount()}";
        }
    }

    /// <summary>
    /// シーンにあるサブ目標 (メインでない MainTarget) の数。
    /// 1つの物に MainTarget が2つ付いていることがあるので、物ごとに1つと数える。非表示の物は数えない。
    /// </summary>
    private int GetSubTargetMaxCount()
    {
        if (_subTargetMaxCount >= 0)
        {
            return _subTargetMaxCount;
        }

        MainTarget[] targets = FindObjectsByType<MainTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int count = targets
            .GroupBy(target => target.gameObject)
            .Count(group => !group.Any(target => target.MainBomb));

        _subTargetMaxCount = count > 0 ? count : DEFAULT_SUB_TARGET_MAX_COUNT;
        return _subTargetMaxCount;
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
        SetDisplay(true);
    }
}
