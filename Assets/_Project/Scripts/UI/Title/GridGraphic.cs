using UnityEngine;
using UnityEngine.UI;

/// <summary>ステージ選択の背景に敷く方眼。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class GridGraphic : MaskableGraphic
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("マス目の大きさ")]
    private float _cellSize = 60f;

    [SerializeField, Tooltip("線の太さ")]
    private float _lineWidth = 1f;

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
        float step = Mathf.Max(8f, _cellSize);

        for (float x = rect.xMin + step; x < rect.xMax; x += step)
        {
            UiLineMesh.AddLine(helper, new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), _lineWidth, color);
        }

        for (float y = rect.yMax - step; y > rect.yMin; y -= step)
        {
            UiLineMesh.AddLine(helper, new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), _lineWidth, color);
        }
    }
}
