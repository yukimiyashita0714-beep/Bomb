using UnityEngine;
using UnityEngine.UI;

/// <summary>ステージ選択の地図で、建物どうしをつなぐ点線。Progress を 0 から 1 にすると端から描かれていく。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class MapPathGraphic : MaskableGraphic
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("線が通る点。自分の中心からの位置")]
    private Vector2[] _points = new Vector2[0];

    [SerializeField, Tooltip("線の太さ")]
    private float _lineWidth = 4f;

    [SerializeField, Tooltip("点線の、描くところの長さ")]
    private float _dashLength = 16f;

    [SerializeField, Tooltip("点線の、空けるところの長さ")]
    private float _gapLength = 12f;

    // ==========================================
    // Private Fields
    // ==========================================

    private float _progress = 1f;

    // ==========================================
    // Unity Messages
    // ==========================================


    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>どこまで描いたか (0〜1)。</summary>
    public void SetProgress(float progress)
    {
        _progress = Mathf.Clamp01(progress);
        SetVerticesDirty();
    }

    // ==========================================
    // Private Methods
    // ==========================================

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();

        float total = 0f;

        for (int i = 1; i < _points.Length; i++)
        {
            total += Vector2.Distance(_points[i - 1], _points[i]);
        }

        float remaining = total * _progress;
        float step = Mathf.Max(1f, _dashLength + _gapLength);

        for (int i = 1; i < _points.Length && remaining > 0f; i++)
        {
            Vector2 from = _points[i - 1];
            float length = Vector2.Distance(from, _points[i]);
            Vector2 direction = (_points[i] - from) / Mathf.Max(0.001f, length);
            float visible = Mathf.Min(length, remaining);

            for (float position = 0f; position < visible; position += step)
            {
                float end = Mathf.Min(position + _dashLength, visible);
                UiLineMesh.AddLine(helper, from + direction * position, from + direction * end, _lineWidth, color);
            }

            remaining -= length;
        }
    }
}
