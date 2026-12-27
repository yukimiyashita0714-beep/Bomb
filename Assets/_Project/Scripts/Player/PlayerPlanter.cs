using Bomb.Core;
using UnityEngine;

namespace Bomb.Player
{
    /// <summary>
    /// 爆弾を設置するモーションを流し、その進み具合に合わせて設置の処理を呼ぶ。
    ///
    /// 【流れ】
    ///   1. 移動と投擲を止め、ターゲットの方を向いて、置きやすい距離に体を寄せる
    ///   2. しゃがみ終えたら、両手の間に爆弾を出す
    ///   3. 手を離す瞬間に、爆弾を床に置く (IPlantable.AttachBomb)
    ///   4. 立ち上がったら操作を戻し、設置後のフェーズに進める (IPlantable.CompletePlant)
    ///
    /// P_Player のルートに付ける。起爆などで入力が止められたら、途中でやめる。
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerPlanter : MonoBehaviour
    {
        // ==========================================
        // Serialize Fields
        // ==========================================

        [Header("References")]
        [SerializeField, Tooltip("設置中に移動を止める PlayerController")]
        private PlayerController _controller;

        [SerializeField, Tooltip("起爆で入力が止まったかを見る PlayerInputReceiver")]
        private PlayerInputReceiver _inputReceiver;

        [SerializeField, Tooltip("設置中に投擲を止める PlayerThrower")]
        private PlayerThrower _thrower;

        [SerializeField, Tooltip("設置モーションを流す PlayerAnimation")]
        private PlayerAnimation _playerAnimation;

        [SerializeField, Tooltip("モデルの Animator。この下から手の骨を探す")]
        private Animator _modelAnimator;

        [Header("Bomb")]
        [SerializeField, Tooltip("手に持つ爆弾の見た目。空なら、手には何も出さずにモーションだけ流す")]
        private GameObject _bombPrefab;

        [SerializeField, Tooltip("手に持つ爆弾の、一番長い辺の長さ (m)")]
        [Range(0.05f, 1f)]
        private float _bombLength = 0.32f;

        [Header("Position")]
        [SerializeField, Tooltip("設置するときの、体の中心からターゲットの表面までの距離 (m)。近すぎると頭や手がめり込む")]
        [Range(0.5f, 2f)]
        private float _standDistance = 1.25f;

        // ==========================================
        // Private Fields
        // ==========================================

        private enum Phase
        {
            None,
            Crouch,
            Hold,
            StandUp,
        }

        // 時間は A_Player_Plant (30fps、63フレーム) に合わせてある。
        /// <summary>しゃがみ終えて、両手が体の前でそろう時間 (秒)。16フレーム目。</summary>
        private const float SHOW_SECONDS = 0.5f;

        /// <summary>置いた爆弾から手が離れる時間 (秒)。39フレーム目。</summary>
        private const float RELEASE_SECONDS = 1.27f;

        /// <summary>立ち上がり終えて、操作を戻す時間 (秒)。最後の63フレーム目。</summary>
        private const float FINISH_SECONDS = 2.07f;

        /// <summary>爆弾を出すときに、小さい状態から元の大きさにする時間 (秒)。</summary>
        private const float SHOW_SCALE_SECONDS = 0.12f;

        /// <summary>動くほうの体の骨の根元。モデルには古い体も同居しているので、この下にある手だけを使う。</summary>
        private const string SKELETON_ROOT_NAME = "Hips";

        private const string LEFT_HAND_NAME = "LeftMiddle1";
        private const string RIGHT_HAND_NAME = "RightMiddle1";

        /// <summary>足元と置く場所の床を探す深さ (m)。</summary>
        private const float GROUND_CHECK_DEPTH = 1f;

        private Phase _phase;
        private float _elapsedSeconds;
        private IPlantable _target;
        private CharacterController _characterController;
        private Transform _leftHand;
        private Transform _rightHand;

        /// <summary>手に持っている爆弾。中心が原点になるように、空のオブジェクトの下に入れてある。</summary>
        private Transform _heldBomb;

        /// <summary>手に持っている爆弾の高さの半分 (m)。床に置くときに使う。</summary>
        private float _heldBombHalfHeight;

        // ==========================================
        // Properties
        // ==========================================

        /// <summary>設置モーションの途中なら true。</summary>
        public bool IsPlanting => _phase != Phase.None;

        // ==========================================
        // Unity Messages
        // ==========================================

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();

            if (_modelAnimator != null)
            {
                _leftHand = FindBone(LEFT_HAND_NAME);
                _rightHand = FindBone(RIGHT_HAND_NAME);
            }
        }

