using Bomb.Core;
using UnityEngine;

public class TutorialObject : MonoBehaviour
{
    private enum Frag
    {
        Start,
        BombPlant,
        BombEscape,
        BombExplosion,
    }

    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("References")]
    [SerializeField, Tooltip("イベントを受け取ったら削除する")]
    private BombEvent _bombEvent;

    [SerializeField, Tooltip("チュートリアルを表示する信号を送る")]
    private TutorialUI _tutorialUI;

    [SerializeField, Tooltip("フェードインしたら反応する")]
    private FadeOutUI _fadeOutUI;

    [SerializeField, Tooltip("チュートリアルの判定コライダー")]
    private Collider _collider;

    [Header("Contexts")]
    [SerializeField, Tooltip("エリアを展開するフラグ")]
    private Frag[] _enableFrag;

    [SerializeField, Tooltip("エリアを閉じるフラグ")]
    private Frag[] _disableFrag;

    [SerializeField, Tooltip("チュートリアルの種類を確認する")]
    private TutorialUI.TutorialKind _tutorialKind;

    // ==========================================
    // Private Fields
    // ==========================================

    // ==========================================
    // Properties
    // ==========================================

    // ==========================================
    // Events
    // ==========================================

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (_bombEvent == null)
        {
            Debug.LogWarning("BombEventをアタッチしてください");
            _bombEvent = FindAnyObjectByType<BombEvent>();
        }

        if (_tutorialUI == null)
        {
            Debug.LogWarning("TutorialUIをアタッチしてください");
            _tutorialUI = FindAnyObjectByType<TutorialUI>();
        }

        if (_fadeOutUI == null)
        {
            Debug.LogWarning("FadeOutUIをアタッチしてください");
            _fadeOutUI = FindAnyObjectByType<FadeOutUI>();
        }
    }

    private void OnEnable()
    {
        foreach (var enable in _enableFrag)
        {
            switch (enable)
            {
                case Frag.Start:

                    TutorialBoxEnable();

                    break;

                case Frag.BombPlant:

                    _bombEvent.OnPlant += TutorialBoxEnable;

                    break;

                case Frag.BombEscape:

                    _bombEvent.OnEscape += TutorialBoxEnable;

                    break;

                case Frag.BombExplosion:

                    _bombEvent.OnExplosion += TutorialBoxEnable;

                    break;
            }
        }

        foreach (var disable in _disableFrag)
        {
            switch (disable)
            {
                case Frag.Start:

                    Destroy();

                    break;

                case Frag.BombPlant:

                    _bombEvent.OnPlant += Destroy;

                    break;

                case Frag.BombEscape:

                    _bombEvent.OnEscape += Destroy;

                    break;

                case Frag.BombExplosion:

                    _bombEvent.OnExplosion += Destroy;

                    break;
            }
        }
    }

    private void OnDisable()
    {
        foreach (var enable in _enableFrag)
        {
            switch (enable)
            {
                case Frag.Start:

                    TutorialBoxEnable();

                    break;

                case Frag.BombPlant:

                    _bombEvent.OnPlant -= TutorialBoxEnable;

                    break;

                case Frag.BombEscape:

                    _bombEvent.OnEscape -= TutorialBoxEnable;

                    break;

                case Frag.BombExplosion:

                    _bombEvent.OnExplosion -= TutorialBoxEnable;

                    break;
            }
        }

        foreach (var disable in _disableFrag)
        {
            switch (disable)
            {
                case Frag.Start:

                    Destroy();

                    break;

                case Frag.BombPlant:

                    _bombEvent.OnPlant -= Destroy;

                    break;

                case Frag.BombEscape:

                    _bombEvent.OnEscape -= Destroy;

                    break;

                case Frag.BombExplosion:

                    _bombEvent.OnExplosion -= Destroy;

                    break;
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (!other.gameObject.GetComponent<PlayerController>())
        {
            return;
        }

        if (_fadeOutUI != null)
        {
            if (_fadeOutUI.Fade)
            {
                return;
            }
        }

        _tutorialUI.OpenTutorial(_tutorialKind);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.gameObject.GetComponent<PlayerController>())
        {
            return;
        }

        _tutorialUI.CloseTutorial();
    }

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    private void TutorialBoxEnable()
    {
        _collider.enabled = true;
    }

    private void Destroy()
    {
        _tutorialUI.CloseTutorial();
        _collider.enabled = false;
        Destroy(gameObject);
    }

    // ==========================================
    // Animator
    // ==========================================
}