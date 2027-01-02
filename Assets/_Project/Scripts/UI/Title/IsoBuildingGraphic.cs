using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ステージ選択の地図に立つ、斜め上から見た建物。箱をいくつか積んで形を作る。
/// Rise を 0 から 1 にすると床から立ち上がり、Highlight を 1 にすると選択中の色になる。
/// </summary>
/// <remarks>箱は奥にある物・下にある物から順に並べる (後ろの物ほど手前に描かれる)。</remarks>
[RequireComponent(typeof(CanvasRenderer))]
public class IsoBuildingGraphic : MaskableGraphic
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    /// <summary>建物を作る箱 1 つ分。X は右下、Z は左下へ伸びる。</summary>
    [Serializable]
    public struct Box
    {
        [Tooltip("箱の角の位置。Y は床からの高さ")]
        public Vector3 Position;

        [Tooltip("箱の大きさ")]
        public Vector3 Size;
    }

    [SerializeField, Tooltip("建物を作る箱。奥の物・下の物から順に並べる")]
    private Box[] _boxes = new Box[0];

    [SerializeField, Tooltip("箱の 1 を画面の何ピクセルで描くか")]
    private float _unitSize = 32f;

    [SerializeField, Tooltip("線の太さ")]
    private float _lineWidth = 2.5f;

    [Header("Colors (ふだん / 選択中)")]
    [SerializeField] private Color _topColor = new Color(0.106f, 0.322f, 0.4f, 1f);
    [SerializeField] private Color _leftColor = new Color(0.047f, 0.165f, 0.22f, 1f);
    [SerializeField] private Color _rightColor = new Color(0.07f, 0.235f, 0.302f, 1f);
    [SerializeField] private Color _lineColor = new Color(0.373f, 0.914f, 1f, 1f);
    [SerializeField] private Color _selectedTopColor = new Color(1f, 0.54f, 0.48f, 1f);
    [SerializeField] private Color _selectedLeftColor = new Color(0.647f, 0.204f, 0.169f, 1f);
    [SerializeField] private Color _selectedRightColor = new Color(0.82f, 0.29f, 0.243f, 1f);
    [SerializeField] private Color _selectedLineColor = Color.white;

    // ==========================================
    // Private Fields
    // ==========================================

    private static readonly Vector2 AxisX = new Vector2(0.866f, -0.5f);
    private static readonly Vector2 AxisZ = new Vector2(-0.866f, -0.5f);

    private float _rise = 1f;
    private float _highlight;

    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>どこまで立ち上がったか (0〜1)。</summary>
    public void SetRise(float rise)
    {
        _rise = Mathf.Max(0f, rise);
        SetVerticesDirty();
    }

    /// <summary>選択中の色にどれだけ寄せるか (0〜1)。</summary>
    public void SetHighlight(float highlight)
    {
        if (Mathf.Approximately(_highlight, highlight))
        {
            return;
        }

        _highlight = Mathf.Clamp01(highlight);
        SetVerticesDirty();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();

        float alpha = color.a * Mathf.Clamp01(_rise * 2f);
        Color top = GetColor(_topColor, _selectedTopColor, alpha);
        Color left = GetColor(_leftColor, _selectedLeftColor, alpha);
        Color right = GetColor(_rightColor, _selectedRightColor, alpha);
        Color line = GetColor(_lineColor, _selectedLineColor, alpha);
        Vector2 offset = GetFootprintCenter();

        foreach (Box box in _boxes)
        {
            AddBox(helper, box, offset, top, left, right, line);
        }
    }

    private void AddBox(VertexHelper helper, Box box, Vector2 offset, Color top, Color left, Color right, Color line)
    {
        Vector3 min = box.Position;
        Vector3 max = box.Position + box.Size;

        Vector2 topBack = Project(min.x, max.y, min.z) - offset;
        Vector2 topRight = Project(max.x, max.y, min.z) - offset;
        Vector2 topFront = Project(max.x, max.y, max.z) - offset;
        Vector2 topLeft = Project(min.x, max.y, max.z) - offset;
        Vector2 bottomRight = Project(max.x, min.y, min.z) - offset;
        Vector2 bottomFront = Project(max.x, min.y, max.z) - offset;
        Vector2 bottomLeft = Project(min.x, min.y, max.z) - offset;

        UiLineMesh.AddFace(helper, topBack, topRight, topFront, topLeft, top);
        UiLineMesh.AddFace(helper, topLeft, topFront, bottomFront, bottomLeft, left);
        UiLineMesh.AddFace(helper, topFront, topRight, bottomRight, bottomFront, right);

        UiLineMesh.AddLine(helper, topBack, topRight, _lineWidth, line);
        UiLineMesh.AddLine(helper, topRight, topFront, _lineWidth, line);
        UiLineMesh.AddLine(helper, topFront, topLeft, _lineWidth, line);
        UiLineMesh.AddLine(helper, topLeft, topBack, _lineWidth, line);
        UiLineMesh.AddLine(helper, topLeft, bottomLeft, _lineWidth, line);
        UiLineMesh.AddLine(helper, topFront, bottomFront, _lineWidth, line);
        UiLineMesh.AddLine(helper, topRight, bottomRight, _lineWidth, line);
        UiLineMesh.AddLine(helper, bottomLeft, bottomFront, _lineWidth, line);
        UiLineMesh.AddLine(helper, bottomFront, bottomRight, _lineWidth, line);
    }

    /// <summary>箱の中の位置を、画面の位置に直す。</summary>
    private Vector2 Project(float x, float y, float z)
    {
        return (AxisX * x + AxisZ * z + Vector2.up * (y * _rise)) * _unitSize;
    }

    /// <summary>1 つ目の箱 (土台) の真ん中を、建物の中心にする。</summary>
    private Vector2 GetFootprintCenter()
    {
        if (_boxes.Length == 0)
        {
            return Vector2.zero;
        }

        Vector3 center = _boxes[0].Position + _boxes[0].Size * 0.5f;
        return (AxisX * center.x + AxisZ * center.z) * _unitSize;
    }

    private Color GetColor(Color normal, Color selected, float alpha)
    {
        Color result = Color.Lerp(normal, selected, _highlight);
        result.a *= alpha;
        return result;
    }
}
