using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// スコア通知 1 件分の見た目。ScoreFeedUI が複製して文字と色を入れる。
/// 色を変えるのは _tintGraphics に入れたもの（枠の線、左の印、点数の文字）だけ。
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class ScoreFeedItem : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("行動の名前（ENEMY DOWN など）")]
    private TMP_Text _labelText;

    [SerializeField, Tooltip("点数（+300 など）")]
    private TMP_Text _pointsText;

    [SerializeField, Tooltip("通知の種類ごとの色に変えるもの")]
    private Graphic[] _tintGraphics;

    // ==========================================
    // Private Fields
    // ==========================================

    private RectTransform _rect;

    private CanvasGroup _group;

    // ==========================================
    // Properties
    // ==========================================

    public RectTransform Rect => _rect != null ? _rect : _rect = (RectTransform)transform;

    public CanvasGroup Group => _group != null ? _group : _group = GetComponent<CanvasGroup>();

    /// <summary>並べるときに使う高さ。</summary>
    public float Height => Rect.rect.height;

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>文字と色を入れる。</summary>
    public void Setup(string label, string points, Color color)
    {
        if (_labelText != null)
        {
            _labelText.text = label;
        }

        if (_pointsText != null)
        {
            _pointsText.text = points;
        }

        if (_tintGraphics == null)
        {
            return;
        }

        foreach (Graphic graphic in _tintGraphics)
        {
            if (graphic == null)
            {
                continue;
            }

            // 線の薄さなど、見本で決めた透明度は残して色だけ変える
            Color tinted = color;
            tinted.a = graphic.color.a;
            graphic.color = tinted;
        }
    }
}
