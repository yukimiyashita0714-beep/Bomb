using UnityEngine;
using UnityEngine.UI;

/// <summary>画像を使わずに丸を描く UI。監視カメラの画面の、REC の赤い点に使う。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class SurveillanceDotGraphic : MaskableGraphic
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const int SEGMENT_COUNT = 32;

    // ==========================================
    // Unity Messages
    // ==========================================

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        Rect rect = GetPixelAdjustedRect();
        vertexHelper.AddVert(rect.center, color, Vector2.zero);

        for (int i = 0; i <= SEGMENT_COUNT; i++)
        {
            float angle = Mathf.PI * 2f * i / SEGMENT_COUNT;
            Vector2 offset = new Vector2(Mathf.Cos(angle) * rect.width, Mathf.Sin(angle) * rect.height) * 0.5f;
            vertexHelper.AddVert(rect.center + offset, color, Vector2.zero);

            if (i > 0)
            {
                vertexHelper.AddTriangle(0, i, i + 1);
            }
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================


    // ==========================================
    // Private Methods
    // ==========================================
}