        private void OnDisable()
        {
            if (IsPlanting)
            {
                Cancel();
            }
        }

        private void Update()
        {
            if (!IsPlanting)
            {
                return;
            }

            // 起爆やゲームオーバーで入力が止まったら、設置もやめる。
            if (!_inputReceiver.enabled)
            {
                Cancel();
                return;
            }

            _elapsedSeconds += Time.deltaTime;

            if (_phase == Phase.Crouch && _elapsedSeconds >= SHOW_SECONDS)
            {
                _phase = Phase.Hold;
                CreateHeldBomb();
            }
        }

        /// <summary>
        /// 手の骨はアニメーションが動いた後でないと正しい位置にならないので、爆弾を手に合わせるのはここで行う。
        /// </summary>
        private void LateUpdate()
        {
            if (_phase == Phase.Hold)
            {
                FollowHands();

                if (_elapsedSeconds >= RELEASE_SECONDS)
                {
                    Release();
                }
            }

            if (_phase == Phase.StandUp && _elapsedSeconds >= FINISH_SECONDS)
            {
                Finish();
            }
        }

        // ==========================================
        // Public Methods
        // ==========================================

        /// <summary>設置モーションを始める。流せない状態なら false を返し、何もしない。</summary>
        public bool TryPlant(IPlantable target)
        {
            if (IsPlanting || !isActiveAndEnabled || target == null)
            {
                return false;
            }

            if (_controller == null || _inputReceiver == null || _playerAnimation == null || !_playerAnimation.enabled)
            {
                return false;
            }

            _target = target;
            _phase = Phase.Crouch;
            _elapsedSeconds = 0f;

            CalculateStance(target, out Vector3 position, out Vector3 forward);
            _controller.LockMovement(position, forward);

            if (_thrower != null)
            {
                _thrower.SetThrowLocked(true);
            }

            _playerAnimation.PlayPlant();
            return true;
        }

        // ==========================================
        // Private Methods
        // ==========================================

        /// <summary>
        /// ターゲットの表面から _standDistance だけ離れた位置と、ターゲットへの向きを決める。
        /// 寄せる先に床が無い (足場の端など) ときは、今の位置のまま向きだけを変える。
        /// </summary>
        private void CalculateStance(IPlantable target, out Vector3 position, out Vector3 forward)
        {
            position = transform.position;
            forward = transform.forward;

            if (target is not Component component)
            {
                return;
            }

            Vector3 surface = component.transform.position;

            // ClosestPoint が使えるのは、箱・球・カプセルと Convex の MeshCollider だけ。
            if (component.TryGetComponent(out Collider targetCollider)
                && (targetCollider is not MeshCollider meshCollider || meshCollider.convex))
            {
                surface = targetCollider.ClosestPoint(position);
            }

            Vector3 toSurface = Vector3.ProjectOnPlane(surface - position, Vector3.up);

            // 表面とほぼ同じ場所に立っているときは、中心への向きを使う。
            Vector3 direction = toSurface.sqrMagnitude > 0.0001f
                ? toSurface
                : Vector3.ProjectOnPlane(component.transform.position - position, Vector3.up);

            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            forward = direction.normalized;

            Vector3 stance = position + toSurface - forward * _standDistance;

            if (HasGround(stance))
            {
                position = stance;
            }
        }

