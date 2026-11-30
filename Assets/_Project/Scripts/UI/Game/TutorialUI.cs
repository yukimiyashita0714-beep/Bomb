using Bomb.Core;
using TMPro;
using UnityEngine;

public class TutorialUI : MonoBehaviour
{
    public enum TutorialKind
    {
        Move,
        Grenade,
        Enemy,
        Bomb,
    }

    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private Animator _animator;

    [SerializeField, Tooltip("チュートリアルのテキスト")]
    private TextMeshProUGUI _tutorialText;

    [SerializeField, Tooltip("チュートリアルのリスト")]
    private string[] _tutorialTextList;

    [SerializeField, Tooltip("表示時間")]
    private float _displayTime = 0f;

    // ==========================================
    // Private Fields
    // ==========================================

    private InputDeviceKind _deviceKind = InputDeviceKind.KeyboardMouse;

    private float _displayTimer = 0f;

    // ==========================================
    // Properties
    // ==========================================

    // ==========================================
    // Events
    // ==========================================

    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnEnable()
    {
        _deviceKind = InputDeviceWatcher.CurrentKind;

        InputDeviceWatcher.OnDeviceKindChanged += HandleDeviceChanged;
    }

    private void Update()
    {
        Tutorial();
    }

    private void OnDisable()
    {
        InputDeviceWatcher.OnDeviceKindChanged -= HandleDeviceChanged;
    }

    // ==========================================
    // Public Methods
    // ==========================================

    public void SetTutorial(TutorialKind kind)
    {
        _tutorialText.text = _tutorialTextList[(int)kind];

        _displayTimer = _displayTime;
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void Tutorial()
    {
        if (0 < _displayTimer)
        {
            _displayTimer -= Time.deltaTime;

            _animator.SetBool("Display", true);

            return;
        }

        _animator.SetBool("Display", false);
    }

    private void HandleDeviceChanged(InputDeviceKind kind)
    {
        _deviceKind = kind;
    }

    // ==========================================
    // Animator
    // ==========================================
}
