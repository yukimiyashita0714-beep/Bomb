using Bomb.Core;
using System;
using UnityEngine;

namespace Bomb.Battle
{
    /// <summary>
    /// 出口。メインターゲットに爆弾を付けた後、ここで起爆すると脱出成功 (クリア)。
    /// 先に爆発した (時間切れ) ときは、もう起爆できない。
    /// </summary>
    public class ExplosionArea : MonoBehaviour, IInteractable
    {
        // ==========================================
        // Serialize Fields
        // ==========================================

        [SerializeField] private CameraDirector _cameraDirector;

        [SerializeField] private SubCameraScreen _subCameraScreen;
        [SerializeField] private BombEvent _bombEvent;
        [SerializeField] private ResultUI _resultUI;
        [SerializeField] private GameOverUI _gameOverUI;

        // ==========================================
        // Private Fields
        // ==========================================

        private int _bombPlantCount = 0;

        /// <summary>メインターゲットに爆弾を付けたら true。サブだけでは起爆できない。</summary>
        private bool _isMainBombPlanted = false;

        // ==========================================
        // Properties
        // ==========================================

        public bool IsInteractable => _isMainBombPlanted && 0 < _bombPlantCount;

        public InteractKind InteractKind => InteractKind.BombExplosion;

        // ==========================================
        // Event
        // ==========================================

        public event Action InPlayer;
        public event Action OutPlayer;

        // ==========================================
        // Unity Messages
        // ==========================================

        private void Awake()
        {
            // シーンを作り直したときなどに参照が外れていても動くよう、未設定ならシーンから探す
            if (_resultUI == null)
            {
                _resultUI = FindAnyObjectByType<ResultUI>();
            }

            if (_gameOverUI == null)
            {
                _gameOverUI = FindAnyObjectByType<GameOverUI>();
            }

            if (_resultUI == null || _gameOverUI == null)
            {
                Debug.LogWarning($"[{nameof(ExplosionArea)}] ResultUI か GameOverUI がシーンに無いため、リザルトが出ない。", this);
            }
        }

        private void OnEnable()
        {
            if (_bombEvent == null)
            {
                Debug.LogWarning("BombEventをアタッチして～");
                return;
            }

            if (_cameraDirector == null)
            {
                _cameraDirector = FindAnyObjectByType<CameraDirector>();
            }

            _bombEvent.OnPlant += HandlePlant;
            _bombEvent.OnExplosion += HandleExplosion;
        }

        private void OnDisable()
        {
            if (_bombEvent == null)
            {
                return;
            }

            _bombEvent.OnPlant -= HandlePlant;
            _bombEvent.OnExplosion -= HandleExplosion;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isMainBombPlanted)
            {
                return;
            }

            var playerDamageReciever = other.gameObject.GetComponent<PlayerDamageReceiver>();

            if (playerDamageReciever == null)
            {
                return;
            }

            //触れた後

            InPlayer?.Invoke();

            if (_resultUI != null)
            {
                _resultUI.SetClear(true);
            }

            if (_gameOverUI != null)
            {
                _gameOverUI.SetGameOver(false);
            }

            if (_cameraDirector != null)
            {
                _cameraDirector.OnExitCamera();
            }

            if (_subCameraScreen != null)
            {
                _subCameraScreen.EnableSubCamera();
            }

            playerDamageReciever.SetInvincible(true);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!_isMainBombPlanted)
            {
                return;
            }

            var playerDamageReciever = other.gameObject.GetComponent<PlayerDamageReceiver>();

            if (playerDamageReciever == null)
            {
                return;
            }

            //離れた後

            OutPlayer?.Invoke();

            if (_resultUI != null)
            {
                _resultUI.SetClear(false);
            }

            if (_gameOverUI != null)
            {
                _gameOverUI.SetGameOver(true);
            }

            if (_cameraDirector != null)
            {
                _cameraDirector.OnMainCamera();
            }

            if (_subCameraScreen != null)
            {
                _subCameraScreen.DisableSubCamera();
            }

            playerDamageReciever.SetInvincible(false);
        }

        // ==========================================
        // Public Methods
        // ==========================================

        /// <summary>
        /// Main爆弾を起爆させる (脱出成功)
        /// </summary>
        public void Interact()
        {
            if (!IsInteractable)
            {
                return;
            }

            if (_bombEvent == null)
            {
                Debug.LogWarning("BombEventをアタッチして～");
                return;
            }

            // 起爆できるのは出口のそばにいるときだけなので、出口の当たり判定 (OnTriggerEnter) が
            // 取れていなくても、ここでクリアのリザルトを受け取れるようにしておく
            if (_resultUI != null)
            {
                _resultUI.SetClear(true);
            }
            else
            {
                Debug.LogWarning($"[{nameof(ExplosionArea)}] ResultUI が無いため、クリアのリザルトが出ない。", this);
            }

            if (_gameOverUI != null)
            {
                _gameOverUI.SetGameOver(false);
            }

            // 先に脱出成功を知らせてから爆発させる。
            // 爆発だけだと、時間切れの爆発 (失敗) と区別できないため。
            _bombEvent.Play(BombEvent.EventKind.Escape);
            _bombEvent.Play(BombEvent.EventKind.Explosion);
        }

        public void AddBombPlantCount()
        {
            _bombPlantCount++;
        }

        // ==========================================
        // Private Methods
        // ==========================================

        private void HandlePlant()
        {
            _isMainBombPlanted = true;
        }

        /// <summary>
        /// 爆発したら (出口で起爆しても、時間切れでも) もう起爆できなくする。
        /// </summary>
        private void HandleExplosion()
        {
            _bombPlantCount = 0;
            _isMainBombPlanted = false;
        }
    }
}
