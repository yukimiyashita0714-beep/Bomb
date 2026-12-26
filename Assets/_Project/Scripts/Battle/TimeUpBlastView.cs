using System.Collections;
using System.Collections.Generic;
using Bomb.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Bomb.Battle
{
    /// <summary>
    /// 爆弾を設置したあと、脱出が間に合わずに時間切れになったときの見せ方。
    /// プレイヤーを後ろから映し、その向こうで爆発させて破片を飛ばす。その画面のまま失敗の画面へつなぐ。
    /// 出口の中で時間切れになったとき (クリア扱い) と、設置する前の時間切れでは何もしない。
    /// プレイヤーのプレハブに付けておけば、どのステージでも動く。
    /// </summary>
    [DisallowMultipleComponent]
    public class TimeUpBlastView : MonoBehaviour
    {
        // ==========================================
        // Serialize Fields
        // ==========================================
        [Header("Time")]
        [SerializeField, Tooltip("失敗の画面が出るまでの時間に足す秒数。GameTimer の Game Over Delay に足される")]
        [Range(0f, 5f)]
        private float _extraViewSeconds = 1.2f;

        [Header("Camera")]
        [SerializeField, Tooltip("プレイヤーからカメラまでの距離 (m)。後ろに壁があるときは、壁の手前まで寄る")]
        [Range(1f, 10f)]
        private float _cameraDistance = 3f;

        [SerializeField, Tooltip("足元からのカメラの高さ (m)")]
        [Range(0.5f, 5f)]
        private float _cameraHeight = 1.2f;

        [SerializeField, Tooltip("カメラを上に向ける角度 (度)")]
        [Range(-30f, 30f)]
        private float _cameraPitchUp = 3f;

        [SerializeField, Tooltip("カメラの画角 (度)")]
        [Range(20f, 100f)]
        private float _cameraFov = 60f;

        [SerializeField, Tooltip("最後の爆発の揺れにかける倍率。1 だと、近くのカメラでは床の下まで揺れる")]
        [Range(0f, 1f)]
        private float _shakeScale = 0.15f;

        [Header("Blast")]
        [SerializeField, Tooltip("プレイヤーの正面で上げる炎。空なら出さない")]
        private GameObject _explosionVfxPrefab;

        [SerializeField, Tooltip("炎の大きさの倍率")]
        [Range(0.05f, 3f)]
        private float _vfxScale = 0.5f;

        [SerializeField, Tooltip("炎を上げる場所の、プレイヤーからの距離の上限 (m)。メインターゲットがこれより近ければ、その場所で上げる")]
        [Range(5f, 100f)]
        private float _blastDistance = 34f;

        [SerializeField, Tooltip("最初の爆発のあと、左右で続けて起こす爆発の回数")]
        [Range(0, 8)]
        private int _followUpCount = 4;

        [SerializeField, Tooltip("続けて起こす爆発の間隔 (秒)")]
        [Range(0.1f, 2f)]
        private float _followUpInterval = 0.5f;

        [SerializeField, Tooltip("正面の壁や天井を飛ばす奥行き (m)")]
        [Range(5f, 100f)]
        private float _openDepth = 45f;

        [SerializeField, Tooltip("手前から奥まで飛ばし終わるまでの時間 (秒)")]
        [Range(0f, 2f)]
        private float _openSeconds = 0.5f;

        [SerializeField, Tooltip("飛ばす速さ (m/秒)")]
        [Range(1f, 60f)]
        private float _launchSpeed = 18f;

        // ==========================================
        // Private Fields
        // ==========================================
        /// <summary>爆発イベントから、メインターゲットが実際に爆発するまでの時間 (秒)。Anim_Explosion のイベントの位置。</summary>
        private const float EXPLOSION_LEAD_SECONDS = 0.6667f;

        private const int LIVE_CAMERA_PRIORITY = 2000;
        private const float VFX_LIFETIME_SECONDS = 16f;
        private const float VFX_HEIGHT = 4f;

        /// <summary>炎をプレイヤーに近づけすぎない距離 (m)。</summary>
        private const float MIN_BLAST_DISTANCE = 14f;

        /// <summary>続けて起こす爆発の、真ん中からのずれ (m) と大きさの割合。</summary>
        private const float FOLLOW_UP_SIDE_METERS = 9f;
        private const float FOLLOW_UP_SCALE = 0.6f;

        /// <summary>カメラのすぐ横の壁も飛ばせるように、プレイヤーより後ろまで調べる距離 (m)。</summary>
        private const float OPEN_BEHIND_METERS = 4f;

        /// <summary>壁を探すときの、カメラのまわりの余裕 (m)。</summary>
        private const float CAMERA_RADIUS = 0.3f;

        /// <summary>これより手前にはカメラを寄せない (m)。</summary>
        private const float MIN_CAMERA_DISTANCE = 1.5f;

        /// <summary>プレイヤーとカメラの足元の床を残す範囲 (m)。</summary>
        private const float FOOTING_RADIUS = 6f;

        /// <summary>上の端が、足元からこの高さまでのブロックを床とみなす (m)。</summary>
        private const float FLOOR_TOP_MARGIN = 0.3f;

        /// <summary>正面を開ける幅。手前の幅の半分と、奥へ行くほど広がる割合。</summary>
        private const float OPEN_HALF_WIDTH = 5f;
        private const float OPEN_SPREAD = 0.75f;

        /// <summary>この奥行きまでを「近く」とする (m)。</summary>
        private const float NEAR_DEPTH_METERS = 16f;

        /// <summary>炎のプレハブの中で、床に残る火に付いている名前と、プレイヤーにかからないように縮める割合。</summary>
        private const string FLOOR_FIRES_NAME = "FloorFires";
        private const float FLOOR_FIRES_SCALE = 0.5f;

        /// <summary>カメラとプレイヤーを結ぶ線から、この距離までに入った破片と炎は消す (m)。</summary>
        private const float CLEAR_RADIUS = 0.8f;

        /// <summary>プレイヤーの体の真ん中の高さ (m)。</summary>
        private const float BODY_HEIGHT = 1f;

        private const float MAX_SPIN = 6f;
        private const int MAX_LAUNCH_PER_FRAME = 40;

        private BombEvent _bombEvent;
        private GameTimer _gameTimer;
        private ExplosionArea _exitArea;
        private MainTarget _mainTarget;
        private CharacterController _characterController;
        private bool _isInExit;
        private bool _isPlayed;
        private Quaternion _playerRotation;
        private Transform _view;
        private DestructibleBlock[] _allBlocks;
        private ParticleSystem.Particle[] _particleBuffer = new ParticleSystem.Particle[1024];

        // ==========================================
        // Unity Messages
        // ==========================================
        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
        }

        private void LateUpdate()
        {
            // PlayerController は小窓のカメラの向きに体を合わせるので、そのあとで爆発のほうへ向け直す
            if (_isPlayed)
            {
                transform.rotation = _playerRotation;
                HideObstacles();
            }
        }

        private void OnEnable()
        {
            _bombEvent = FindAnyObjectByType<BombEvent>();
            _exitArea = FindAnyObjectByType<ExplosionArea>();

            if (_bombEvent != null)
            {
                _bombEvent.OnExplosion += HandleExplosion;
            }

            if (_exitArea != null)
            {
                _exitArea.InPlayer += HandleEnterExit;
                _exitArea.OutPlayer += HandleLeaveExit;
            }
        }

        private void OnDisable()
        {
            if (_bombEvent != null)
            {
                _bombEvent.OnExplosion -= HandleExplosion;
            }

            if (_exitArea != null)
            {
                _exitArea.InPlayer -= HandleEnterExit;
                _exitArea.OutPlayer -= HandleLeaveExit;
            }
        }

        // ==========================================
        // Public Methods
        // ==========================================


        // ==========================================
        // Private Methods
        // ==========================================
        private void HandleEnterExit()
        {
            _isInExit = true;
        }

        private void HandleLeaveExit()
        {
            _isInExit = false;
        }

        private void HandleExplosion()
        {
            if (_gameTimer == null)
            {
                _gameTimer = FindAnyObjectByType<GameTimer>();
            }

            // 出口で起爆したときと、出口の中で時間切れになったときはクリアなので、今までの見せ方のままにする
            if (_isPlayed || _isInExit || _gameTimer == null || !_gameTimer.IsBombTimeUp)
            {
                return;
            }

            _isPlayed = true;
            _mainTarget = FindMainTarget();
            _gameTimer.ExtraGameOverDelaySeconds = _extraViewSeconds;

            Vector3 feet = GetFeetPosition();
            Vector3 forward = GetBlastDirection(feet);
            _playerRotation = Quaternion.LookRotation(forward, Vector3.up);
            ShowCamera(feet, forward);

            // 足元の床まで飛ぶと、プレイヤーが画面から落ちてしまう
            if (_mainTarget != null)
            {
                _mainTarget.BlastAreaFilter = position => !IsFooting(position, feet);
            }

            OuterWallCollapse collapse = FindAnyObjectByType<OuterWallCollapse>();

            if (collapse != null)
            {
                collapse.KeepFilter = position => IsFooting(position, feet);
            }

            FinalExplosionDirector director = FindAnyObjectByType<FinalExplosionDirector>();

            if (director != null)
            {
                director.BlastShakeScale = _shakeScale;
            }

            StartCoroutine(BlastRoutine(feet, forward));
        }

        private Vector3 GetFeetPosition()
        {
            return _characterController != null
                ? new Vector3(transform.position.x, _characterController.bounds.min.y, transform.position.z)
                : transform.position;
        }

        /// <summary>プレイヤーから見た爆発の方向 (水平)。ターゲットのすぐそばにいるときは、向いている方向にする。</summary>
        private Vector3 GetBlastDirection(Vector3 feet)
        {
            Vector3 direction = _mainTarget != null ? _mainTarget.transform.position - feet : Vector3.zero;
            direction.y = 0f;

            if (direction.magnitude < MIN_CAMERA_DISTANCE)
            {
                direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            }

            return direction.normalized;
        }

        /// <summary>プレイヤーの後ろにカメラを置いて、切り替える。</summary>
        private void ShowCamera(Vector3 feet, Vector3 forward)
        {
            Vector3 head = feet + Vector3.up * _cameraHeight;
            float distance = _cameraDistance;

            foreach (RaycastHit hit in Physics.SphereCastAll(head, CAMERA_RADIUS, -forward, _cameraDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform))
                {
                    distance = Mathf.Min(distance, hit.distance);
                }
            }

            CinemachineCamera view = new GameObject("TimeUpBlastCamera").AddComponent<CinemachineCamera>();
            view.transform.SetPositionAndRotation(
                head - forward * Mathf.Max(distance, MIN_CAMERA_DISTANCE),
                Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(-_cameraPitchUp, 0f, 0f));
            view.Lens.FieldOfView = _cameraFov;
            _view = view.transform;
            _allBlocks = FindObjectsByType<DestructibleBlock>(FindObjectsSortMode.None);
            view.Priority.Value = LIVE_CAMERA_PRIORITY;

            CinemachineBrain brain = FindScreenBrain();

            if (brain == null)
            {
                Debug.LogWarning($"[{nameof(TimeUpBlastView)}] 画面を映すカメラが見つからないので、カメラを切り替えない。", this);
                return;
            }

            // すべてのチャンネルを映すカメラには、いつもの Default で足りる
            if ((int)brain.ChannelMask != -1)
            {
                view.OutputChannel = brain.ChannelMask;
            }

            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            BringToFront(brain.OutputCamera);
        }

        /// <summary>画面全体を映しているカメラを探す。小窓用のカメラ (Render Texture に映すもの) は使わない。</summary>
        private static CinemachineBrain FindScreenBrain()
        {
            foreach (CinemachineBrain brain in FindObjectsByType<CinemachineBrain>(FindObjectsSortMode.None))
            {
                if (brain.OutputCamera != null && brain.OutputCamera.targetTexture == null)
                {
                    return brain;
                }
            }

            return null;
        }

        /// <summary>出口のサブ画面用のカメラなどが上に描かれて、爆発が隠れないようにする。</summary>
        private static void BringToFront(Camera view)
        {
            foreach (Camera other in Camera.allCameras)
            {
                if (other != view && other.targetTexture == null)
                {
                    view.depth = Mathf.Max(view.depth, other.depth + 1f);
                }
            }
        }

        private IEnumerator BlastRoutine(Vector3 feet, Vector3 forward)
        {
            yield return new WaitForSeconds(EXPLOSION_LEAD_SECONDS);

            float targetDistance = _mainTarget != null
                ? Vector3.Dot(_mainTarget.transform.position - feet, forward)
                : _blastDistance;
            Vector3 center = feet + forward * Mathf.Clamp(targetDistance, MIN_BLAST_DISTANCE, _blastDistance) + Vector3.up * VFX_HEIGHT;
            SpawnVfx(center, _vfxScale);
            StartCoroutine(OpenViewRoutine(feet, forward));

            // 爆風を受けた瞬間に倒れ始める
            if (TryGetComponent(out PlayerAnimation playerAnimation))
            {
                playerAnimation.PlayTimeOver();
            }

            // 失敗の画面で時間が止まる瞬間にも炎が残るように、左右で続けて爆発させる
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            for (int i = 0; i < _followUpCount; i++)
            {
                yield return new WaitForSeconds(_followUpInterval);
                float side = (i % 2 == 0 ? 1f : -1f) * FOLLOW_UP_SIDE_METERS;
                SpawnVfx(center + right * side, _vfxScale * FOLLOW_UP_SCALE);
            }
        }

        private void SpawnVfx(Vector3 position, float scale)
        {
            if (_explosionVfxPrefab == null)
            {
                return;
            }

            GameObject vfx = Instantiate(_explosionVfxPrefab, position, Quaternion.identity);
            vfx.transform.localScale = _explosionVfxPrefab.transform.localScale * scale;
            foreach (ParticleSystem particle in vfx.GetComponentsInChildren<ParticleSystem>())
            {
                if (particle.name == FLOOR_FIRES_NAME)
                {
                    ParticleSystem.ShapeModule shape = particle.shape;
                    shape.scale *= FLOOR_FIRES_SCALE;
                }
            }

            Destroy(vfx, VFX_LIFETIME_SECONDS);
        }

        /// <summary>正面の壁や天井を、手前から奥へ順に飛ばす。部屋の中にいても、向こうの爆発がすぐ見えるようにする。</summary>
        private IEnumerator OpenViewRoutine(Vector3 feet, Vector3 forward)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            List<KeyValuePair<float, DestructibleBlock>> blocks = new List<KeyValuePair<float, DestructibleBlock>>();

            foreach (DestructibleBlock block in FindObjectsByType<DestructibleBlock>(FindObjectsSortMode.None))
            {
                Vector3 offset = block.transform.position - feet;
                float depth = Vector3.Dot(offset, forward);
                float side = Mathf.Abs(Vector3.Dot(offset, right));

                if (depth > -OPEN_BEHIND_METERS && depth < _openDepth && side < OPEN_HALF_WIDTH + Mathf.Max(0f, depth) * OPEN_SPREAD
                    && !IsFloorUnder(block, feet))
                {
                    blocks.Add(new KeyValuePair<float, DestructibleBlock>(depth, block));
                }
            }

            blocks.Sort((a, b) => a.Key.CompareTo(b.Key));
            float elapsedSeconds = 0f;
            int launchedInFrame = 0;

            foreach (KeyValuePair<float, DestructibleBlock> pair in blocks)
            {
                float arrivalSeconds = pair.Key / _openDepth * _openSeconds;

                while (elapsedSeconds < arrivalSeconds || launchedInFrame >= MAX_LAUNCH_PER_FRAME)
                {
                    launchedInFrame = 0;
                    yield return null;
                    elapsedSeconds += Time.deltaTime;
                }

                DestructibleBlock block = pair.Value;

                if (block == null || block.IsLaunched)
                {
                    continue;
                }

                // カメラの前をふさがないように、真ん中から外と上へ飛ばす
                float sideSign = Vector3.Dot(block.transform.position - feet, right) >= 0f ? 1f : -1f;
                Vector3 velocity = (Vector3.up * Random.Range(0.5f, 1f) + right * (sideSign * Random.Range(0.3f, 0.8f))) * _launchSpeed;

                // 近くの物は、画面が止まる前に落ちてきてプレイヤーを隠さないように、もっと高く遠くへ飛ばす
                if (pair.Key < NEAR_DEPTH_METERS)
                {
                    velocity = Vector3.up * (_launchSpeed * Random.Range(1.2f, 1.6f)) + right * (sideSign * _launchSpeed * Random.Range(0.6f, 0.9f));
                }

                block.Launch(velocity, Random.insideUnitSphere * MAX_SPIN, true);
                launchedInFrame++;
            }
        }

        /// <summary>カメラとプレイヤーの間に入った破片と炎を消して、プレイヤーの後ろ姿がいつも見えるようにする。</summary>
        private void HideObstacles()
        {
            // 失敗の画面が出たあとは時間が止まっていて、何も動かない
            if (_view == null || Time.timeScale <= 0f)
            {
                return;
            }

            Vector3 from = _view.position;
            Vector3 to = GetFeetPosition() + Vector3.up * BODY_HEIGHT;

            foreach (DestructibleBlock block in _allBlocks)
            {
                if (block == null || !block.IsLaunched)
                {
                    continue;
                }

                foreach (Renderer blockRenderer in block.GetComponentsInChildren<Renderer>())
                {
                    if (blockRenderer.enabled && IsBlocking(blockRenderer.bounds, from, to))
                    {
                        blockRenderer.enabled = false;
                    }
                }
            }

            foreach (ParticleSystem particle in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                ClearParticles(particle, from, to);
            }
        }

        /// <summary>カメラからプレイヤーまでの線の近くに、箱がかかっていれば true。</summary>
        private static bool IsBlocking(Bounds bounds, Vector3 from, Vector3 to)
        {
            bounds.Expand(CLEAR_RADIUS * 2f);
            Vector3 direction = to - from;
            return bounds.Contains(from)
                || (bounds.IntersectRay(new Ray(from, direction), out float distance) && distance < direction.magnitude);
        }

        private void ClearParticles(ParticleSystem particle, Vector3 from, Vector3 to)
        {
            if (particle.particleCount == 0)
            {
                return;
            }

            if (_particleBuffer.Length < particle.particleCount)
            {
                _particleBuffer = new ParticleSystem.Particle[particle.particleCount];
            }

            ParticleSystem.MainModule main = particle.main;
            Transform space = main.simulationSpace == ParticleSystemSimulationSpace.Local ? particle.transform
                : main.simulationSpace == ParticleSystemSimulationSpace.Custom ? main.customSimulationSpace : null;
            float scale = main.scalingMode == ParticleSystemScalingMode.Hierarchy ? particle.transform.lossyScale.x
                : main.scalingMode == ParticleSystemScalingMode.Local ? particle.transform.localScale.x : 1f;
            Vector3 line = to - from;
            float length = line.magnitude;
            line /= length;
            int count = particle.GetParticles(_particleBuffer);
            bool isChanged = false;

            for (int i = 0; i < count; i++)
            {
                Vector3 position = space != null ? space.TransformPoint(_particleBuffer[i].position) : _particleBuffer[i].position;
                float radius = _particleBuffer[i].GetCurrentSize(particle) * scale * 0.5f;
                float depth = Vector3.Dot(position - from, line);

                // カメラに向いた板なので、奥行きが中心より手前にあるものだけがプレイヤーを隠す
                if (depth > 0f && depth < length
                    && (position - from - line * depth).magnitude < radius + CLEAR_RADIUS)
                {
                    _particleBuffer[i].remainingLifetime = 0f;
                    isChanged = true;
                }
            }

            if (isChanged)
            {
                particle.SetParticles(_particleBuffer, count);
            }
        }

        /// <summary>プレイヤーとカメラが立っている床なら true。</summary>
        private static bool IsFooting(Vector3 position, Vector3 feet)
        {
            Vector3 offset = position - feet;
            bool isBelow = offset.y < 0.5f && offset.y > -2f;
            offset.y = 0f;
            return isBelow && offset.magnitude < FOOTING_RADIUS;
        }

        /// <summary>
        /// 足元の床のブロックなら true。2階の壁は床と同じ高さに置いてあるので、上の端の高さで床と見分ける。
        /// </summary>
        private static bool IsFloorUnder(DestructibleBlock block, Vector3 feet)
        {
            if (!IsFooting(block.transform.position, feet))
            {
                return false;
            }

            Collider blockCollider = block.GetComponentInChildren<Collider>();
            return blockCollider != null && blockCollider.bounds.max.y < feet.y + FLOOR_TOP_MARGIN;
        }

        private static MainTarget FindMainTarget()
        {
            foreach (MainTarget target in FindObjectsByType<MainTarget>(FindObjectsSortMode.None))
            {
                if (target.MainBomb)
                {
                    return target;
                }
            }

            return null;
        }
    }
}
