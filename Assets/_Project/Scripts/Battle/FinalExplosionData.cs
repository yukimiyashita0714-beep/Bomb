using UnityEngine;

namespace Bomb.Battle
{
    /// <summary>
    /// 最後の爆発の演出の調整値。<see cref="FinalExplosionDirector"/> に渡す。
    /// 「タメ → 連鎖 → 静けさ → 本爆発」の順に進み、使わない段階は秒数や数を 0 にすると飛ばされる。
    /// Uses Sub Targets を ON にすると「サブターゲットが順に爆発 → タメ → 静けさ → 本爆発 → 残ったブロックも全部壊す」になる。
    /// </summary>
    [CreateAssetMenu(fileName = "SO_FinalExplosionData", menuName = "Bomb/FinalExplosionData")]
    public class FinalExplosionData : ScriptableObject
    {
        // ==========================================
        // Serialize Fields
        // ==========================================

        [Header("Breath (一呼吸)")]
        [SerializeField, Range(0f, 5f), Tooltip("出口で起爆のボタンを押してから、演出 (サブの爆発かタメ) が始まるまでの間 (秒)。0 なら間無し")]
        private float _breathSeconds = 0f;

        [Header("Charge (タメ)")]
        [SerializeField, Range(0f, 5f), Tooltip("光がコアに集まっていく時間 (秒)。0 ならタメ無し")]
        private float _chargeSeconds = 1.2f;

        [SerializeField, Tooltip("集まる光の色")]
        private Color _chargeColor = new Color(1f, 0.45f, 0.2f, 1f);

        [SerializeField, Range(0f, 5000f), Tooltip("タメの終わりの光の明るさ")]
        private float _chargeLightIntensity = 60f;

        [SerializeField, Range(1f, 200f), Tooltip("タメの光が届く距離 (m)")]
        private float _chargeLightRange = 20f;

        [SerializeField, Range(0f, 1f), Tooltip("タメの間の画面の細かい揺れ (m)。だんだん強くなり、この値で終わる")]
        private float _chargeShakeAmplitude = 0.05f;

        [SerializeField, Range(0f, 60f), Tooltip("タメの光を出す高さ (m、コアから上へ)。0 ならコアの位置。外から映すときは、屋根より上にすると見える")]
        private float _chargeHeight = 0f;

        [SerializeField, Range(0f, 100f), Tooltip("タメの光を、爆発のカメラのほうへ寄せる距離 (m)。画面の同じ場所に見えたまま、壁や屋根に隠れなくなる")]
        private float _chargeTowardCamera = 0f;

        [SerializeField, Range(0f, 2f), Tooltip("タメの間の画面の揺れ (度)。だんだん強くなり、この値で終わる。Uses Camera Rotation Shake が ON のときだけ使う")]
        private float _chargeShakeDegrees = 0.12f;

        [Header("Chain (連鎖)")]
        [SerializeField, Range(0, 20), Tooltip("本爆発の前に順に起こす小さな爆発の数。0 なら連鎖無し")]
        private int _chainCount = 0;

        [SerializeField, Range(0f, 3f), Tooltip("起爆してから最初の小さな爆発までの時間 (秒)")]
        private float _chainStartDelaySeconds = 0.4f;

        [SerializeField, Range(0.05f, 2f), Tooltip("最初の爆発の間隔 (秒)")]
        private float _chainFirstIntervalSeconds = 0.36f;

        [SerializeField, Range(0.05f, 2f), Tooltip("最後の爆発の間隔 (秒)。最初より短くすると、だんだん速くなる")]
        private float _chainLastIntervalSeconds = 0.16f;

        [SerializeField, Range(1f, 40f), Tooltip("最初の小さな爆発の大きさ (半径 m)")]
        private float _chainFirstRadius = 7f;

        [SerializeField, Range(1f, 40f), Tooltip("最後の小さな爆発の大きさ (半径 m)")]
        private float _chainLastRadius = 12f;

        [SerializeField, Range(0f, 60f), Tooltip("小さな爆発で屋根や壁が飛び上がる速さ (m/s)")]
        private float _chainLaunchSpeed = 20f;

