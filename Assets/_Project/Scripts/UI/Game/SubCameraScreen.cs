using Bomb.Core;
using UnityEngine;

public class SubCameraScreen : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private Animator _animator;

    [SerializeField, Tooltip("爆発を起こすイベントを受け取る")] 
    private BombEvent _bombEvent;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnEnable()
    {
        if (_bombEvent == null)
        {
            return;
        }

        _bombEvent.OnExplosion += DisableSubCamera;
    }

    private void OnDisable()
    {
        if (_bombEvent == null)
        {
            return;
        }

        _bombEvent.OnExplosion -= DisableSubCamera;
    }

    // ==========================================
    // Public Methods
    // ==========================================

    //イベントに入れるため分割している

    public void EnableSubCamera()
    {
        _animator.SetBool("Display", true);
        _animator.SetTrigger("Change");
    }

    public void DisableSubCamera()
    {
        _animator.SetBool("Display", false);
        _animator.SetTrigger("Change");
    }
}
