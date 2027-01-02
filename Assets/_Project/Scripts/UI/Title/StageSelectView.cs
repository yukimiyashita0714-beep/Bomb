using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// ステージ選択の画面。立体の地図に並んだ建物を選ぶと、照準が動き、右の写真と情報が切り替わる。
/// 決定すると照準が寄り、TitleUI にシーンの読み込みを頼む。
/// </summary>
/// <remarks>
/// どれを選んでいるかは EventSystem の選択を見て決めるので、マウス・キーボード・コントローラーのどれでも同じに動く。
/// シーンの読み込みは TitleUI、クリアの記録は StageRecord が受け持つ。
/// </remarks>
[DisallowMultipleComponent]
public class StageSelectView : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    /// <summary>1 ステージ分の部品と情報。</summary>
    [Serializable]
    private struct StageEntry
    {
        [Tooltip("進むシーンの名前")]
        public string SceneName;

        public Button Button;
        public IsoBuildingGraphic Building;

        [Tooltip("「STAGE 1」などの札")]
        public CanvasGroup Label;

        [Tooltip("照準が合う位置")]
        public RectTransform ReticleAnchor;

        public Texture Photo;
        public string Title;

        [Tooltip("クリア済みのときだけ、地図に出す印")]
        public GameObject ClearMark;

        [Tooltip("制限時間 (秒)。メニュー Bomb/UI/Update Stage Numbers でステージのシーンから読み直せる")]
        public float LimitSeconds;

        [Tooltip("サブターゲットの数。上と同じメニューで読み直せる")]
        public int SubTargetCount;
    }

    [Header("References")]
    [SerializeField] private TitleUI _titleUI;
    [SerializeField] private StageEntry[] _stages = new StageEntry[0];
    [SerializeField] private MapPathGraphic _path;
    [SerializeField] private RectTransform _reticle;

    [SerializeField, Tooltip("画面全体に重ねる光")]
    private Image _flash;

    [SerializeField, Tooltip("この画面を開いている間は隠す物 (タイトルの 3D の背景)")]
    private GameObject[] _hiddenWhileOpen = new GameObject[0];

    [Header("Info")]
    [SerializeField] private RectTransform _panel;
    [SerializeField] private CanvasGroup _panelGroup;
    [SerializeField] private RawImage _photo;

    [SerializeField, Tooltip("写真が切り替わるときだけ出す、横すじのノイズ")]
    private RectTransform[] _noiseBars = new RectTransform[0];

    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _limitText;
    [SerializeField] private TMP_Text _subTargetText;

    [SerializeField, Tooltip("写真より下の文字をまとめた物。切り替わるときに浮かび上がらせる")]
    private CanvasGroup _infoGroup;

    [SerializeField, Tooltip("クリア済みのときだけ出す物 (CLEAR の印・ランク・最速時間)")]
    private GameObject _clearedRoot;

    [SerializeField, Tooltip("まだクリアしていないときだけ出す物")]
    private GameObject _notClearedRoot;

    [SerializeField] private TMP_Text _rankText;
    [SerializeField] private TMP_Text _bestTimeText;

    [Header("Open (秒)")]
    [SerializeField] private float _flashSeconds = 0.45f;
    [SerializeField] private float _pathSeconds = 0.6f;
    [SerializeField] private float _riseSeconds = 0.45f;
    [SerializeField] private float _riseIntervalSeconds = 0.14f;
    [SerializeField] private float _panelInSeconds = 0.35f;

    [Header("Select (秒)")]
    [SerializeField, Tooltip("照準が次の建物へ動く速さ。大きいほど速い")]
    private float _followSpeed = 14f;

    [SerializeField] private float _glitchSeconds = 0.22f;
    [SerializeField] private float _infoInSeconds = 0.25f;

    [SerializeField, Tooltip("選んだ建物が浮く高さ")]
    private float _liftHeight = 14f;

    [Header("Decide (秒)")]
    [SerializeField] private float _decideSeconds = 0.4f;

    [SerializeField, Tooltip("決定したとき、照準がどこまで小さくなるか (倍率)")]
    private float _decideReticleScale = 0.55f;

    [Header("Look")]
    [SerializeField] private Color _flashColor = new Color(1f, 0.86f, 0.6f, 1f);

    [SerializeField, Tooltip("最速時間の記録が無いときの文字")]
    private string _noTimeLabel = "-:--";

    [SerializeField, Tooltip("写真が切り替わるときの音")]
    private SEType _switchSE = SEType.None;

    // ==========================================
    // Private Fields
    // ==========================================

    private const float GLITCH_STEP_SECONDS = 0.04f;

    private Vector2 _panelPosition;
    private Vector2[] _buildingPositions;
    private float[] _highlights;
    private InputSystemUIInputModule _inputModule;
    private GameObject _lastSelected;
    private Coroutine _infoRoutine;
    private int _currentIndex = -1;
    private bool _isDeciding;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _panelPosition = _panel.anchoredPosition;
        _buildingPositions = new Vector2[_stages.Length];
        _highlights = new float[_stages.Length];

        for (int i = 0; i < _stages.Length; i++)
        {
            int index = i;
            _buildingPositions[i] = _stages[i].Building.rectTransform.anchoredPosition;
            _stages[i].Button.onClick.AddListener(() => OnDecide(index));
        }
    }

    private void OnEnable()
    {
        _isDeciding = false;
        _currentIndex = -1;
        _lastSelected = null;
        _reticle.localScale = Vector3.one;
        SetHiddenObjectsVisible(false);
        StartCoroutine(OpenRoutine());
    }

    private void OnDisable()
    {
        _infoRoutine = null;
        SetHiddenObjectsVisible(true);
    }

    private void Update()
    {
        if (!_isDeciding)
        {
            UpdateSelection();
            UpdateCancel();
        }

        UpdateMap();
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>ステージのボタン用。演出を見せてから、そのステージへ進む。</summary>
    public void OnDecide(int index)
    {
        if (_isDeciding || index < 0 || index >= _stages.Length)
        {
            return;
        }

        // 読み込めないシーンでは演出に入らず、TitleUI に直し方をログに出してもらう
        if (!Application.CanStreamedLevelBeLoaded(_stages[index].SceneName))
        {
            _titleUI.OnStartStage(_stages[index].SceneName);
            return;
        }

        StartCoroutine(DecideRoutine(index));
    }

    /// <summary>「BACK」ボタン用。タイトルへ戻る。</summary>
    public void OnBack()
    {
        if (!_isDeciding)
        {
            _titleUI.OnCloseStageSelect();
        }
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private IEnumerator OpenRoutine()
    {
        _path.SetProgress(0f);
        _panelGroup.alpha = 0f;

        foreach (StageEntry stage in _stages)
        {
            stage.Building.SetRise(0f);
            stage.Label.alpha = 0f;
            stage.ClearMark.SetActive(StageRecord.IsCleared(stage.SceneName));
        }

        StartCoroutine(UiTween.Run(_flashSeconds, t => SetFlash((1f - t) * (1f - t))));
        StartCoroutine(UiTween.Run(_pathSeconds, t => _path.SetProgress(UiTween.EaseOut(t))));
        StartCoroutine(UiTween.Run(_panelInSeconds, t =>
        {
            float eased = UiTween.EaseOut(t);
            _panelGroup.alpha = eased;
            _panel.anchoredPosition = _panelPosition + Vector2.right * (120f * (1f - eased));
        }));

        foreach (StageEntry stage in _stages)
        {
            StageEntry target = stage;
            StartCoroutine(UiTween.Run(_riseSeconds, t =>
            {
                target.Building.SetRise(UiTween.EaseOutBack(t));
                target.Label.alpha = t;
            }));

            yield return new WaitForSecondsRealtime(_riseIntervalSeconds);
        }
    }

    /// <summary>EventSystem で選ばれているボタンに合わせて、情報を切り替える。</summary>
    private void UpdateSelection()
    {
        EventSystem eventSystem = EventSystem.current;

        if (eventSystem == null)
        {
            return;
        }

        GameObject selected = eventSystem.currentSelectedGameObject;

        // 何も無い所をクリックして選択が外れると、コントローラーで動かせなくなるので選び直す
        if (selected == null)
        {
            eventSystem.SetSelectedGameObject(_lastSelected != null ? _lastSelected : _stages[0].Button.gameObject);
            return;
        }

        _lastSelected = selected;

        for (int i = 0; i < _stages.Length; i++)
        {
            if (selected == _stages[i].Button.gameObject)
            {
                ShowStage(i);
                return;
            }
        }
    }

    /// <summary>キャンセルのボタン (Esc / B) でもタイトルへ戻れるようにする。</summary>
    private void UpdateCancel()
    {
        if (_inputModule == null && EventSystem.current != null)
        {
            _inputModule = EventSystem.current.GetComponent<InputSystemUIInputModule>();
        }

        if (_inputModule != null && _inputModule.cancel != null && _inputModule.cancel.action.WasPressedThisFrame())
        {
            OnBack();
        }
    }

    private void ShowStage(int index)
    {
        if (_currentIndex == index)
        {
            return;
        }

        bool isFirst = _currentIndex < 0;
        _currentIndex = index;

        if (isFirst)
        {
            _reticle.position = _stages[index].ReticleAnchor.position;
            _reticle.sizeDelta = _stages[index].ReticleAnchor.sizeDelta;
        }

        if (_infoRoutine != null)
        {
            StopCoroutine(_infoRoutine);
        }

        _infoRoutine = StartCoroutine(SwitchInfoRoutine(_stages[index]));
    }

    /// <summary>写真を一瞬乱してから切り替え、情報を浮かび上がらせる。</summary>
    private IEnumerator SwitchInfoRoutine(StageEntry stage)
    {
        ApplyInfo(stage);
        _infoGroup.alpha = 0f;

        if (_switchSE != SEType.None)
        {
            SEEvents.PlayOneShot(_switchSE);
        }

        SetNoiseVisible(true);

        for (float elapsed = 0f; elapsed < _glitchSeconds; elapsed += GLITCH_STEP_SECONDS)
        {
            if (elapsed >= _glitchSeconds * 0.4f)
            {
                _photo.texture = stage.Photo;
            }

            ShakePhoto();
            yield return new WaitForSecondsRealtime(GLITCH_STEP_SECONDS);
        }

        _photo.texture = stage.Photo;
        _photo.uvRect = new Rect(0f, 0f, 1f, 1f);
        _photo.color = Color.white;
        SetNoiseVisible(false);

        yield return UiTween.Run(_infoInSeconds, t => _infoGroup.alpha = t);
        _infoRoutine = null;
    }

    private void ApplyInfo(StageEntry stage)
    {
        bool isCleared = StageRecord.IsCleared(stage.SceneName);
        float bestSeconds = StageRecord.GetBestSeconds(stage.SceneName);

        _titleText.text = stage.Title;
        _limitText.text = FormatTime(stage.LimitSeconds);
        _subTargetText.text = stage.SubTargetCount.ToString();
        _clearedRoot.SetActive(isCleared);
        _notClearedRoot.SetActive(!isCleared);
        _rankText.text = StageRecord.GetBestRank(stage.SceneName);
        _bestTimeText.text = bestSeconds > 0f ? FormatTime(bestSeconds) : _noTimeLabel;
    }

    /// <summary>秒を「分:秒」にする。</summary>
    private static string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        return $"{total / 60}:{total % 60:00}";
    }

    private void ShakePhoto()
    {
        _photo.uvRect = new Rect(UnityEngine.Random.Range(-0.08f, 0.08f), UnityEngine.Random.Range(-0.03f, 0.03f), 1f, 1f);
        _photo.color = UnityEngine.Random.value < 0.5f ? new Color(0.45f, 0.95f, 1f, 1f) : new Color(1f, 0.6f, 0.55f, 1f);
        Rect rect = _photo.rectTransform.rect;

        foreach (RectTransform bar in _noiseBars)
        {
            bar.anchoredPosition = new Vector2(0f, UnityEngine.Random.Range(rect.yMin, rect.yMax));
            bar.sizeDelta = new Vector2(bar.sizeDelta.x, UnityEngine.Random.Range(4f, 34f));
        }
    }

    /// <summary>建物の色と高さ、照準の位置を、選んでいる物へなめらかに寄せる。</summary>
    private void UpdateMap()
    {
        float follow = 1f - Mathf.Exp(-_followSpeed * Time.unscaledDeltaTime);

        for (int i = 0; i < _stages.Length; i++)
        {
            _highlights[i] = Mathf.Lerp(_highlights[i], i == _currentIndex ? 1f : 0f, follow);
            _stages[i].Building.SetHighlight(_highlights[i]);
            _stages[i].Building.rectTransform.anchoredPosition = _buildingPositions[i] + Vector2.up * (_liftHeight * _highlights[i]);
        }

        if (_currentIndex < 0)
        {
            return;
        }

        RectTransform anchor = _stages[_currentIndex].ReticleAnchor;
        _reticle.position = Vector3.Lerp(_reticle.position, anchor.position, follow);
        _reticle.sizeDelta = Vector2.Lerp(_reticle.sizeDelta, anchor.sizeDelta, follow);
    }

    private IEnumerator DecideRoutine(int index)
    {
        _isDeciding = true;
        ShowStage(index);

        yield return UiTween.Run(_decideSeconds, t =>
        {
            _reticle.localScale = Vector3.one * Mathf.Lerp(1f, _decideReticleScale, UiTween.EaseOut(t));
            SetFlash(t > 0.5f ? (1f - t) * 0.5f : 0f);
        });

        SetFlash(0f);
        _titleUI.OnStartStage(_stages[index].SceneName);
    }

    private void SetNoiseVisible(bool isVisible)
    {
        foreach (RectTransform bar in _noiseBars)
        {
            bar.gameObject.SetActive(isVisible);
        }
    }

    private void SetHiddenObjectsVisible(bool isVisible)
    {
        foreach (GameObject target in _hiddenWhileOpen)
        {
            if (target != null)
            {
                target.SetActive(isVisible);
            }
        }
    }

    private void SetFlash(float strength)
    {
        _flash.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flashColor.a * strength);
    }
}
