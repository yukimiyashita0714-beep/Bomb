using Bomb.Core;
using UnityEngine;

namespace Bomb.Battle
{
    /// <summary>
    /// 最後の爆発が始まったら、背景 (スカイボックス) を専用のものに切り替える。
    /// 爆発は建物の外から映すので、Unity の初期の空が見えないようにするため。
    /// マップのプレハブに付けて使う。部屋の明るさは変えない。
    /// </summary>
    public class ExplosionBackdrop : MonoBehaviour
    {
        // ==========================================
        // Serialize Fields
        // ==========================================

        [SerializeField, Tooltip("爆発のあいだ使う背景のマテリアル")]
        private Material _backdropMaterial;

        // ==========================================
        // Private Fields
        // ==========================================

        private BombEvent _bombEvent;
        private Material _originalSkybox;
        private bool _isShown;

        // ==========================================
        // Unity Messages
        // ==========================================

        private void OnEnable()
        {
            _bombEvent = FindAnyObjectByType<BombEvent>();

            if (_bombEvent != null)
            {
                _bombEvent.OnExplosion += Show;
            }
        }

        private void OnDisable()
        {
            if (_bombEvent != null)
            {
                _bombEvent.OnExplosion -= Show;
            }

            if (_isShown)
            {
                RenderSettings.skybox = _originalSkybox;
                _isShown = false;
            }
        }

        // ==========================================
        // Public Methods
        // ==========================================


        // ==========================================
        // Private Methods
        // ==========================================

        private void Show()
        {
            if (_isShown || _backdropMaterial == null)
            {
                return;
            }

            _originalSkybox = RenderSettings.skybox;
            RenderSettings.skybox = _backdropMaterial;
            _isShown = true;
        }
    }
}