        [SerializeField, Range(0f, 5f), Tooltip("小さな爆発 1 回の画面の揺れ幅 (m)")]
        private float _chainShakeAmplitude = 0.5f;

        [SerializeField, Range(0f, 1f), Tooltip("小さな爆発の音量")]
        private float _chainVolume = 0.7f;

        [Header("Sub Targets (サブターゲットの連鎖)")]
        [SerializeField, Tooltip("ON なら、仮の小さな爆発 (上の Chain) の代わりに、爆弾を付けたサブターゲットを EXIT に近い順に爆発させてから、タメに入る")]
        private bool _usesSubTargets = false;

        [SerializeField, Range(0.7f, 5f), Tooltip("起爆してから最初のサブが爆発するまでの時間 (秒)")]
        private float _subStartDelaySeconds = 0.8f;

        [SerializeField, Range(0.1f, 5f), Tooltip("サブとサブの爆発の間隔 (秒)")]
        private float _subIntervalSeconds = 0.9f;

        [SerializeField, Range(0f, 5f), Tooltip("最後のサブが爆発してから、メインのタメに入るまでの時間 (秒)")]
        private float _subAfterSeconds = 1f;

        [SerializeField, Range(1f, 100f), Tooltip("サブの爆発で壊す範囲 (m)。広くしすぎると、メインの爆発で壊す物が残らない")]
        private float _subBlastRadius = 24f;

        [SerializeField, Range(0.05f, 3f), Tooltip("サブの爆発が範囲の端まで広がる時間 (秒)")]
        private float _subWaveSeconds = 0.5f;

        [SerializeField, Range(1f, 100f), Tooltip("サブの爆発に重ねる炎の大きさ (半径 m)")]
        private float _subVfxRadius = 18f;

        [SerializeField, Range(0f, 10f), Tooltip("サブの爆発の画面の揺れ幅 (m)")]
        private float _subShakeAmplitude = 1.2f;

        [SerializeField, Range(0.05f, 3f), Tooltip("サブの爆発で揺れている時間 (秒)")]
        private float _subShakeSeconds = 0.5f;

        [SerializeField, Range(0f, 8f), Tooltip("サブの爆発の画面の揺れ (度)。Uses Camera Rotation Shake が ON のときだけ使う。長さは上の Sub Shake Seconds")]
        private float _subShakeDegrees = 1.1f;

        [Header("Break All (マップを全部壊す。Uses Sub Targets が ON のときだけ)")]
        [SerializeField, Range(1f, 300f), Tooltip("メインの爆発で壊す範囲 (m)。マップの端まで届く大きさにする")]
        private float _mainBlastRadius = 135f;

        [SerializeField, Range(0.05f, 5f), Tooltip("メインの爆発がその範囲の端まで広がる時間 (秒)")]
        private float _mainWaveSeconds = 2f;

        [SerializeField, Range(0f, 1f), Tooltip("爆発で飛ばす壁のうち、割って破片にする割合。残りは壁ごと飛ぶ。破片は同時に出せる数に上限があるので、上げすぎると壁が消えただけに見える")]
        private float _wallShatterRatio = 0.12f;

        [SerializeField, Tooltip("ON なら、メインの爆発で壊れるのはメインのエリアだけにする。シーンのサブに全部爆弾を付けたときだけ、サブの爆発が真ん中まで広がって残りも全部壊れる。エリアの大きさは FinalExplosionDirector で決める")]
        private bool _limitsMainBlastToArea = false;

        [SerializeField, Range(1f, 150f), Tooltip("サブに全部爆弾を付けたときの、サブ 1 個の爆発が届く範囲 (m)。それぞれ自分に近い場所だけを壊すので、真ん中とマップの端まで届く大きさにする")]
        private float _fullSubBlastRadius = 70f;

        [SerializeField, Range(0.05f, 5f), Tooltip("サブに全部爆弾を付けたときの、サブの爆発がその範囲の端まで広がる時間 (秒)")]
        private float _fullSubWaveSeconds = 1.4f;

        [SerializeField, Range(1f, 100f), Tooltip("メインのエリアだけが壊れるときの、本爆発の炎の大きさ (半径 m)。全部壊れるときは Blast Radius を使う")]
        private float _areaBlastRadius = 60f;

