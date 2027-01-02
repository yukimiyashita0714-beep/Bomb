using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// タイトル画面が出るときの動き。爆発の光 → 「GRENADIER」がドンと出る → キャッチコピーとメニューが出る。
/// ステージ選択から戻ったときは、短い動きだけにする。
/// </summary>
/// <remarks>見た目だけを受け持つ。ボタンを押したときの処理は TitleUI にある。</remarks>
[DisallowMultipleComponent]
public class TitleScreenView : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("References")]
    [SerializeField] private RectTransform _logo;
    [SerializeField] private CanvasGroup _logoGroup;
    [SerializeField] private CanvasGroup _taglineGroup;
    [SerializeField] private RectTransform _menu;
    [SerializeField] private CanvasGroup _menuGroup;

    [SerializeField, Tooltip("画面全体に重ねる光")]
    private Image _flash;

    [Header("Timing (秒)")]
    [SerializeField] private float _startDelaySeconds = 0.35f;
    [SerializeField] private float _logoInSeconds = 0.28f;
    [SerializeField] private float _logoShakeSeconds = 0.35f;
    [SerializeField] private float _flashSeconds = 0.5f;
    [SerializeField] private float _menuInSeconds = 0.3f;

    [Header("Look")]
    [SerializeField, Tooltip("「GRENADIER」が出始めるときの大きさ")]
    private float _logoStartScale = 1.7f;

    [SerializeField, Tooltip("「GRENADIER」が出たときの揺れの強さ")]
    private float _logoShakeStrength = 16f;

    [SerializeField, Tooltip("メニューが横から入ってくる距離")]
    private float _menuSlideDistance = 80f;

    [SerializeField] private Color _flashColor = new Color(1f, 0.86f, 0.6f, 1f);

    [SerializeField, Tooltip("「GRENADIER」が出るときの音")]
    private SEType _logoSE = SEType.ResultStamp;

    // ==========================================
    // Private Fields
    // ==========================================

    private Vector2 _logoPosition;
    private Vector2 _menuPosition;
    private bool _hasPlayedIntro;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _logoPosition = _logo.anchoredPosition;
        _menuPosition = _menu.anchoredPosition;
    }

    private void OnEnable()
    {
        StartCoroutine(_hasPlayedIntro ? MenuInRoutine() : IntroRoutine());
        _hasPlayedIntro = true;
    }

    private void OnDisable()
    {
        ShowFinalState();
    }

    // ==========================================
    // Public Methods
    // ==========================================


    // ==========================================
    // Private Methods
    // ==========================================

    private IEnumerator IntroRoutine()
    {
        _logoGroup.alpha = 0f;
        _taglineGroup.alpha = 0f;
        _menuGroup.alpha = 0f;
        SetFlash(0f);

        yield return new WaitForSecondsRealtime(_startDelaySeconds);

        yield return UiTween.Run(_logoInSeconds, t =>
        {
            float eased = t * t * t;
            _logoGroup.alpha = Mathf.Clamp01(t * 2f);
            _logo.localScale = Vector3.one * Mathf.Lerp(_logoStartScale, 1f, eased);
        });

        SEEvents.PlayOneShot(_logoSE);
        StartCoroutine(UiTween.Run(_flashSeconds, t => SetFlash((1f - t) * (1f - t))));

        yield return UiTween.Run(_logoShakeSeconds, t =>
        {
            Vector2 shake = Random.insideUnitCircle * (_logoShakeStrength * (1f - t));
            _logo.anchoredPosition = _logoPosition + shake;
        });

        _logo.anchoredPosition = _logoPosition;
        StartCoroutine(UiTween.Run(_menuInSeconds, t => _taglineGroup.alpha = t));
        yield return MenuInRoutine();
    }

    private IEnumerator MenuInRoutine()
    {
        yield return UiTween.Run(_menuInSeconds, t =>
        {
            float eased = UiTween.EaseOut(t);
            _menuGroup.alpha = eased;
            _menu.anchoredPosition = _menuPosition + Vector2.left * (_menuSlideDistance * (1f - eased));
        });
    }

    private void ShowFinalState()
    {
        _logoGroup.alpha = 1f;
        _taglineGroup.alpha = 1f;
        _menuGroup.alpha = 1f;
        _logo.localScale = Vector3.one;
        _logo.anchoredPosition = _logoPosition;
        _menu.anchoredPosition = _menuPosition;
        SetFlash(0f);
    }

    private void SetFlash(float strength)
    {
        _flash.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flashColor.a * strength);
    }
}
