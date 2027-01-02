using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 画像を使わずに UI の線や面を描くための共通の処理。線のふちを少しぼかして、ギザギザを目立たなくする。
/// </summary>
public static class UiLineMesh
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>線のふちをぼかす幅。</summary>
    private const float FEATHER = 1.2f;

    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>2点を結ぶ線を足す。</summary>
    public static void AddLine(VertexHelper helper, Vector2 from, Vector2 to, float width, Color color)
    {
        Vector2 direction = to - from;

        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        direction.Normalize();
        Vector2 normal = new Vector2(-direction.y, direction.x);
        Vector2 inner = normal * (width * 0.5f);
        Vector2 outer = normal * (width * 0.5f + FEATHER);
        Color clear = new Color(color.r, color.g, color.b, 0f);

        AddQuad(helper, from - inner, from + inner, to + inner, to - inner, color, color);
        AddQuad(helper, from + inner, from + outer, to + outer, to + inner, color, clear);
        AddQuad(helper, from - outer, from - inner, to - inner, to - outer, clear, color);
    }

    /// <summary>1色の四角形を足す。頂点は順番に回るように渡す。</summary>
    public static void AddFace(VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        AddQuad(helper, a, b, c, d, color, color);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>a と d に firstColor、b と c に secondColor を塗った四角形を足す。</summary>
    private static void AddQuad(VertexHelper helper, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color firstColor, Color secondColor)
    {
        int index = helper.currentVertCount;
        helper.AddVert(a, firstColor, Vector4.zero);
        helper.AddVert(b, secondColor, Vector4.zero);
        helper.AddVert(c, secondColor, Vector4.zero);
        helper.AddVert(d, firstColor, Vector4.zero);
        helper.AddTriangle(index, index + 1, index + 2);
        helper.AddTriangle(index, index + 2, index + 3);
    }
}