        [SerializeField, Range(0.05f, 1f), Tooltip("メインのエリアだけが壊れるときに、衝撃波の輪を縮める割合。残る場所まで走って見えないようにする")]
        private float _areaRingScale = 0.7f;

        [SerializeField, Range(0f, 80f), Tooltip("メインのエリアだけが壊れるときに、壁や屋根を上へ飛ばす速さ (m/s)。速すぎると、すぐ画面の上へ消えて壊れたように見えない")]
        private float _areaLaunchUpSpeed = 24f;

        [SerializeField, Range(0f, 80f), Tooltip("メインのエリアだけが壊れるときに、壁や屋根を外へ飛ばす速さ (m/s)")]
        private float _areaLaunchOutwardSpeed = 34f;

        [SerializeField, Range(0, 40), Tooltip("メインのエリアだけが壊れるときに、本爆発のあとエリアの中で続けて起こす爆発の数")]
        private int _areaBurstCount = 14;

        [SerializeField, Range(0.1f, 6f), Tooltip("続けて起こす爆発を、何秒の間に散らすか (秒)")]
        private float _areaBurstSeconds = 3f;

        [SerializeField, Range(1f, 60f), Tooltip("続けて起こす爆発の炎の大きさ (半径 m)")]
        private float _areaBurstRadius = 24f;

        [SerializeField, Range(1, 200), Tooltip("波のあとに残ったブロックを、1 フレームに何個まで壊すか。重いときは下げる")]
        private int _sweepMaxPerFrame = 20;

        [SerializeField, Range(0f, 60f), Tooltip("波のあとに残ったブロックを飛ばす速さ (m/s)")]
        private float _sweepLaunchSpeed = 25f;

        [Header("Hush (静けさ)")]
        [SerializeField, Range(0f, 2f), Tooltip("本爆発の直前に、光も音も消える時間 (秒)")]
        private float _hushSeconds = 0.35f;

        [Header("Blast (本爆発)")]
        [SerializeField, Range(1f, 100f), Tooltip("本爆発に重ねる炎の大きさ (半径 m)")]
        private float _blastRadius = 42f;

        [SerializeField, Range(0f, 10000f), Tooltip("本爆発の光の明るさ")]
        private float _blastLightIntensity = 120f;

        [SerializeField, Range(1f, 300f), Tooltip("本爆発の光が届く距離 (m)")]
        private float _blastLightRange = 140f;

        [SerializeField, Range(0f, 100f), Tooltip("本爆発の光を出す高さ (m、メインから上へ)")]
        private float _blastLightHeight = 10f;

        [SerializeField, Range(0.05f, 3f), Tooltip("本爆発の光が消えるまでの時間 (秒)")]
        private float _blastLightSeconds = 0.8f;

        [SerializeField, Range(0f, 10f), Tooltip("本爆発の画面の揺れ幅 (m)。カメラが遠いので大きめにする")]
        private float _blastShakeAmplitude = 2.5f;

        [SerializeField, Range(0.05f, 5f), Tooltip("本爆発で揺れている時間 (秒)")]
        private float _blastShakeSeconds = 1.2f;

        [SerializeField, Tooltip("ON なら、位置ではなくカメラの角度を揺らす。引いた画面では、位置を少しずらしても揺れて見えないため")]
        private bool _usesCameraRotationShake = false;

        [SerializeField, Range(0f, 8f), Tooltip("本爆発の画面の揺れ (度)。Uses Camera Rotation Shake が ON のときだけ使う。長さは上の Blast Shake Seconds")]
        private float _blastShakeDegrees = 2.2f;

        [SerializeField, Range(0, 60), Tooltip("爆発の波に合わせて、マップのあちこちで起こす誘爆の数。サブが真ん中まで壊すときは、サブで分け合う。0 なら無し")]
        private int _waveBurstCount = 0;

        [SerializeField, Range(1f, 60f), Tooltip("誘爆の炎の大きさ (半径 m)")]
        private float _waveBurstRadius = 12f;

