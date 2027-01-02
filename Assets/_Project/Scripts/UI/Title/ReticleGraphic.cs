using UnityEngine;
using UnityEngine.UI;

/// <summary>選んでいる建物を囲む照準の枠。四隅のかぎ形と、中央へ向かう短い線を描く。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class ReticleGraphic : MaskableGraphic
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("四隅のかぎ形の長さ")]
    private float _cornerLength = 44f;

    [SerializeField, Tooltip("上下左右から中央へ向かう線の長さ")]
    private float _tickLength = 18f;

    [SerializeField, Tooltip("線の太さ")]
    private float _lineWidth = 5f;

    // ==========================================
    // Private Fields
    // ==========================================


    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================


    // ==========================================
    // Private Methods
    // ==========================================

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        Rect rect = rectTransform.rect;
        Vector2 center = rect.center;
        Vector2 half = rect.size * 0.5f;
        float corner = Mathf.Min(_cornerLength, half.x, half.y);

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                Vector2 point = center + new Vector2(half.x * x, half.y * y);
                UiLineMesh.AddLine(helper, point + new Vector2(_lineWidth * 0.5f * x, 0f), point - new Vector2(corner * x, 0f), _lineWidth, color);
                UiLineMesh.AddLine(helper, point, point - new Vector2(0f, corner * y), _lineWidth, color);
            }
        }

        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 side = center + new Vector2(half.x * sign, 0f);
            Vector2 top = center + new Vector2(0f, half.y * sign);
            UiLineMesh.AddLine(helper, side, side - new Vector2(_tickLength * sign, 0f), _lineWidth, color);
            UiLineMesh.AddLine(helper, top, top - new Vector2(0f, _tickLength * sign), _lineWidth, color);
        }
    }
}
