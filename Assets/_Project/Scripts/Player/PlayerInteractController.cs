using System;
using UnityEngine;
using Bomb.Core;

namespace Bomb.Player
{
    public class PlayerInteractController : MonoBehaviour
    {
        //Playerがインタラクトを見つける/実行させるためのクラス

        // ==========================================
        // Private Fields
        // ==========================================

        /// <summary> 受け取ったインターフェイスを管理する </summary>
        private IInteractable _currentInteractable;

        [SerializeField] private PlayerData _data;
        [SerializeField] private PlayerInputReceiver _inputReceiver;

        /// <summary> 受け取ったコライダーを格納する </summary>
        private readonly Collider[] _results = new Collider[10];

        /// <summary> 爆弾の設置モーションを流す。無ければ今までどおり、押した瞬間に設置する </summary>
        private PlayerPlanter _planter;

        // ==========================================
        // Events
        // ==========================================

        /// <summary> インターフェイスを表示する </summary>
        public event Action<InteractKind> OnInteractEnable;

        /// <summary> インターフェイスを非表示にする </summary>
        public event Action OnInteractDisable;

        // ==========================================
        // Unity Messages
        // ==========================================

        private void Awake()
        {
            _planter = GetComponent<PlayerPlanter>();
        }

        private void Update()
        {
            // 設置モーションの間は、ほかのインタラクトを受け付けず、操作の案内も消しておく
            if (_planter != null && _planter.IsPlanting)
            {
                ClearInteractable();
                _inputReceiver.ConsumeInteractRequest();
                return;
            }

            SearchInteractable();

            if (!_inputReceiver.ConsumeInteractRequest())
            {
                return;
            }

            Interact();
        }

        // ==========================================
        // Public Methods
        // ==========================================

        public void Interact()
        {
            if (_planter != null && _currentInteractable is IPlantable plantable && _planter.TryPlant(plantable))
            {
                return;
            }

            _currentInteractable?.Interact();
        }

        // ==========================================
        // Private Methods
        // ==========================================

        private void ClearInteractable()
        {
            if (_currentInteractable == null)
            {
                return;
            }

            _currentInteractable = null;
            OnInteractDisable?.Invoke();
        }

        /// <summary>
        /// インターフェイスを探す
        /// </summary>
        private void SearchInteractable()
        {
            //プレイヤーの周りのコライダーを検知
            int count = Physics.OverlapSphereNonAlloc(
                transform.position,
                _data.InteractRadius,
                _results
            );

            IInteractable found = null;

            //先にResultに入ったインターフェイスを表示する
            foreach (var result in _results)
            {
                for (int i = 0; i < count; i++)
                {
                    if (_results[i].TryGetComponent<IInteractable>(out var interactable) &&
                        interactable.IsInteractable)
                    {
                        found = interactable;
                        break;
                    }
                }

                //更新しない場合
                if (_currentInteractable == found)
                {
                    return;
                }

                //インターフェイス更新

                //インターフェイスが前になかった場合
                if (_currentInteractable != null)
                {
                    OnInteractDisable?.Invoke();
                }

                _currentInteractable = found;

                //インターフェイスが見つからなかった場合
                if (_currentInteractable != null)
                {
                    OnInteractEnable?.Invoke(_currentInteractable.InteractKind);
                }
            }
        }
    }
}