        [SerializeField, Range(0.05f, 1f), Tooltip("本爆発の直後の時間の速さ。1 ならスロー無し")]
        private float _slowTimeScale = 0.25f;

        [SerializeField, Range(0f, 2f), Tooltip("本爆発からスローに入るまでの時間 (秒、実時間)。炎が広がってから遅くすると見栄えがする")]
        private float _slowStartDelaySeconds = 0.2f;

        [SerializeField, Range(0f, 2f), Tooltip("スローを保つ時間 (秒、実時間)")]
        private float _slowHoldSeconds = 0.3f;

        [SerializeField, Range(0f, 2f), Tooltip("スローから元の速さに戻る時間 (秒、実時間)")]
        private float _slowRecoverSeconds = 0.4f;

        [Header("Camera")]
        [SerializeField, Range(-20f, 20f), Tooltip("爆発のカメラを、置いた向きから上へ傾ける角度 (度)。0 なら置いたまま。Uses Camera Rotation Shake が ON のときだけ使う")]
        private float _cameraTiltUpDegrees = 0f;

        [SerializeField, Range(0.05f, 10f), Tooltip("爆発を映すカメラが、始めの位置から終わりの位置まで動く時間 (秒)")]
        private float _cameraMoveSeconds = 2.5f;

        [SerializeField, Range(0f, 40f), Tooltip("本爆発の瞬間に視野を広げる量 (度)")]
        private float _blastFovKick = 10f;

        [SerializeField, Range(0.05f, 3f), Tooltip("広げた視野が元に戻る時間 (秒)")]
        private float _blastFovKickSeconds = 0.7f;

        [Header("Noise (監視カメラ風の切り替え)")]
        [SerializeField, Tooltip("爆発のカメラに切り替わる瞬間に、ノイズの中から現れさせる。空ならノイズ無し")]
        private SurveillanceCameraData _surveillance;

        [Header("Result")]
        [SerializeField, Range(0f, 15f), Tooltip("本爆発からクリアのリザルトを出すまでの時間 (秒)。外壁が崩れるのを見せる")]
        private float _resultDelaySeconds = 4.5f;

        // ==========================================
        // Private Fields
        // ==========================================

        // ==========================================
        // Properties
        // ==========================================

        public float BreathSeconds => _breathSeconds;

        public float ChargeSeconds => _chargeSeconds;
        public Color ChargeColor => _chargeColor;
        public float ChargeLightIntensity => _chargeLightIntensity;
        public float ChargeLightRange => _chargeLightRange;
        public float ChargeShakeAmplitude => _chargeShakeAmplitude;

        public float ChargeHeight => _chargeHeight;
        public float ChargeTowardCamera => _chargeTowardCamera;
        public float ChargeShakeDegrees => _chargeShakeDegrees;

        public int ChainCount => _chainCount;
        public float ChainStartDelaySeconds => _chainStartDelaySeconds;
        public float ChainLaunchSpeed => _chainLaunchSpeed;
        public float ChainShakeAmplitude => _chainShakeAmplitude;
        public float ChainVolume => _chainVolume;

        public bool UsesSubTargets => _usesSubTargets;
        public float SubBlastRadius => _subBlastRadius;
        public float SubWaveSeconds => _subWaveSeconds;
        public float SubVfxRadius => _subVfxRadius;
        public float SubShakeAmplitude => _subShakeAmplitude;
        public float SubShakeSeconds => _subShakeSeconds;
        public float SubShakeDegrees => _subShakeDegrees;

        public bool LimitsMainBlastToArea => _limitsMainBlastToArea;
        public float FullSubBlastRadius => _fullSubBlastRadius;
        public float FullSubWaveSeconds => _fullSubWaveSeconds;
        public float AreaBlastRadius => _areaBlastRadius;
        public float AreaRingScale => _areaRingScale;
        public float AreaLaunchUpSpeed => _areaLaunchUpSpeed;
        public float AreaLaunchOutwardSpeed => _areaLaunchOutwardSpeed;
        public int AreaBurstCount => _areaBurstCount;
        public float AreaBurstSeconds => _areaBurstSeconds;
        public float AreaBurstRadius => _areaBurstRadius;
        public float MainBlastRadius => _mainBlastRadius;
        public float MainWaveSeconds => _mainWaveSeconds;
        public float WallShatterRatio => _wallShatterRatio;
        public int SweepMaxPerFrame => _sweepMaxPerFrame;
        public float SweepLaunchSpeed => _sweepLaunchSpeed;

