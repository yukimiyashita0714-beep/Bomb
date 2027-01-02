using System.Collections;
using System.Collections.Generic;
using Bomb.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Bomb.Battle
{
    /// <summary>
    /// 出口で起爆したあとの、最後の爆発の見せ方 (タメ・連鎖・静けさ・揺れ・スロー・カメラ) を受け持つ。
    /// このコンポーネントがあるシーンだけで働き、無いシーンの爆発は今まで通り。
    /// 爆発そのもの (飛ばす処理と音) は <see cref="MainTarget"/> に任せ、ここは始める時を遅らせて前後に演出を足す。
    /// 時間切れの爆発 (失敗) では、ゲームオーバーの時間がずれないよう、遅らせずに揺れと炎だけを足す。
    /// </summary>
    [DisallowMultipleComponent]
    public class FinalExplosionDirector : MonoBehaviour
    {
        // ==========================================
        // Serialize Fields
        // ==========================================

        [Header("References")]
        [SerializeField, Tooltip("演出の調整値")]
        private FinalExplosionData _data;

        [SerializeField, Tooltip("爆弾の起爆・爆発を知らせるイベント。空ならシーンから探す")]
        private BombEvent _bombEvent;

        [SerializeField, Tooltip("画面を揺らすときに使う")]
        private CinemachineImpulseSource _impulseSource;

        [Header("Camera")]
        [SerializeField, Tooltip("タメの間にコアを映すカメラ。空なら最初から爆発のカメラを使う")]
        private CinemachineCamera _chargeCamera;

        [SerializeField, Tooltip("爆発を映すカメラ")]
        private CinemachineCamera _blastCamera;

        [SerializeField, Tooltip("爆発を映すカメラの、動き終わりの位置と向き。始まりはカメラを置いた場所")]
        private Transform _blastCameraEnd;

        [SerializeField, Tooltip("サブターゲットが順に爆発する間、マップ全体を映すカメラ。Uses Sub Targets が ON のときだけ使う")]
        private CinemachineCamera _subChainCamera;

        [Header("Vfx")]
        [SerializeField, Tooltip("爆発の炎。Vfx_FinalExplosion を入れる")]
        private GameObject _explosionVfxPrefab;

        [SerializeField, Tooltip("炎が等倍で想定している爆発半径 (m)")]
        [Range(0.1f, 100f)]
        private float _vfxBaseRadiusMeters = 10f;

        [SerializeField, Tooltip("本爆発の炎を出す高さ (m)。メインの部屋の屋根より上にすると、外から見て隠れない")]
        [Range(0f, 40f)]
        private float _blastVfxHeight = 10f;

        [SerializeField, Tooltip("本爆発の炎を消すまでの時間 (秒)。煙を長く残すときは延ばす")]
        [Range(1f, 30f)]
        private float _blastVfxLifetimeSeconds = 6f;

        [SerializeField, Tooltip("サブの爆発と誘爆の炎。空なら本爆発と同じ物を小さくして使う")]
        private GameObject _subVfxPrefab;

        [SerializeField, Tooltip("サブの炎が等倍で想定している爆発半径 (m)")]
        [Range(0.1f, 30f)]
        private float _subVfxBaseRadiusMeters = 10f;

        [SerializeField, Tooltip("ON なら、出口で起爆したときだけ、ターゲットにもともと付いている球の爆発を隠して、ここの炎に置き換える")]
        private bool _hidesOriginalExplosion;

        [SerializeField, Tooltip("メインのエリアの真ん中 (ワールド座標)。調整値の Limits Main Blast To Area が ON のとき、メインの爆発で壊れるのはこの箱の中だけになる。選ぶとオレンジの箱で見える")]
        private Vector3 _mainAreaCenter;

        [SerializeField, Tooltip("メインのエリアの大きさ (m)")]
        private Vector3 _mainAreaSize = Vector3.one;

        [SerializeField, Tooltip("タメの間にコアへ集まる光の粒。空なら出さない")]
        private ParticleSystem _chargeParticle;

        [SerializeField, Tooltip("タメの間にコアでふくらんでいく光。空なら出さない")]
        private ParticleSystem _chargeGlow;

        [Header("Sub Targets")]
        [SerializeField, Tooltip("サブを爆発させる順番の基準。ここに近いサブから爆発する (EXIT を入れる)")]
        private Transform _subOrderOrigin;

        [Header("Chain")]
        [SerializeField, Tooltip("連鎖の始まり (EXIT 側)")]
        private Transform _chainStart;

        [SerializeField, Tooltip("連鎖の終わり (メイン側)")]
        private Transform _chainEnd;

        [SerializeField, Tooltip("小さな爆発で飛ばすレイヤー")]
        private LayerMask _chainLayerMask;

        [SerializeField, Tooltip("小さな爆発の音。SEEvents だと同時に鳴る数の上限で途中から鳴らなくなるので、ここから直接鳴らす")]
        private AudioClip _chainClip;

        [SerializeField, Tooltip("小さな爆発の音を鳴らす AudioSource")]
        private AudioSource _chainAudioSource;

        // ==========================================
        // Private Fields
        // ==========================================

        /// <summary>MainTarget の爆発アニメが始まってから、実際に爆発するまでの時間 (秒)。Anim_Explosion のイベントの位置。</summary>
        private const float EXPLOSION_ANIMATION_LEAD_SECONDS = 0.6667f;

        private const int LIVE_CAMERA_PRIORITY = 1000;

        private const float VFX_LIFETIME_SECONDS = 6f;

        /// <summary>タメの細かい揺れを出す間隔 (秒)。</summary>
        private const float CHARGE_SHAKE_INTERVAL_SECONDS = 0.08f;

        /// <summary>小さな爆発の光が消えるまでの時間 (秒)。</summary>
        private const float CHAIN_LIGHT_SECONDS = 0.35f;

        private const float CHAIN_SHAKE_SECONDS = 0.25f;

        /// <summary>サブの爆発の光が消えるまでの時間 (秒)。</summary>
        private const float SUB_LIGHT_SECONDS = 0.6f;

        /// <summary>メインの波が終わった知らせが来ないとき、波の長さに足して待つ時間 (秒)。</summary>
        private const float SWEEP_WAIT_MARGIN_SECONDS = 1f;

        private const float SWEEP_MAX_SPIN = 8f;

        /// <summary>ターゲットのプレハブの中の、もともとの球の爆発が入っているオブジェクトの名前。</summary>
        private const string ORIGINAL_EXPLOSION_NAME = "Explosion";

        /// <summary>本爆発の炎のプレハブの中で、衝撃波の輪に付けている名前の始まり。</summary>
        private const string SHOCK_RING_NAME_PREFIX = "ShockRing";

        /// <summary>本爆発の炎のプレハブの中で、床に残る火に付けている名前。</summary>
        private const string FLOOR_FIRES_NAME = "FloorFires";

        /// <summary>床に残る火を、メインのエリアの端からどれだけ内側に収めるか (割合)。</summary>
        private const float FLOOR_FIRES_AREA_RATIO = 0.8f;

        /// <summary>カメラの角度の揺れの細かさ (1 秒あたり)。</summary>
        private const float ROTATION_SHAKE_FREQUENCY = 13f;

        /// <summary>カメラの角度の揺れ 1 回分。</summary>
        private struct RotationShake
        {
            public float StartTime;
            public float Degrees;
            public float Seconds;
        }

        private readonly List<RotationShake> _rotationShakes = new List<RotationShake>();

        private readonly HashSet<Rigidbody> _launchedBodies = new HashSet<Rigidbody>();

        /// <summary>爆弾を付けたサブを、爆発させる順に並べたもの。</summary>
        private readonly List<MainTarget> _plantedSubs = new List<MainTarget>();

        /// <summary>サブの爆発の合図につないだ処理。外すときのために覚えておく。</summary>
        private readonly List<System.Action> _subExplodedHandlers = new List<System.Action>();

        private MainTarget _mainTarget;
        private ExplosionArea _exitArea;
        private ResultUI _resultUI;
        private OuterWallCollapse _outerWallCollapse;
        private CinemachineBrain _brain;
        private CinemachineBlendDefinition _previousBlend;
        private Light _chargeLight;

        /// <summary>出口で起爆して、演出を始めたら true。時間切れの爆発では false のまま。</summary>
        private bool _isStaged;

        private bool _isBlasted;

        /// <summary>メインの爆発の波が端まで届いたら true。</summary>
        private bool _isMainWaveFinished;

        /// <summary>残ったブロックを壊し終わるのを、リザルトが待っている間 true。</summary>
        private bool _isSweeping;

        private bool _isAudioPaused;
        private bool _isBlendOverridden;

        /// <summary>自分が時間の速さを変えている間 true。</summary>
        private bool _isTimeSlowed;

        /// <summary>自分が最後に入れた時間の速さ。ほかの画面が変えたら手を引くために覚えておく。</summary>
        private float _appliedTimeScale = 1f;

        private float _defaultFixedDeltaTime;
        private float _blastRealtime;
        private float _blastCameraFov;

        /// <summary>揺れを足す前の、爆発のカメラの向き。揺れ終わったらここへ正確に戻す。</summary>
        private Quaternion _blastCameraRotation;

        /// <summary>タメの間の揺れの強さ (度)。</summary>
        private float _chargeRotationShake;

        /// <summary>マップを全部壊すなら true。サブが全部爆発するときだけ true になる。</summary>
        private bool _isWholeMapBroken;

        // ==========================================
        // Unity Messages
        // ==========================================

        private void Awake()
        {
            _defaultFixedDeltaTime = Time.fixedDeltaTime;

            if (_blastCamera != null)
            {
                _blastCameraFov = _blastCamera.Lens.FieldOfView;
                _blastCameraRotation = _blastCamera.transform.rotation;
            }
        }

        private void Update()
        {
            UpdateRotationShake();
        }

        private void OnEnable()
        {
            if (_bombEvent == null)
            {
                _bombEvent = FindAnyObjectByType<BombEvent>();
            }

            _mainTarget = FindMainTarget();
            _resultUI = FindAnyObjectByType<ResultUI>();

            if (_data == null || _bombEvent == null || _mainTarget == null)
            {
                Debug.LogWarning($"[{nameof(FinalExplosionDirector)}] 調整値か BombEvent かメインターゲットが無いので、爆発は今まで通りになる。", this);
                return;
            }

            _exitArea = FindAnyObjectByType<ExplosionArea>();

            if (_exitArea != null)
            {
                _exitArea.InPlayer += HandleEnterExit;
            }

            _bombEvent.OnEscape += HandleEscape;
            _mainTarget.OnExploded += HandleExploded;

            if (_resultUI != null)
            {
                _resultUI.ResultGate = CanShowResult;
            }
        }

        private void OnDisable()
        {
            if (_bombEvent != null)
            {
                _bombEvent.OnEscape -= HandleEscape;
            }

            if (_exitArea != null)
            {
                _exitArea.InPlayer -= HandleEnterExit;
            }

            if (_mainTarget != null)
            {
                _mainTarget.OnExploded -= HandleExploded;
                _mainTarget.OnExplosionFinished -= HandleMainWaveFinished;
                _mainTarget.ExtraExplosionDelaySeconds = 0f;
            }

            ReleaseSubTargets();

            if (_resultUI != null)
            {
                _resultUI.ResultGate = null;
            }

            // Retry などで演出の途中にシーンが変わっても、止めた音と時間の速さを次に持ち越さない
            SetAudioPaused(false);
            RestoreTimeScale();
            RestoreBlend();
        }

        /// <summary>選んでいる間、壊れる範囲を見せる。オレンジの箱がメイン、水色の球がサブ。</summary>
        private void OnDrawGizmosSelected()
        {
            if (_data == null || !_data.LimitsMainBlastToArea)
            {
                return;
            }

            Gizmos.color = new Color(1f, 0.5f, 0.1f, 1f);
            Gizmos.DrawWireCube(_mainAreaCenter, _mainAreaSize);
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 1f);

            foreach (MainTarget target in FindObjectsByType<MainTarget>(FindObjectsSortMode.None))
            {
                if (!target.MainBomb)
                {
                    Gizmos.DrawWireSphere(target.transform.position, _data.SubBlastRadius);
                }
            }
        }

        // ==========================================
        // Public Methods
        // ==========================================
        /// <summary>時間切れの爆発の揺れにかける倍率。カメラをプレイヤーの近くに置く <see cref="TimeUpBlastView"/> が弱める。普段は 1。</summary>
        public float BlastShakeScale { get; set; } = 1f;

        // ==========================================
        // Private Methods
        // ==========================================

        /// <summary>爆弾を付けたあと出口に入った。ステージ全体のカメラに切り替わる瞬間を、起爆のときと同じノイズでつなぐ。</summary>
        private void HandleEnterExit()
        {
            if (_isStaged || _isBlasted)
            {
                return;
            }

            PlayCutNoise();
        }

        /// <summary>出口で起爆した。爆発イベントの直前に届くので、ここで待ち時間を入れれば間に合う。</summary>
        private void HandleEscape()
        {
            if (_isStaged || _isBlasted)
            {
                return;
            }

            _isStaged = true;
            PlayCutNoise();

            if (_data.UsesSubTargets)
            {
                BringBlastCameraToFront();
                StageSubTargets();
                return;
            }

            float extraDelaySeconds = Mathf.Max(0f, _data.SecondsUntilBlast - EXPLOSION_ANIMATION_LEAD_SECONDS);
            _mainTarget.ExtraExplosionDelaySeconds = extraDelaySeconds;

            // 外壁が崩れ始めるのも、爆発が遅れたぶんだけ遅らせる
            _outerWallCollapse = FindAnyObjectByType<OuterWallCollapse>();

            if (_outerWallCollapse != null)
            {
                _outerWallCollapse.ExtraStartDelaySeconds = extraDelaySeconds;
            }

            StartCoroutine(StageRoutine());
        }

        /// <summary>ステージ全体や爆発のカメラに切り替わる瞬間を、監視カメラ風のノイズでつなぐ。時間切れの爆発では呼ばれない。</summary>
        private void PlayCutNoise()
        {
            if (_data.Surveillance == null)
            {
                return;
            }

            CinemachineBrain brain = FindBlastBrain();
            SurveillanceNoiseView.PlayCut(_data.Surveillance, brain != null ? brain.OutputCamera : null);
        }

        /// <summary>
        /// 爆発を映すカメラを、必ず一番手前に描く。
        /// 出口のサブ画面用のカメラも全画面に描かれることがあり、同じ depth だとどちらが上になるか決まらない。
        /// 出口側のカメラが上になると、離れたメインの爆発がまったく見えなくなる。
        /// </summary>
        private void BringBlastCameraToFront()
        {
            CinemachineBrain brain = FindBlastBrain();

            if (brain == null || brain.OutputCamera == null)
            {
                return;
            }

            Camera blastCamera = brain.OutputCamera;

            foreach (Camera other in Camera.allCameras)
            {
                if (other != blastCamera && other.targetTexture == null)
                {
                    blastCamera.depth = Mathf.Max(blastCamera.depth, other.depth + 1f);
                }
            }
        }

        /// <summary>サブターゲットを使うときの準備。爆発する時と範囲を、サブとメインにそれぞれ伝える。</summary>
        private void StageSubTargets()
        {
            CollectPlantedSubs();

            for (int i = 0; i < _plantedSubs.Count; i++)
            {
                MainTarget sub = _plantedSubs[i];
                sub.ExtraExplosionDelaySeconds = Mathf.Max(0f, _data.GetSubBlastSeconds(i) - EXPLOSION_ANIMATION_LEAD_SECONDS);
                sub.OverrideBlast(_data.SubBlastRadius, _data.SubWaveSeconds, _data.WallShatterRatio);

                if (AreSubsBreakingCenter)
                {
                    // 全部付けたときは、メインのエリア以外を分担して、真ん中までサブだけで壊しきる
                    int subIndex = i;
                    sub.OverrideBlast(_data.FullSubBlastRadius, _data.FullSubWaveSeconds, _data.WallShatterRatio);
                    sub.BlastAreaFilter = position => IsInSubShare(position, subIndex);
                }
                else if (_data.LimitsMainBlastToArea)
                {
                    // メインのエリアは、メインの爆発まで残しておく
                    sub.BlastAreaFilter = position => !IsInMainArea(position);
                }

                HideOriginalExplosion(sub);

                System.Action handler = () => HandleSubExploded(sub);
                _subExplodedHandlers.Add(handler);
                sub.OnExploded += handler;
            }

            // メインはもともとサブを少し待つので、その分を引いて、決めた時刻にちょうど爆発させる
            float extraDelaySeconds = Mathf.Max(0f, _data.GetSecondsUntilBlast(_plantedSubs.Count) - EXPLOSION_ANIMATION_LEAD_SECONDS);
            _mainTarget.ExtraExplosionDelaySeconds = extraDelaySeconds - _mainTarget.SubTargetWaitSeconds;
            _mainTarget.OverrideBlast(_data.MainBlastRadius, _data.MainWaveSeconds, _data.WallShatterRatio);

            if (_data.LimitsMainBlastToArea)
            {
                _mainTarget.BlastAreaFilter = IsInMainArea;
                _mainTarget.OverrideLaunchSpeed(_data.AreaLaunchUpSpeed, _data.AreaLaunchOutwardSpeed);
            }

            _mainTarget.OnExplosionFinished += HandleMainWaveFinished;
            HideOriginalExplosion(_mainTarget);

            _outerWallCollapse = FindAnyObjectByType<OuterWallCollapse>();

            if (_outerWallCollapse != null)
            {
                _outerWallCollapse.ExtraStartDelaySeconds = extraDelaySeconds;
            }

            // 閉まっているシャッターなどが、メインの爆発より先に砕けないようにする
            foreach (HardWall wall in FindObjectsByType<HardWall>(FindObjectsSortMode.None))
            {
                wall.ExtraMainBlastDelaySeconds = GetWallBreakDelaySeconds(wall.transform.position, extraDelaySeconds);
                wall.IgnoresMainBlast = !IsInBrokenArea(wall.transform.position);
            }

            StartCoroutine(SubTargetStageRoutine());
        }

        /// <summary>爆弾を付けたサブを集めて、EXIT に近い順に並べる。</summary>
        private void CollectPlantedSubs()
        {
            _plantedSubs.Clear();
            int subCount = 0;

            foreach (MainTarget target in FindObjectsByType<MainTarget>(FindObjectsSortMode.None))
            {
                if (target.MainBomb)
                {
                    continue;
                }

                subCount++;

                if (target.IsBombPlanted)
                {
                    _plantedSubs.Add(target);
                }
            }

            _isWholeMapBroken = !_data.LimitsMainBlastToArea || (subCount > 0 && _plantedSubs.Count == subCount);

            Vector3 origin = _subOrderOrigin != null ? _subOrderOrigin.position : Vector3.zero;
            _plantedSubs.Sort((a, b) =>
            {
                float distanceA = Vector3.Distance(a.transform.position, origin);
                float distanceB = Vector3.Distance(b.transform.position, origin);

                // 左右の角のように同じ距離のときは、毎回同じ順になるように名前で決める
                return Mathf.Abs(distanceA - distanceB) < 0.1f
                    ? string.CompareOrdinal(a.name, b.name)
                    : distanceA.CompareTo(distanceB);
            });
        }

        /// <summary>メインのエリアの中なら true。</summary>
        private bool IsInMainArea(Vector3 position)
        {
            return new Bounds(_mainAreaCenter, _mainAreaSize).Contains(position);
        }

        /// <summary>サブに全部爆弾を付けたので、サブの爆発で真ん中まで壊すなら true。</summary>
        private bool AreSubsBreakingCenter => _data.LimitsMainBlastToArea && _isWholeMapBroken;

        /// <summary>subIndex 番目のサブが壊す場所なら true。メインのエリア以外を、一番近いサブで分ける。</summary>
        private bool IsInSubShare(Vector3 position, int subIndex)
        {
            return !IsInMainArea(position) && GetNearestSubIndex(position) == subIndex;
        }

        /// <summary>一番近いサブの番号。ちょうど真ん中なら、先に爆発するほうにする。</summary>
        private int GetNearestSubIndex(Vector3 position)
        {
            int nearestIndex = -1;
            float nearestDistance = float.MaxValue;

            for (int i = 0; i < _plantedSubs.Count; i++)
            {
                if (_plantedSubs[i] == null)
                {
                    continue;
                }

                Vector3 offset = position - _plantedSubs[i].transform.position;
                offset.y = 0f;

                if (offset.magnitude < nearestDistance - 0.01f)
                {
                    nearestDistance = offset.magnitude;
                    nearestIndex = i;
                }
            }

            return nearestIndex;
        }

        /// <summary>シャッターなどが砕けるまでの時間 (秒)。サブが真ん中まで壊すときは、そのサブの波が届く時にする。</summary>
        private float GetWallBreakDelaySeconds(Vector3 position, float mainDelaySeconds)
        {
            int subIndex = AreSubsBreakingCenter && !IsInMainArea(position) ? GetNearestSubIndex(position) : -1;

            if (subIndex < 0)
            {
                return mainDelaySeconds;
            }

            float distance = Vector3.Distance(position, _plantedSubs[subIndex].transform.position);
            float arrivalSeconds = distance / _data.FullSubBlastRadius * _data.FullSubWaveSeconds;
            return Mathf.Max(0f, _data.GetSubBlastSeconds(subIndex) + arrivalSeconds - EXPLOSION_ANIMATION_LEAD_SECONDS);
        }

        /// <summary>今回の爆発で壊れる場所なら true。メインのエリアと、爆弾を付けたサブのまわりが入る。</summary>
        private bool IsInBrokenArea(Vector3 position)
        {
            if (_isWholeMapBroken || IsInMainArea(position))
            {
                return true;
            }

            for (int i = 0; i < _plantedSubs.Count; i++)
            {
                if (_plantedSubs[i] != null
                    && Vector3.Distance(position, _plantedSubs[i].transform.position) <= _data.SubBlastRadius)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// メインのエリアだけが壊れるときに、残る場所まで燃えて見えないよう、
        /// 衝撃波の輪を縮めて、床に残る火をメインのエリアの中に収める。
        /// </summary>
        private void FitVfxToMainArea(GameObject vfx)
        {
            foreach (ParticleSystem particle in vfx.GetComponentsInChildren<ParticleSystem>())
            {
                if (particle.name.StartsWith(SHOCK_RING_NAME_PREFIX))
                {
                    ParticleSystem.MainModule main = particle.main;
                    main.startSizeMultiplier *= _data.AreaRingScale;
                }
                else if (particle.name == FLOOR_FIRES_NAME)
                {
                    ParticleSystem.ShapeModule shape = particle.shape;
                    Vector3 local = particle.transform.InverseTransformPoint(_mainAreaCenter);
                    float scale = Mathf.Max(0.01f, particle.transform.lossyScale.x);
                    Vector3 size = _mainAreaSize * (FLOOR_FIRES_AREA_RATIO / scale);
                    float densityRatio = Mathf.Clamp01(size.x * size.z / Mathf.Max(1f, shape.scale.x * shape.scale.y));
                    ParticleSystem.EmissionModule emission = particle.emission;

                    emission.rateOverTimeMultiplier *= densityRatio;
                    shape.position = new Vector3(local.x, shape.position.y, local.z);
                    shape.scale = new Vector3(size.x, size.z, 1f);
                }
            }
        }

        private void ReleaseSubTargets()
        {
            for (int i = 0; i < _plantedSubs.Count; i++)
            {
                if (_plantedSubs[i] != null)
                {
                    _plantedSubs[i].OnExploded -= _subExplodedHandlers[i];
                    _plantedSubs[i].ExtraExplosionDelaySeconds = 0f;
                    _plantedSubs[i].BlastAreaFilter = null;
                }
            }

            _plantedSubs.Clear();
            _subExplodedHandlers.Clear();
        }

        /// <summary>一呼吸 → サブの連鎖 → タメ → 静けさ の順に見せる。サブが無ければ、一呼吸のあとタメから始める。</summary>
        private IEnumerator SubTargetStageRoutine()
        {
            float chargeStartTime = Time.realtimeSinceStartup + _data.GetSubChainSeconds(_plantedSubs.Count);

            OverrideBlendWithCut();

            if (_plantedSubs.Count > 0 && _subChainCamera != null)
            {
                _subChainCamera.Priority.Value = LIVE_CAMERA_PRIORITY;

                while (Time.realtimeSinceStartup < chargeStartTime)
                {
                    yield return null;
                }

                _subChainCamera.Priority.Value = 0;
            }

            if (_chargeCamera != null)
            {
                _chargeCamera.Priority.Value = LIVE_CAMERA_PRIORITY;
            }
            else
            {
                ShowBlastCamera();
            }

            while (Time.realtimeSinceStartup < chargeStartTime)
            {
                yield return null;
            }

            if (_data.ChargeSeconds > 0f)
            {
                yield return ChargeRoutine();
            }

            if (_data.HushSeconds > 0f && !_isBlasted)
            {
                SetAudioPaused(true);
            }
        }

        /// <summary>サブが爆発した瞬間。飛ばす処理と音はサブに任せ、炎と光と揺れを足す。</summary>
        private void HandleSubExploded(MainTarget sub)
        {
            Vector3 center = sub.transform.position;
            SpawnSubVfx(center, _data.SubVfxRadius);
            StartCoroutine(FlashRoutine(center + Vector3.up * 5f, _data.BlastLightIntensity * 0.5f, _data.SubBlastRadius * 2f, SUB_LIGHT_SECONDS));

            if (AreSubsBreakingCenter)
            {
                int subIndex = _plantedSubs.IndexOf(sub);
                int burstCount = Mathf.CeilToInt((float)_data.WaveBurstCount / _plantedSubs.Count);
                StartCoroutine(WaveBurstRoutine(center, _data.FullSubBlastRadius, _data.FullSubWaveSeconds, burstCount, position => IsInSubShare(position, subIndex)));
                StartCoroutine(SubSweepRoutine(center, subIndex));
            }

            if (_data.UsesCameraRotationShake)
            {
                AddRotationShake(_data.SubShakeDegrees, _data.SubShakeSeconds);
                return;
            }

            Shake(_data.SubShakeAmplitude, _data.SubShakeSeconds);
        }

        /// <summary>もともとの球の爆発を、この再生の間だけ映さないようにする。</summary>
        private void HideOriginalExplosion(MainTarget target)
        {
            Transform original = _hidesOriginalExplosion ? target.transform.Find(ORIGINAL_EXPLOSION_NAME) : null;

            if (original == null)
            {
                return;
            }

            foreach (Renderer originalRenderer in original.GetComponentsInChildren<Renderer>(true))
            {
                originalRenderer.forceRenderingOff = true;
            }
        }

        /// <summary>
        /// メインのエリアだけが壊れるときの誘爆。引いた画面でも爆発していると分かるように、
        /// 本爆発のあと、エリアの中のあちこちで少しずつ続けて爆発させる。
        /// </summary>
        private IEnumerator AreaBurstRoutine()
        {
            Vector3 halfSize = _mainAreaSize * (0.5f * FLOOR_FIRES_AREA_RATIO);
            float intervalSeconds = _data.AreaBurstSeconds / Mathf.Max(1, _data.AreaBurstCount);

            for (int i = 0; i < _data.AreaBurstCount; i++)
            {
                yield return new WaitForSeconds(intervalSeconds);

                Vector3 position = new Vector3(
                    _mainAreaCenter.x + Random.Range(-halfSize.x, halfSize.x),
                    _mainAreaCenter.y,
                    _mainAreaCenter.z + Random.Range(-halfSize.z, halfSize.z));

                SpawnSubVfx(position, _data.AreaBurstRadius * Random.Range(0.7f, 1.2f));
                AddRotationShake(_data.SubShakeDegrees * 0.4f, _data.SubShakeSeconds);
            }
        }

        /// <summary>
        /// 爆発の波が届くのに合わせて、isInArea の中のあちこちで誘爆を起こす。
        /// 場所は、まだ立っているブロックの中から、近い順に散らばるように選ぶ。
        /// </summary>
        private IEnumerator WaveBurstRoutine(Vector3 center, float radius, float waveSeconds, int maxCount, System.Func<Vector3, bool> isInArea)
        {
            var positions = new List<Vector3>();

            foreach (DestructibleBlock block in FindObjectsByType<DestructibleBlock>(FindObjectsSortMode.None))
            {
                if (!block.IsLaunched && isInArea(block.transform.position))
                {
                    positions.Add(block.transform.position);
                }
            }

            positions.Sort((a, b) => (a - center).sqrMagnitude.CompareTo((b - center).sqrMagnitude));

            int count = Mathf.Min(maxCount, positions.Count);
            float elapsedSeconds = 0f;

            for (int i = 0; i < count; i++)
            {
                int first = positions.Count * i / count;
                int last = positions.Count * (i + 1) / count;
                Vector3 position = positions[Random.Range(first, last)];
                float arrivalSeconds = Vector3.Distance(position, center) / radius * waveSeconds;

                while (elapsedSeconds < arrivalSeconds)
                {
                    yield return null;
                    elapsedSeconds += Time.deltaTime;
                }

                SpawnSubVfx(position + Vector3.up * 3f, _data.WaveBurstRadius * Random.Range(0.7f, 1.2f));
            }
        }

        private void HandleMainWaveFinished()
        {
            _isMainWaveFinished = true;
        }

        /// <summary>
        /// メインの波が端まで届いたあと、まだ残っているブロックを、メインに近い順に全部壊す。
        /// 壊れて復活の途中だったブロックは当たり判定が無く、波では拾えないことがあるため。
        /// </summary>
        private IEnumerator SweepRoutine()
        {
            float elapsedSeconds = 0f;
            float limitSeconds = _data.MainWaveSeconds + SWEEP_WAIT_MARGIN_SECONDS;

            while (!_isMainWaveFinished && elapsedSeconds < limitSeconds)
            {
                elapsedSeconds += Time.deltaTime;
                yield return null;
            }

            yield return LaunchRemainingRoutine(_mainTarget.transform.position, IsInBrokenArea);
            _isSweeping = false;
        }

        /// <summary>サブの波が真ん中まで届いたあと、受け持ちの場所にまだ残っているブロックを、メインの爆発より前に壊しきる。</summary>
        private IEnumerator SubSweepRoutine(Vector3 center, int subIndex)
        {
            yield return new WaitForSeconds(_data.FullSubWaveSeconds);
            yield return LaunchRemainingRoutine(center, position => IsInSubShare(position, subIndex));
        }

        /// <summary>isInArea の中にまだ残っているブロックを、center に近い順に飛ばす。</summary>
        private IEnumerator LaunchRemainingRoutine(Vector3 center, System.Func<Vector3, bool> isInArea)
        {
            var remaining = new List<DestructibleBlock>();

            foreach (DestructibleBlock block in FindObjectsByType<DestructibleBlock>(FindObjectsSortMode.None))
            {
                if (!block.IsLaunched && isInArea(block.transform.position))
                {
                    remaining.Add(block);
                }
            }

            remaining.Sort((a, b) =>
                (a.transform.position - center).sqrMagnitude.CompareTo((b.transform.position - center).sqrMagnitude));

            for (int i = 0; i < remaining.Count; i++)
            {
                if (remaining[i] != null)
                {
                    Vector3 outward = remaining[i].transform.position - center;
                    outward.y = 0f;
                    Vector3 velocity = (Vector3.up + outward.normalized * 0.6f) * _data.SweepLaunchSpeed;
                    bool isKeptWhole = Random.value >= _data.WallShatterRatio;
                    remaining[i].Launch(velocity, Random.insideUnitSphere * SWEEP_MAX_SPIN, isKeptWhole);
                }

                if ((i + 1) % _data.SweepMaxPerFrame == 0)
                {
                    yield return null;
                }
            }
        }

        /// <summary>一呼吸 → タメ → 連鎖 → 静けさ の順に見せる。本爆発は MainTarget から届く <see cref="HandleExploded"/> で始める。</summary>
        private IEnumerator StageRoutine()
        {
            OverrideBlendWithCut();

            if (_chargeCamera != null)
            {
                _chargeCamera.Priority.Value = LIVE_CAMERA_PRIORITY;
            }
            else
            {
                ShowBlastCamera();
            }

            if (_data.BreathSeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(_data.BreathSeconds);
            }

            if (_data.ChargeSeconds > 0f)
            {
                yield return ChargeRoutine();
            }

            if (_data.ChainCount > 0)
            {
                yield return ChainRoutine();
            }

            if (_data.HushSeconds > 0f && !_isBlasted)
            {
                SetAudioPaused(true);
            }
        }

        /// <summary>コアに光が集まり、だんだん明るく、だんだん強く揺れる。最後に光がふっと消える。</summary>
        private IEnumerator ChargeRoutine()
        {
            Vector3 center = _mainTarget.transform.position + Vector3.up * _data.ChargeHeight;
            _chargeLight = CreateLight("ChargeLight", center, _data.ChargeColor, 0f, _data.ChargeLightRange);

            // 照らす光はその場に置き、見せる光だけをカメラのほうへ寄せる
            if (_blastCamera != null)
            {
                center = Vector3.MoveTowards(center, _blastCamera.transform.position, _data.ChargeTowardCamera);
            }

            if (_chargeParticle != null)
            {
                _chargeParticle.transform.position = center;
                _chargeParticle.Play();
            }

            if (_chargeGlow != null)
            {
                // タメの長さを変えても、ちょうど終わりで一番大きくなるようにする
                foreach (ParticleSystem glow in _chargeGlow.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ParticleSystem.MainModule glowMain = glow.main;
                    glowMain.startLifetime = _data.ChargeSeconds + 0.5f;
                }

                _chargeGlow.transform.position = center;
                _chargeGlow.Play();
            }

            float startFov = _chargeCamera != null ? _chargeCamera.Lens.FieldOfView : 0f;
            float startTime = Time.realtimeSinceStartup;
            float nextShakeTime = startTime;

            while (!_isBlasted)
            {
                float ratio = (Time.realtimeSinceStartup - startTime) / _data.ChargeSeconds;

                if (ratio >= 1f)
                {
                    break;
                }

                float easedRatio = ratio * ratio;
                _chargeLight.intensity = _data.ChargeLightIntensity * easedRatio;

                if (_chargeCamera != null)
                {
                    _chargeCamera.Lens.FieldOfView = Mathf.Lerp(startFov, startFov * 0.7f, easedRatio);
                }

                if (_data.UsesCameraRotationShake)
                {
                    _chargeRotationShake = _data.ChargeShakeDegrees * easedRatio;
                }
                else if (Time.realtimeSinceStartup >= nextShakeTime)
                {
                    nextShakeTime = Time.realtimeSinceStartup + CHARGE_SHAKE_INTERVAL_SECONDS;
                    Shake(_data.ChargeShakeAmplitude * easedRatio, CHARGE_SHAKE_INTERVAL_SECONDS * 2f);
                }

                yield return null;
            }

            _chargeLight.intensity = 0f;
            _chargeRotationShake = 0f;

            if (_chargeParticle != null)
            {
                _chargeParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (_chargeGlow != null)
            {
                _chargeGlow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        /// <summary>EXIT 側からメインへ向かって、小さな爆発を順に起こす。だんだん速く、大きくなる。</summary>
        private IEnumerator ChainRoutine()
        {
            if (_chainStart == null || _chainEnd == null)
            {
                Debug.LogWarning($"[{nameof(FinalExplosionDirector)}] 連鎖の始まりか終わりが無いので、連鎖を飛ばす。", this);
                yield break;
            }

            // フレームの遅れが積み重なって本爆発とずれないよう、始めた時刻からの秒数で待つ
            float nextTime = Time.realtimeSinceStartup + _data.ChainStartDelaySeconds;

            for (int i = 0; i < _data.ChainCount; i++)
            {
                while (Time.realtimeSinceStartup < nextTime)
                {
                    yield return null;
                }

                if (_isBlasted)
                {
                    yield break;
                }

                Vector3 position = Vector3.Lerp(_chainStart.position, _chainEnd.position, _data.GetChainRatio(i));
                ExplodeSmall(position, _data.GetChainRadius(i), _data.GetChainRatio(i));
                nextTime += _data.GetChainInterval(i);
            }

            while (Time.realtimeSinceStartup < nextTime)
            {
                yield return null;
            }
        }

        private void ExplodeSmall(Vector3 position, float radius, float chainRatio)
        {
            SpawnVfx(_explosionVfxPrefab, position, radius / _vfxBaseRadiusMeters, VFX_LIFETIME_SECONDS);
            StartCoroutine(FlashRoutine(position, _data.BlastLightIntensity * 0.3f, radius * 4f, CHAIN_LIGHT_SECONDS));
            PlayChainSound(chainRatio);
            Shake(_data.ChainShakeAmplitude, CHAIN_SHAKE_SECONDS);
            LaunchAround(position, radius);
        }

        /// <summary>だんだん高く大きく鳴らして、本爆発へ近づいていく感じを出す。</summary>
        private void PlayChainSound(float chainRatio)
        {
            if (_chainClip == null || _chainAudioSource == null)
            {
                return;
            }

            _chainAudioSource.pitch = Mathf.Lerp(0.9f, 1.15f, chainRatio);
            _chainAudioSource.PlayOneShot(_chainClip, _data.ChainVolume * Mathf.Lerp(0.6f, 1f, chainRatio));
        }

        /// <summary>小さな爆発のまわりの屋根や壁を飛ばす。飛ばした物はメインの爆発と同じく元に戻らない。</summary>
        private void LaunchAround(Vector3 center, float radius)
        {
            Collider[] colliders = Physics.OverlapSphere(center, radius, _chainLayerMask, QueryTriggerInteraction.Ignore);

            foreach (Collider collider in colliders)
            {
                Rigidbody body = collider.attachedRigidbody;

                if (body == null || !_launchedBodies.Add(body))
                {
                    continue;
                }

                // 固まって動かないよう、中心から外向きの速さも少し足す
                Vector3 outward = body.worldCenterOfMass - center;
                outward.y = 0f;
                Vector3 velocity = (Vector3.up + outward.normalized * 0.4f) * (_data.ChainLaunchSpeed * Random.Range(0.6f, 1f));
                Vector3 spin = Random.insideUnitSphere * 6f;

                if (body.TryGetComponent(out DestructibleBlock block))
                {
                    if (!block.IsLaunched)
                    {
                        block.Launch(velocity, spin);
                    }

                    continue;
                }

                body.isKinematic = false;
                body.AddForce(velocity, ForceMode.VelocityChange);
                body.AddTorque(spin, ForceMode.VelocityChange);
            }
        }

        /// <summary>本爆発の瞬間。MainTarget が爆発音を鳴らす直前に届く。</summary>
        private void HandleExploded()
        {
            if (_isBlasted)
            {
                return;
            }

            _isBlasted = true;
            _blastRealtime = Time.realtimeSinceStartup;
            SetAudioPaused(false);

            Vector3 center = _mainTarget.transform.position;
            bool isAreaOnly = _isStaged && _data.UsesSubTargets && _data.LimitsMainBlastToArea;
            float blastRadius = isAreaOnly ? _data.AreaBlastRadius : _data.BlastRadius;
            GameObject blastVfx = SpawnVfx(_explosionVfxPrefab, center + Vector3.up * _blastVfxHeight, blastRadius / _vfxBaseRadiusMeters, _blastVfxLifetimeSeconds);

            if (isAreaOnly && blastVfx != null)
            {
                FitVfxToMainArea(blastVfx);
            }

            StartCoroutine(FlashRoutine(center + Vector3.up * _data.BlastLightHeight, _data.BlastLightIntensity, _data.BlastLightRange, _data.BlastLightSeconds));

            if (_isStaged && _data.UsesCameraRotationShake)
            {
                AddRotationShake(_data.BlastShakeDegrees, _data.BlastShakeSeconds);
            }
            else
            {
                Shake(_data.BlastShakeAmplitude * BlastShakeScale, _data.BlastShakeSeconds);
            }

            if (!_isStaged)
            {
                return;
            }

            if (_chargeCamera != null)
            {
                _chargeCamera.Priority.Value = 0;
                ShowBlastCamera();
            }

            if (_data.UsesSubTargets)
            {
                _isSweeping = true;
                StartCoroutine(SweepRoutine());
                StartCoroutine(isAreaOnly
                    ? AreaBurstRoutine()
                    : WaveBurstRoutine(center, _data.MainBlastRadius, _data.MainWaveSeconds, _data.WaveBurstCount, IsInBrokenArea));
            }

            StartCoroutine(FovKickRoutine());
            StartCoroutine(SlowMotionRoutine());
        }

        private void ShowBlastCamera()
        {
            if (_blastCamera == null)
            {
                return;
            }

            _blastCamera.Priority.Value = LIVE_CAMERA_PRIORITY;

            if (_blastCameraEnd != null)
            {
                StartCoroutine(MoveBlastCameraRoutine());
            }
        }

        private IEnumerator MoveBlastCameraRoutine()
        {
            Transform cameraTransform = _blastCamera.transform;
            Vector3 startPosition = cameraTransform.position;
            Quaternion startRotation = cameraTransform.rotation;
            float elapsedSeconds = 0f;

            while (elapsedSeconds < _data.CameraMoveSeconds)
            {
                elapsedSeconds += Time.unscaledDeltaTime;
                float ratio = Mathf.SmoothStep(0f, 1f, elapsedSeconds / _data.CameraMoveSeconds);

                cameraTransform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, _blastCameraEnd.position, ratio),
                    Quaternion.Slerp(startRotation, _blastCameraEnd.rotation, ratio));
                yield return null;
            }
        }

        /// <summary>爆発の勢いで視野が一瞬広がり、ゆっくり戻る。</summary>
        private IEnumerator FovKickRoutine()
        {
            if (_blastCamera == null)
            {
                yield break;
            }

            float elapsedSeconds = 0f;

            while (elapsedSeconds < _data.BlastFovKickSeconds)
            {
                float remainingRatio = 1f - elapsedSeconds / _data.BlastFovKickSeconds;
                _blastCamera.Lens.FieldOfView = _blastCameraFov + _data.BlastFovKick * remainingRatio * remainingRatio;
                yield return null;
                elapsedSeconds += Time.unscaledDeltaTime;
            }

            _blastCamera.Lens.FieldOfView = _blastCameraFov;
        }

        /// <summary>爆発の直後だけ時間を遅くする。リザルトなどが時間の速さを変えたら、そこで手を引く。</summary>
        private IEnumerator SlowMotionRoutine()
        {
            if (_data.SlowTimeScale >= 1f)
            {
                yield break;
            }

            yield return new WaitForSecondsRealtime(_data.SlowStartDelaySeconds);

            if (!Mathf.Approximately(Time.timeScale, 1f))
            {
                yield break;
            }

            _isTimeSlowed = true;
            _appliedTimeScale = Time.timeScale;
            float totalSeconds = _data.SlowHoldSeconds + _data.SlowRecoverSeconds;
            float elapsedSeconds = 0f;

            while (elapsedSeconds < totalSeconds && _isTimeSlowed)
            {
                if (!Mathf.Approximately(Time.timeScale, _appliedTimeScale))
                {
                    break;
                }

                float recoverRatio = _data.SlowRecoverSeconds > 0f
                    ? Mathf.Clamp01((elapsedSeconds - _data.SlowHoldSeconds) / _data.SlowRecoverSeconds)
                    : 0f;

                ApplyTimeScale(Mathf.Lerp(_data.SlowTimeScale, 1f, recoverRatio));
                yield return null;
                elapsedSeconds += Time.unscaledDeltaTime;
            }

            RestoreTimeScale();
        }

        private void ApplyTimeScale(float timeScale)
        {
            Time.timeScale = timeScale;
            _appliedTimeScale = Time.timeScale;

            // 物理の刻みも一緒に細かくしないと、飛んでいる壁がカクカクして見える
            Time.fixedDeltaTime = _defaultFixedDeltaTime * timeScale;
        }

        private void RestoreTimeScale()
        {
            if (!_isTimeSlowed)
            {
                return;
            }

            _isTimeSlowed = false;
            Time.fixedDeltaTime = _defaultFixedDeltaTime;

            // ほかの画面が止めたり戻したりしていたら、それを上書きしない
            if (Mathf.Approximately(Time.timeScale, _appliedTimeScale))
            {
                Time.timeScale = 1f;
            }
        }

        /// <summary>クリアのリザルトを出してよいか。本爆発のあと、外壁が崩れるのを見せてから出す。</summary>
        private bool CanShowResult()
        {
            return _isBlasted && !_isSweeping && Time.realtimeSinceStartup - _blastRealtime >= _data.ResultDelaySeconds;
        }

        /// <summary>画面を揺らす。ポーズメニューの OPTIONS で揺れをオフにしていたら揺らさない。</summary>
        private void Shake(float amplitude, float seconds)
        {
            if (!GameSettings.IsCameraShakeEnabled || _impulseSource == null || amplitude <= 0f)
            {
                return;
            }

            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);

            _impulseSource.ImpulseDefinition.ImpulseDuration = seconds;
            _impulseSource.GenerateImpulseWithVelocity(direction * amplitude);
        }

        /// <summary>カメラの角度の揺れを 1 回分足す。OPTIONS で揺れをオフにしていたら揺らさない。</summary>
        private void AddRotationShake(float degrees, float seconds)
        {
            if (!GameSettings.IsCameraShakeEnabled || degrees <= 0f || seconds <= 0f)
            {
                return;
            }

            _rotationShakes.Add(new RotationShake
            {
                StartTime = Time.realtimeSinceStartup,
                Degrees = degrees,
                Seconds = seconds,
            });
        }

        /// <summary>
        /// 爆発のカメラの向きに揺れを足す。最初が一番強く、だんだん収まる。
        /// 毎フレーム元の向きから計算し直すので、揺れ終わると元の構図に正確に戻る。
        /// </summary>
        private void UpdateRotationShake()
        {
            if (!_isStaged || _blastCamera == null || !_data.UsesCameraRotationShake)
            {
                return;
            }

            Quaternion restRotation = _blastCameraRotation * Quaternion.Euler(-_data.CameraTiltUpDegrees, 0f, 0f);
            float now = Time.realtimeSinceStartup;
            float strength = GameSettings.IsCameraShakeEnabled ? _chargeRotationShake : 0f;

            for (int i = _rotationShakes.Count - 1; i >= 0; i--)
            {
                float remainingRatio = 1f - (now - _rotationShakes[i].StartTime) / _rotationShakes[i].Seconds;

                if (remainingRatio <= 0f)
                {
                    _rotationShakes.RemoveAt(i);
                    continue;
                }

                strength += _rotationShakes[i].Degrees * remainingRatio * remainingRatio;
            }

            if (strength <= 0f)
            {
                _blastCamera.transform.rotation = restRotation;
                return;
            }

            float noiseTime = now * ROTATION_SHAKE_FREQUENCY;
            float pitch = Mathf.PerlinNoise(noiseTime, 0.5f) * 2f - 1f;
            float yaw = Mathf.PerlinNoise(noiseTime, 17.5f) * 2f - 1f;
            float roll = Mathf.PerlinNoise(noiseTime, 43.5f) * 2f - 1f;

            _blastCamera.transform.rotation = restRotation
                * Quaternion.Euler(pitch * strength * 1.6f, yaw * strength * 1.6f, roll * strength * 0.5f);
        }

        private void SpawnSubVfx(Vector3 position, float radius)
        {
            if (_subVfxPrefab != null)
            {
                SpawnVfx(_subVfxPrefab, position, radius / _subVfxBaseRadiusMeters, VFX_LIFETIME_SECONDS);
                return;
            }

            SpawnVfx(_explosionVfxPrefab, position, radius / _vfxBaseRadiusMeters, VFX_LIFETIME_SECONDS);
        }

        private static GameObject SpawnVfx(GameObject prefab, Vector3 position, float scale, float lifetimeSeconds)
        {
            if (prefab == null)
            {
                return null;
            }

            GameObject vfx = Instantiate(prefab, position, Quaternion.identity);
            vfx.transform.localScale = prefab.transform.localScale * scale;
            Destroy(vfx, lifetimeSeconds);
            return vfx;
        }

        private IEnumerator FlashRoutine(Vector3 position, float intensity, float range, float seconds)
        {
            Light flash = CreateLight("BlastLight", position, _data.ChargeColor, intensity, range);
            float elapsedSeconds = 0f;

            while (elapsedSeconds < seconds)
            {
                float remainingRatio = 1f - elapsedSeconds / seconds;
                flash.intensity = intensity * remainingRatio * remainingRatio;
                yield return null;
                elapsedSeconds += Time.unscaledDeltaTime;
            }

            Destroy(flash.gameObject);
        }

        private Light CreateLight(string lightName, Vector3 position, Color color, float intensity, float range)
        {
            var created = new GameObject(lightName);
            created.transform.SetParent(transform, false);
            created.transform.position = position;

            Light createdLight = created.AddComponent<Light>();
            createdLight.type = LightType.Point;
            createdLight.shadows = LightShadows.None;

            // 1つの物に当たる光の数には上限があるので、マップの照明に負けて消えないよう優先させる
            createdLight.renderMode = LightRenderMode.ForcePixel;
            createdLight.color = color;
            createdLight.intensity = intensity;
            createdLight.range = range;
            return createdLight;
        }

        private void SetAudioPaused(bool isPaused)
        {
            if (_isAudioPaused == isPaused)
            {
                return;
            }

            _isAudioPaused = isPaused;
            AudioListener.pause = isPaused;
        }

        /// <summary>演出のカメラには、なめらかにつながず一瞬で切り替える。</summary>
        private void OverrideBlendWithCut()
        {
            if (_isBlendOverridden)
            {
                return;
            }

            _brain = FindBlastBrain();

            if (_brain == null)
            {
                return;
            }

            _isBlendOverridden = true;
            _previousBlend = _brain.DefaultBlend;
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        }

        private void RestoreBlend()
        {
            if (_isBlendOverridden && _brain != null)
            {
                _brain.DefaultBlend = _previousBlend;
            }

            _isBlendOverridden = false;
        }

        /// <summary>
        /// 爆発のカメラを映す CinemachineBrain。
        /// Ship にはサブ画面用のカメラもあり、どちらも MainCamera タグなので、映す先のチャンネルが合うものを選ぶ。
        /// </summary>
        private CinemachineBrain FindBlastBrain()
        {
            foreach (CinemachineBrain brain in FindObjectsByType<CinemachineBrain>(FindObjectsSortMode.None))
            {
                if (_blastCamera == null || ((int)brain.ChannelMask & (int)_blastCamera.OutputChannel) != 0)
                {
                    return brain;
                }
            }

            return null;
        }

        /// <summary>シーンにあるメインの MainTarget。無ければ null。</summary>
        private static MainTarget FindMainTarget()
        {
            MainTarget[] targets = FindObjectsByType<MainTarget>(FindObjectsSortMode.None);

            foreach (MainTarget target in targets)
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
