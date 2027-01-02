using System;
using System.Collections;
using UnityEngine;

/// <summary>タイトルとステージ選択の動きで使う、時間をかけて値を変える処理。</summary>
public static class UiTween
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================


    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>seconds 秒かけて、0 から 1 までの値を apply に渡し続ける。最後は必ず 1 を渡す。</summary>
    public static IEnumerator Run(float seconds, Action<float> apply)
    {
        float elapsed = 0f;

        while (elapsed < seconds)
        {
            apply(elapsed / seconds);
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        apply(1f);
    }

    /// <summary>最初は速く、終わりはゆっくりにする。</summary>
    public static float EaseOut(float t)
    {
        float inverse = 1f - Mathf.Clamp01(t);
        return 1f - inverse * inverse * inverse;
    }

    /// <summary>少し行き過ぎてから戻る。</summary>
    public static float EaseOutBack(float t)
    {
        const float OVERSHOOT = 1.7f;
        float value = Mathf.Clamp01(t) - 1f;
        return 1f + (OVERSHOOT + 1f) * value * value * value + OVERSHOOT * value * value;
    }

    // ==========================================
    // Private Methods
    // ==========================================
}