        public float HushSeconds => _hushSeconds;

        public float BlastRadius => _blastRadius;
        public float BlastLightIntensity => _blastLightIntensity;
        public float BlastLightRange => _blastLightRange;
        public float BlastLightHeight => _blastLightHeight;
        public float BlastLightSeconds => _blastLightSeconds;
        public float BlastShakeAmplitude => _blastShakeAmplitude;
        public float BlastShakeSeconds => _blastShakeSeconds;
        public bool UsesCameraRotationShake => _usesCameraRotationShake;
        public float BlastShakeDegrees => _blastShakeDegrees;
        public int WaveBurstCount => _waveBurstCount;
        public float WaveBurstRadius => _waveBurstRadius;
        public float SlowTimeScale => _slowTimeScale;
        public float SlowStartDelaySeconds => _slowStartDelaySeconds;
        public float SlowHoldSeconds => _slowHoldSeconds;
        public float SlowRecoverSeconds => _slowRecoverSeconds;

        public float CameraTiltUpDegrees => _cameraTiltUpDegrees;
        public float CameraMoveSeconds => _cameraMoveSeconds;
        public float BlastFovKick => _blastFovKick;
        public float BlastFovKickSeconds => _blastFovKickSeconds;

        public SurveillanceCameraData Surveillance => _surveillance;

        public float ResultDelaySeconds => _resultDelaySeconds;

        /// <summary>起爆してから本爆発までの時間 (秒)。</summary>
        public float SecondsUntilBlast => _breathSeconds + _chargeSeconds + GetChainSeconds() + _hushSeconds;

        // ==========================================
        // Unity Messages
        // ==========================================

        // ==========================================
        // Public Methods
        // ==========================================

        /// <summary>起爆してから index 番目のサブが爆発するまでの時間 (秒)。</summary>
        public float GetSubBlastSeconds(int index)
        {
            return _breathSeconds + _subStartDelaySeconds + _subIntervalSeconds * index;
        }

        /// <summary>起爆してからタメが始まるまでの時間 (秒)。爆弾を付けたサブが無ければ、一呼吸のあとすぐタメになる。</summary>
        public float GetSubChainSeconds(int plantedSubCount)
        {
            return plantedSubCount > 0 ? GetSubBlastSeconds(plantedSubCount - 1) + _subAfterSeconds : _breathSeconds;
        }

        /// <summary>サブターゲットを使うとき、起爆してから本爆発までの時間 (秒)。</summary>
        public float GetSecondsUntilBlast(int plantedSubCount)
        {
            return GetSubChainSeconds(plantedSubCount) + _chargeSeconds + _hushSeconds;
        }

        /// <summary>index 番目の小さな爆発のあと、次までの間隔 (秒)。</summary>
        public float GetChainInterval(int index)
        {
            return Mathf.Lerp(_chainFirstIntervalSeconds, _chainLastIntervalSeconds, GetChainRatio(index));
        }

        /// <summary>index 番目の小さな爆発の大きさ (半径 m)。</summary>
        public float GetChainRadius(int index)
        {
            return Mathf.Lerp(_chainFirstRadius, _chainLastRadius, GetChainRatio(index));
        }

        /// <summary>index 番目が連鎖のどこにあたるか (最初が 0、最後が 1)。</summary>
        public float GetChainRatio(int index)
        {
            return _chainCount > 1 ? Mathf.Clamp01(index / (float)(_chainCount - 1)) : 0f;
        }

        // ==========================================
        // Private Methods
        // ==========================================

        private float GetChainSeconds()
        {
            if (_chainCount <= 0)
            {
                return 0f;
            }

            float seconds = _chainStartDelaySeconds;

            for (int i = 0; i < _chainCount; i++)
            {
                seconds += GetChainInterval(i);
            }

            return seconds;
        }
    }
}
