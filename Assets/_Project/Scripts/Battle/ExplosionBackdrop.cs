using Bomb.Core;
using UnityEngine;

namespace Bomb.Battle
{
    /// <summary>
    /// 出口に入ってステージ全体が映ったときと、最後の爆発が始まったときに、背景 (スカイボックス) を専用のものに切り替える。
    /// どちらも建物の外から映すので、Unity の初期の空が見えないようにするため。
    /// 起爆せずに出口から離れたら、元の背景に戻す。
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
        private ExplosionArea _exitArea;
        private Material _originalSkybox;
        private bool _isShown;

        // ==========================================
        // Unity Messages
        // ==========================================

        private void OnEnable()
        {
            _bombEvent = FindAnyObjectByType<BombEvent>();
            _exitArea = FindAnyObjectByType<ExplosionArea>();

            if (_bombEvent != null)
            {
                _bombEvent.OnExplosion += Show;
            }

            if (_exitArea != null)
            {
                _exitArea.InPlayer += Show;
                _exitArea.OutPlayer += Hide;
            }
        }

        private void OnDisable()
        {
            if (_bombEvent != null)
            {
                _bombEvent.OnExplosion -= Show;
            }

            if (_exitArea != null)
            {
                _exitArea.InPlayer -= Show;
                _exitArea.OutPlayer -= Hide;
            }

            Hide();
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

        /// <summary>元の背景に戻す。爆発したあとは出口から離れた知らせが来ないので、爆発の途中で戻ることはない。</summary>
        private void Hide()
        {
            if (!_isShown)
            {
                return;
            }

            RenderSettings.skybox = _originalSkybox;
            _isShown = false;
        }
    }
}
