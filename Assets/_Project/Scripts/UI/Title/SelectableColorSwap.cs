using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>選ばれているボタンだけ、背景と文字の色を入れ替える。大きさの変化は SelectableScaler が受け持つ。</summary>
[RequireComponent(typeof(Selectable))]
[DisallowMultipleComponent]
public class SelectableColorSwap : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("色を変える背景")]
    private Graphic _background;

    [SerializeField, Tooltip("色を変える文字")]
    private Graphic _label;

    [SerializeField] private Color _normalBackgroundColor = new Color(0.08f, 0.04f, 0.02f, 0.82f);
    [SerializeField] private Color _normalLabelColor = Color.white;
    [SerializeField] private Color _selectedBackgroundColor = new Color(1f, 0.69f, 0.12f, 1f);
    [SerializeField] private Color _selectedLabelColor = new Color(0.08f, 0.04f, 0.02f, 1f);

    // ==========================================
    // Private Fields
    // ==========================================


    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnEnable()
    {
        EventSystem eventSystem = EventSystem.current;
        Apply(eventSystem != null && eventSystem.currentSelectedGameObject == gameObject);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>選ばれたら選択中の色にする。</summary>
    public void OnSelect(BaseEventData eventData)
    {
        Apply(true);
    }

    /// <summary>選択が外れたら元の色に戻す。</summary>
    public void OnDeselect(BaseEventData eventData)
    {
        Apply(false);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void Apply(bool isSelected)
    {
        if (_background != null)
        {
            _background.color = isSelected ? _selectedBackgroundColor : _normalBackgroundColor;
        }

        if (_label != null)
        {
            _label.color = isSelected ? _selectedLabelColor : _normalLabelColor;
        }
    }
}
