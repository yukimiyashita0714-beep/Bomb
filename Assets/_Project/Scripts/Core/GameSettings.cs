using System;
using UnityEngine;

/// <summary>
/// ポーズメニューの OPTIONS で変えられる、ゲーム全体の設定。
/// シーンに置く必要はなく、どこからでも読める。値は PlayerPrefs に保存し、シーンをまたいでも次に起動しても残る。
/// 今は「被弾したときの画面揺れ」のオンオフだけ。項目を増やすときはここに足す。
/// </summary>
public static class GameSettings
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    // ==========================================
    // Private Fields
    // ==========================================

    private const string CAMERA_SHAKE_PREF_KEY = "Bomb.IsCameraShakeEnabled";

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>被弾したときに画面を揺らすなら true。初期値はオン。</summary>
    public static bool IsCameraShakeEnabled
    {
        get => PlayerPrefs.GetInt(CAMERA_SHAKE_PREF_KEY, 1) == 1;
        set
        {
            if (value == IsCameraShakeEnabled)
            {
                return;
            }

            PlayerPrefs.SetInt(CAMERA_SHAKE_PREF_KEY, value ? 1 : 0);
            PlayerPrefs.Save();
            OnChanged?.Invoke();
        }
    }

    // ==========================================
    // Events
    // ==========================================

    /// <summary>どれかの設定が変わったときに発火する。表示の更新に使う。</summary>
    public static event Action OnChanged;

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>画面揺れのオンオフを切り替える。</summary>
    public static void ToggleCameraShake()
    {
        IsCameraShakeEnabled = !IsCameraShakeEnabled;
    }

    // ==========================================
    // Private Methods
    // ==========================================
}