        /// <summary>そこに立ったときに、足元のすぐ下に床があれば true。</summary>
        private bool HasGround(Vector3 position)
        {
            float halfHeight = _characterController != null ? _characterController.height * 0.5f : 1f;

            return Physics.Raycast(
                position,
                Vector3.down,
                halfHeight + GROUND_CHECK_DEPTH * 0.5f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
        }

        private void CreateHeldBomb()
        {
            if (_bombPrefab == null || _leftHand == null || _rightHand == null)
            {
                return;
            }

            Transform root = new GameObject("PlantingBomb").transform;
            GameObject visual = Instantiate(_bombPrefab, root);
            visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            // 見た目だけの物なので、当たり判定でプレイヤーやターゲットを押さないようにする。
            foreach (Collider bombCollider in visual.GetComponentsInChildren<Collider>(true))
            {
                bombCollider.enabled = false;
            }

            if (!TryGetBounds(visual, out Bounds bounds))
            {
                Destroy(root.gameObject);
                return;
            }

            // モデルの原点は中心からずれているので、見た目の中心が root の原点に来るように合わせる。
            float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            float scale = longest > 0f ? _bombLength / longest : 1f;
            visual.transform.localScale *= scale;
            visual.transform.localPosition = -bounds.center * scale;

            _heldBomb = root;
            _heldBombHalfHeight = bounds.extents.y * scale;
        }

        /// <summary>爆弾を両手の間に置く。長い辺 (Z) を、左右の手を結ぶ向きに合わせる。</summary>
        private void FollowHands()
        {
            if (_heldBomb == null)
            {
                return;
            }

            Vector3 between = Vector3.ProjectOnPlane(_rightHand.position - _leftHand.position, Vector3.up);
            Vector3 along = between.sqrMagnitude > 0.0001f ? between.normalized : transform.right;

            _heldBomb.SetPositionAndRotation(
                (_leftHand.position + _rightHand.position) * 0.5f,
                Quaternion.LookRotation(along, Vector3.up));

            float showRatio = Mathf.Clamp01((_elapsedSeconds - SHOW_SECONDS) / SHOW_SCALE_SECONDS);
            _heldBomb.localScale = Vector3.one * Mathf.SmoothStep(0.01f, 1f, showRatio);
        }

        /// <summary>爆弾を床に置き、ターゲットの見た目と設置音を変える。</summary>
        private void Release()
        {
            _phase = Phase.StandUp;

            bool isBombPlaced = _heldBomb != null;

            if (isBombPlaced)
            {
                Vector3 position = _heldBomb.position;

                if (Physics.Raycast(
                    position + Vector3.up * 0.3f,
                    Vector3.down,
                    out RaycastHit hit,
                    GROUND_CHECK_DEPTH,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                {
                    position.y = hit.point.y + _heldBombHalfHeight;
                }

                _heldBomb.position = position;

                // 置いた爆弾は、ターゲットが消えるときに一緒に消えるようにする。
                if (_target is Component component && component != null)
                {
                    _heldBomb.SetParent(component.transform, true);
                }

                _heldBomb = null;
            }

            _target.AttachBomb(isBombPlaced);
        }

        private void Finish()
        {
            IPlantable target = _target;

            // 設置後のカメラやタイマーが動く前に、操作を戻しておく。
            Unlock();
            target.CompletePlant();
        }

        private void Cancel()
        {
            if (_heldBomb != null)
            {
                Destroy(_heldBomb.gameObject);
                _heldBomb = null;
            }

            Unlock();
        }

        private void Unlock()
        {
            _phase = Phase.None;
            _target = null;

            if (_controller != null)
            {
                _controller.UnlockMovement();
            }

            if (_thrower != null)
            {
                _thrower.SetThrowLocked(false);
            }
        }

        private Transform FindBone(string boneName)
        {
            foreach (Transform child in _modelAnimator.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == boneName && HasAncestorNamed(child, SKELETON_ROOT_NAME))
                {
                    return child;
                }
            }

            Debug.LogWarning($"[{nameof(PlayerPlanter)}] 手の骨 {boneName} が見つからないので、設置中の爆弾は出さない。", this);
            return null;
        }

        private static bool HasAncestorNamed(Transform target, string ancestorName)
        {
            for (Transform current = target.parent; current != null; current = current.parent)
            {
                if (current.name == ancestorName)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetBounds(GameObject target, out Bounds bounds)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
            bounds = default;

            if (renderers.Length == 0)
            {
                return false;
            }

            bounds = renderers[0].bounds;

            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return true;
        }
    }
}
