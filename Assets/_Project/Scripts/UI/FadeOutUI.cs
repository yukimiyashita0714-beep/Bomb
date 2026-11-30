using System;
using System.Collections;
using UnityEngine;

public class FadeOutUI : MonoBehaviour
{
    // ==========================================
    // Singleton
    // ==========================================

    public static FadeOutUI Instance;

    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private Animator _animator;

    // ==========================================
    // Private Fields
    // ==========================================

    private Func<IEnumerator> _func = null;

    // ==========================================
    // Properties
    // ==========================================

    public bool Fade { get; private set; }

    // ==========================================
    // Events
    // ==========================================

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary> 
    /// フェイドアウト
    /// 
    /// 使い方
    /// StartFadeOutの引数にIenumeratorの返り値のある非同期処理を入れる。
    /// 画面が暗転したときにその処理が行われる。
    /// </summary>
    public void StartFadeOut(Func<IEnumerator> func)
    {
        _func = func;

        _animator.SetTrigger("FadeOut");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary> フェイドアウト中のアクション </summary>
    private IEnumerator StartFadeAction()
    {
        Time.timeScale = 0f;

        yield return StartCoroutine(_func?.Invoke());

        Time.timeScale = 1f;

        _animator.SetTrigger("FadeIn");
    }

    // ==========================================
    // Animator
    // ==========================================

    /// <summary> フェイドアウトした瞬間をアニメーターから呼び出す </summary>
    private void FadeOut()
    {
        Fade = true;
    }

    /// <summary> フェイドアウト中のアクションをアニメーターから呼び出す </summary>
    private void FadeAction()
    {
        StartCoroutine(StartFadeAction());
    }

    /// <summary> フェイドイン後のアクションをアニメーターから呼び出す </summary>
    private void FadeIn()
    {
        Fade = false;
    }
}
