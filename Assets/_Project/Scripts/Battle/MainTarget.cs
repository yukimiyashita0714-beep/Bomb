using Bomb.Core;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Bomb.Battle
{
    public class MainTarget : MonoBehaviour, IPlantable
    {
        // ==========================================
        // Serialize Fields
        // ==========================================

        [SerializeField] private Animator _animator;

        [SerializeField] private BombEvent _bombEvent;
        [SerializeField] private ExplosionArea _explosionArea;
        [SerializeField] private ResultUI _resultUI;

        [SerializeField, Tooltip("目的の爆弾")]
        private bool _mainBomb;

        [SerializeField, Tooltip("爆発させる範囲")]
        [Range(0, 300f)]
        private float _explosionRadius = 40f;

        [SerializeField, Tooltip("爆発の力。中心で物が上へ飛び出す速さ (m/s)")]
        [Range(0, 300f)]
        private float _explosionPower = 40f;

        [SerializeField, Tooltip("爆発の力の減衰。0 で範囲の端まで同じ力、1 で端では力が 0 になる")]
        [Range(0, 1f)]
        private float _explosionAttenuationPower = 0.5f;

        [SerializeField, Tooltip("外側へ飛ばす速さ (m/s)。0 なら真上にだけ飛ぶ")]
        [Range(0, 100f)]
        private float _explosionOutwardPower = 8f;

        [SerializeField, Tooltip("飛ばすときに付ける回転の速さの上限 (ラジアン/秒)")]
        [Range(0, 50f)]
        private float _explosionMaxSpin = 10f;

        [SerializeField, Tooltip("爆発が中心から範囲の端まで広がるのにかかる時間 (秒)。近い物から順に飛んでいく")]
        [Range(0.05f, 5f)]
        private float _explosionWaveSeconds = 1f;

        [SerializeField, Tooltip("爆発に巻き込ませるLayer")]
        private LayerMask _explosionLayerMask;

        [SerializeField, Tooltip("メインのときだけ使う。爆弾を付けたサブがあれば、サブが先に爆発し、メインはこの秒数だけ遅れて爆発する (実時間)。0 なら同時")]
        [Min(0f)]
        private float _delayAfterSubTargetsSeconds = 1.2f;

        [SerializeField, Tooltip("プレイヤーが手で爆弾を置いたときも、ターゲットの周りに大きなC4を出すか。オフなら手で置いた爆弾だけにする (大きなC4はプレイヤーの体に重なる)")]
        private bool _showsLargeBombsWithMotion = false;

        // ==========================================
        // Private Fields
        // ==========================================

        /// <summary>大きなC4をまとめている子の名前。表示の切り替えは Anim_BombPlant が行う。</summary>
        private const string LARGE_BOMBS_NAME = "C4s";

        /// <summary>爆発で飛ばす相手 1 つ分。</summary>
        private struct LaunchTarget
        {
            public Rigidbody Body;
            public DestructibleBlock Block;
            public float Distance;
        }

        /// <summary>飛ばす相手を、中心に近い順に並べたもの。</summary>
        private readonly List<LaunchTarget> _launchTargets = new List<LaunchTarget>();

        /// <summary>コライダーを複数持つ相手を二重に数えないための記録。</summary>
        private readonly HashSet<Rigidbody> _collectedBodies = new HashSet<Rigidbody>();

        private bool _isBombPlanted = false;

        /// <summary>設置後のフェーズへ進める処理まで済んだら true。二重に数えないために使う。</summary>
        private bool _isPlantCompleted = false;

        private ObjectiveMarkerUI _objectiveMarkerUI;

        /// <summary>爆発で飛ばす壁のうち、割って破片にする割合 (0～1)。残りは割らずに壁ごと飛ばす。普段は 1 で、今まで通り全部割る。</summary>
        private float _wallShatterRatio = 1f;

        // ==========================================
        // Properties
        // ==========================================

        public bool MainBomb => _mainBomb;

        public bool IsInteractable => !_isBombPlanted;

        /// <summary>爆弾を付けたあとなら true。</summary>
        public bool IsBombPlanted => _isBombPlanted;

        public InteractKind InteractKind => InteractKind.BombPlant;

        /// <summary>
        /// 爆発で物を飛ばし終わったら送る。リザルト画面を爆発の演出の後に出すために使う。
        /// (using System を足すと Random があいまいになるので、System.Action と書く)
        /// </summary>
        public event System.Action OnExplosionFinished;

        /// <summary>
        /// 爆発した瞬間 (爆発音と吹き飛ばしが始まる直前) に送る。画面揺れなどを爆発に合わせるために使う。
        /// </summary>
        public event System.Action OnExploded;

        /// <summary>
        /// 起爆してから爆発アニメを始めるまでに足す待ち時間 (秒、実時間)。
        /// 最後の爆発の演出 (FinalExplosionDirector) があるシーンだけが入れる。普段は 0 で、今まで通りすぐに始まる。
        /// </summary>
        public float ExtraExplosionDelaySeconds { get; set; }

        /// <summary>
        /// 爆発で飛ばしてよい場所なら true を返す関数。null なら今まで通り、範囲内を全部飛ばす。
        /// 最後の爆発の演出 (FinalExplosionDirector) があるシーンだけが入れる。
        /// </summary>
        public System.Func<Vector3, bool> BlastAreaFilter { get; set; }

        /// <summary>メインがサブの爆発を待つ時間 (秒)。サブに爆弾が付いていないときと、自分がサブのときは 0。</summary>
        public float SubTargetWaitSeconds => _mainBomb && HasPlantedSubTarget() ? _delayAfterSubTargetsSeconds : 0f;

        // ==========================================
        // Unity Events
        // ==========================================

        private void Awake()
        {
            if (_resultUI == null)
            {
                _resultUI = FindFirstObjectByType<ResultUI>();
            }

            if (_objectiveMarkerUI == null)
            {
                _objectiveMarkerUI = FindFirstObjectByType<ObjectiveMarkerUI>();
            }
        }

        private void OnEnable()
        {
            if (_bombEvent == null)
            {
                Debug.LogWarning("BombEventをアタッチして～");
                return;
            }

            _bombEvent.OnExplosion += Explosion;
        }

        private void OnDisable()
        {
            if (_bombEvent == null)
            {
                Debug.LogWarning("BombEventをアタッチして～");
                return;
            }

            _bombEvent.OnExplosion -= Explosion;
        }


        // ==========================================
        // Private Methods
        // ==========================================

        /// <summary>
        /// 範囲内の物を、中心に近い順に上へ飛ばしていく。
        /// グレネードの爆風 (縮んで復活する) とは別の処理で、飛んだブロックは元に戻らない。
        /// </summary>
        private void AddExplosionForce()
        {
            CollectLaunchTargets();
            StartCoroutine(LaunchWaveRoutine());
        }

        /// <summary>
        /// 範囲内の Rigidbody を集めて、中心に近い順に並べる。
        /// 範囲を調べるのは起爆の瞬間の 1 回だけ。
        /// </summary>
        private void CollectLaunchTargets()
        {
            _launchTargets.Clear();
            _collectedBodies.Clear();

            Vector3 center = transform.position;

            Collider[] colliders = Physics.OverlapSphere(
                center,
                _explosionRadius,
                _explosionLayerMask,
                QueryTriggerInteraction.Ignore);

            foreach (var collider in colliders)
            {
                Rigidbody rb = collider.attachedRigidbody;

                // Rigidbody が無い物は飛ばせないので次へ進む。同じ物を二度入れない。
                if (rb == null || !_collectedBodies.Add(rb))
                {
                    continue;
                }

                // 壊してよい場所が決まっているときは、その外の物を飛ばさない。
                if (BlastAreaFilter != null && !BlastAreaFilter(rb.position))
                {
                    continue;
                }

                rb.TryGetComponent(out DestructibleBlock block);

                // ほかのメインターゲットの爆発で、もう飛んでいるブロックは飛ばさない。
                if (block != null && block.IsLaunched)
                {
                    continue;
                }

                _launchTargets.Add(new LaunchTarget
                {
                    Body = rb,
                    Block = block,
                    Distance = Vector3.Distance(rb.position, center),
                });
            }

            _launchTargets.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            _collectedBodies.Clear();
        }

        /// <summary>
        /// 爆発を中心から外へ広げ、届いた物から順に飛ばす。
        /// 1 フレームで飛ばすのはそのフレームで届いた分だけなので、負荷も数フレームに散らばる。
        /// </summary>
        private IEnumerator LaunchWaveRoutine()
        {
            Vector3 center = transform.position;
            int nextIndex = 0;
            float elapsedSeconds = 0f;

            while (nextIndex < _launchTargets.Count)
            {
                elapsedSeconds += Time.deltaTime;
                float waveRadius = _explosionRadius * Mathf.Clamp01(elapsedSeconds / _explosionWaveSeconds);

                while (nextIndex < _launchTargets.Count && _launchTargets[nextIndex].Distance <= waveRadius)
                {
                    LaunchTarget target = _launchTargets[nextIndex];
                    nextIndex++;

                    // 待っている間に消された物は飛ばさない。
                    if (target.Body == null)
                    {
                        continue;
                    }

                    Vector3 velocity = CalculateLaunchVelocity(center, target.Body.position, target.Distance);
                    Vector3 spin = Random.insideUnitSphere * _explosionMaxSpin;

                    if (target.Block != null)
                    {
                        bool isKeptWhole = _wallShatterRatio < 1f && Random.value >= _wallShatterRatio;
                        target.Block.Launch(velocity, spin, isKeptWhole);
                        continue;
                    }

                    target.Body.isKinematic = false;
                    target.Body.AddForce(velocity, ForceMode.VelocityChange);
                    target.Body.AddTorque(spin, ForceMode.VelocityChange);
                }

                yield return null;
            }

            _launchTargets.Clear();
            OnExplosionFinished?.Invoke();
        }

        /// <summary>
        /// 中心からの距離に応じて、飛ばす速度を決める。
        /// 主に上へ飛ばし、少しだけ中心から外向きの速さを足す。中心に近いほど強い。
        /// </summary>
        private Vector3 CalculateLaunchVelocity(Vector3 center, Vector3 position, float distance)
        {
            Vector3 outward = position - center;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.zero;

            float distanceRatio = _explosionRadius > 0f ? Mathf.Clamp01(distance / _explosionRadius) : 0f;
            float powerRatio = 1f - _explosionAttenuationPower * distanceRatio;

            return (Vector3.up * _explosionPower + outward * _explosionOutwardPower) * powerRatio;
        }

        // ==========================================
        // Public Methods
        // ==========================================

        public void Interact()
        {
            Plant();
        }

        /// <summary>
        /// この再生の間だけ、爆発の範囲と広がり方を変える。
        /// 最後の爆発の演出 (FinalExplosionDirector) があるシーンだけが、出口で起爆したときに呼ぶ。
        /// </summary>
        /// <param name="radius">爆発させる範囲 (m)。</param>
        /// <param name="waveSeconds">中心から範囲の端まで広がるのにかかる時間 (秒)。</param>
        /// <param name="wallShatterRatio">割って破片にする壁の割合 (0～1)。残りは壁ごと飛ばす。</param>
        public void OverrideBlast(float radius, float waveSeconds, float wallShatterRatio)
        {
            _explosionRadius = radius;
            _explosionWaveSeconds = Mathf.Max(0.05f, waveSeconds);
            _wallShatterRatio = Mathf.Clamp01(wallShatterRatio);
        }

        /// <summary>
        /// この再生の間だけ、爆発で物を飛ばす速さを変える。OverrideBlast と同じく、最後の爆発の演出だけが呼ぶ。
        /// </summary>
        /// <param name="upSpeed">上へ飛ばす速さ (m/s)。</param>
        /// <param name="outwardSpeed">外へ飛ばす速さ (m/s)。</param>
        public void OverrideLaunchSpeed(float upSpeed, float outwardSpeed)
        {
            _explosionPower = upSpeed;
            _explosionOutwardPower = outwardSpeed;
        }

        /// <summary>
        /// デバッグ用。距離に関係なく、普段のインタラクトと同じ処理で爆弾を置く。
        /// インスペクターの右クリックメニューからも呼べる (再生中のみ)。
        /// </summary>
        [ContextMenu("Debug Plant Bomb")]
        public void DebugPlant()
        {
            if (!Application.isPlaying || !IsInteractable)
            {
                return;
            }

            Debug.Log($"[Debug] メインターゲットに爆弾を設置 ({name})", this);

            Interact();
        }

        /// <summary>
        /// 爆弾を置く処理。モーション無しで、見た目と設置後の処理を一度に行う
        /// </summary>
        public void Plant()
        {
            AttachBomb(false);
            CompletePlant();
        }

        /// <summary>
        /// 爆弾を付ける。見た目と設置音だけで、設置後のフェーズにはまだ入らない。
        /// プレイヤーの設置モーションで、爆弾が手から離れた瞬間に呼ばれる
        /// </summary>
        /// <param name="isBombPlacedByHand">手で置いた爆弾が床に残るなら true。大きなC4は出さない。</param>
        public void AttachBomb(bool isBombPlacedByHand)
        {
            if (_isBombPlanted)
            {
                return;
            }

            _isBombPlanted = true;

            if (isBombPlacedByHand && !_showsLargeBombsWithMotion)
            {
                HideLargeBombs();
            }

            _animator.SetTrigger("Plant");

            SEEvents.PlayOneShot(SEType.MainTargetBombPlant, transform.position);
        }

        /// <summary>
        /// 付けた爆弾を数え、メイン爆弾なら設置後のフェーズへ進める。
        /// プレイヤーの設置モーションでは、立ち上がった後に呼ばれる
        /// </summary>
        public void CompletePlant()
        {
            if (!_isBombPlanted || _isPlantCompleted)
            {
                return;
            }

            _isPlantCompleted = true;

            _explosionArea.AddBombPlantCount();

            // マーカーを消す
            if (_objectiveMarkerUI != null)
            {
                if (_mainBomb)
                {
                    _objectiveMarkerUI.HideAllMarkers();      // メインに置いたら全部消す
                }
                else
                {
                    _objectiveMarkerUI.HideMarker(transform); // サブは置いた目標だけ消す
                }
            }

            //もしメイン爆弾なら設置した後のフェーズに入る
            if (_mainBomb)
            {
                if (_bombEvent == null)
                {
                    Debug.LogWarning("BombEventをアタッチして～");
                    return;
                }

                _bombEvent.Play(BombEvent.EventKind.Plant);

                SEEvents.PlayOneShot(SEType.Alarm);
            }
            else
            {
                _resultUI.AddSubTargetCount();
            }
        }

        /// <summary>
        /// 爆弾を起爆させた時の処理
        /// </summary>
        public void Explosion()
        {
            if (!_isBombPlanted)
            {
                return;
            }

            // サブが先に爆発し、メインはそのあとに爆発する。爆弾を付けたサブが無ければ待たない。
            float delaySeconds = ExtraExplosionDelaySeconds + SubTargetWaitSeconds;

            if (delaySeconds > 0f)
            {
                StartCoroutine(ExplodeAfterDelayRoutine(delaySeconds));
                return;
            }

            _animator.SetTrigger("Explosion");
        }

        public void AnimatorExplosion()
        {
            OnExploded?.Invoke();

            SEEvents.PlayOneShot(SEType.MainTargetBombExplosion);

            AddExplosionForce();
        }

        /// <summary>
        /// サブの爆発や爆発前の演出を見せてから、メインを爆発させる。
        /// 爆発の演出中は時間が止まることがあるので、実時間で待つ。
        /// </summary>
        private IEnumerator ExplodeAfterDelayRoutine(float delaySeconds)
        {
            yield return new WaitForSecondsRealtime(delaySeconds);

            _animator.SetTrigger("Explosion");
        }

        /// <summary>
        /// 大きなC4の見た目だけを消す。C4s の表示はアニメーションが切り替えるので、中の Renderer を止める。
        /// </summary>
        private void HideLargeBombs()
        {
            Transform largeBombs = _animator.transform.Find(LARGE_BOMBS_NAME);

            if (largeBombs == null)
            {
                return;
            }

            foreach (Renderer bombRenderer in largeBombs.GetComponentsInChildren<Renderer>(true))
            {
                bombRenderer.enabled = false;
            }
        }

        /// <summary>爆弾を付けたサブ (メインでない MainTarget) がシーンにあれば true。</summary>
        private bool HasPlantedSubTarget()
        {
            MainTarget[] targets = FindObjectsByType<MainTarget>(FindObjectsSortMode.None);

            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != this && !targets[i].MainBomb && targets[i].IsBombPlanted)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
