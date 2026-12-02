using UnityEngine;

namespace Bomb.Battle
{
    /// <summary>
    /// プレイヤーが近づいたら、目印の光の柱を消す。
    /// P_Ship_MainTarget のルートに付ける (柱自身に付けると、消えたときに Update が止まる)。
    /// </summary>
    public class BeaconHideOnApproach : MonoBehaviour
    {
        // ==========================================
        // Serialize Fields
        // ==========================================

        [SerializeField, Tooltip("光の柱 (BeaconEffect)")]
        private GameObject _beacon;

        [SerializeField, Tooltip("空なら同じオブジェクトの MainTarget を自動で探す")]
        private MainTarget _mainTarget;

        [SerializeField, Tooltip("空なら Player タグのオブジェクトを探す")]
        private Transform _player;

        [SerializeField, Tooltip("この距離より近づいたら柱を消す (水平距離)")]
        [Min(0f)]
        private float _hideDistance = 10f;

        // ==========================================
        // Unity Events
        // ==========================================

        private void Awake()
        {
            if (_mainTarget == null)
            {
                _mainTarget = GetComponent<MainTarget>();
            }
        }

        private void Update()
        {
            if (_beacon == null)
            {
                return;
            }

            // 爆弾を置いたあとは、近づいたかどうかに関係なく消したままにする。
            if (_mainTarget != null && _mainTarget.IsBombPlanted)
            {
                _beacon.SetActive(false);
                return;
            }

            if (!TryFindPlayer())
            {
                return;
            }

            // 柱は縦に長いので、高さ(Y)は無視する。
            Vector3 diff = _player.position - transform.position;
            diff.y = 0f;

            bool isFar = diff.sqrMagnitude > _hideDistance * _hideDistance;

            if (_beacon.activeSelf != isFar)
            {
                _beacon.SetActive(isFar);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _hideDistance);
        }

        // ==========================================
        // Private Methods
        // ==========================================

        /// <summary>
        /// プレイヤーの Transform を用意する。見つからなければ false。
        /// </summary>
        private bool TryFindPlayer()
        {
            if (_player != null)
            {
                return true;
            }

            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

            if (playerObject == null)
            {
                return false;
            }

            _player = playerObject.transform;
            return true;
        }
    }
}