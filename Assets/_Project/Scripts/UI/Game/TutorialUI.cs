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
        SubTarget,
        MainTarget,
        Escape,
        Aim,
    }

    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private Animator _animator;

    [SerializeField, Tooltip("チュートリアルのテキスト")]
    private TextMeshProUGUI _tutorialText;

    [SerializeField, Tooltip("チュートリアルのリスト(キーボード)")]
    private string[] _tutorialKeyBoardTextList;

    [SerializeField, Tooltip("チュートリアルのリスト(ゲームパッド)")]
    private string[] _tutorialGamePadTextList;

    [SerializeField, Tooltip("チュートリアルのリスト(プレイステーション)")]
    private string[] _tutorialPlayStationTextList;

    [SerializeField, Tooltip("チュートリアルのリスト(XBox)")]
    private string[] _tutorialXBoxTextList;

    // ==========================================
    // Private Fields
    // ==========================================

    private InputDeviceKind _deviceKind = InputDeviceKind.KeyboardMouse;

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

    private void OnDisable()
    {
        InputDeviceWatcher.OnDeviceKindChanged -= HandleDeviceChanged;
    }

    // ==========================================
    // Public Methods
    // ==========================================

    public void OpenTutorial(TutorialKind kind)
    {
        switch (_deviceKind)
        {
            case InputDeviceKind.KeyboardMouse:

                _tutorialText.text = _tutorialKeyBoardTextList[(int)kind];

                break;

            case InputDeviceKind.OtherGamepad:

                _tutorialText.text = _tutorialGamePadTextList[(int)kind];

                break;

            case InputDeviceKind.PlayStation:

                _tutorialText.text = _tutorialPlayStationTextList[(int)kind];

                break;

            case InputDeviceKind.Xbox:

                _tutorialText.text = _tutorialXBoxTextList[(int)kind];

                break;
        }

        _animator.SetBool("Display", true);
    }

    public void CloseTutorial()
    {
        _animator.SetBool("Display", false);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void HandleDeviceChanged(InputDeviceKind kind)
    {
        _deviceKind = kind;
    }
}
