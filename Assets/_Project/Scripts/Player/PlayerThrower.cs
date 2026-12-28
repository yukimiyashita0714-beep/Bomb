using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>投擲の強さの決め方。</summary>
public enum ThrowMode
{
    /// <summary>押した瞬間に、決まった強さで投げる。</summary>
    Fixed,

    /// <summary>押している間チャージし、離した強さで投げる。</summary>
    Charge,
}

/// <summary>
/// マウスの左クリック（ゲームパッドは RT / R2）でグレネードを投げる。クールタイムとチャージの管理もここが持つ。
/// グレネードの中身（信管・爆発）には触らず、Rigidbody に力を加えるところまでを担当する。
/// </summary>
[DisallowMultipleComponent]
public class PlayerThrower : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Data")]
    [SerializeField, Tooltip("クールタイムや投擲の強さ。数値はこのアセット側で変える")]
    private PlayerData _data;

    [Header("Mode")]
    [SerializeField, Tooltip("Fixed=押した瞬間に固定の強さ / Charge=長押しでチャージ")]
    private ThrowMode _mode = ThrowMode.Fixed;

    [Header("References")]
    [SerializeField, Tooltip("投げるグレネードのプレハブ。Rigidbody が必要")]
    private GameObject _grenadePrefab;

    [Header("Hand")]
    [SerializeField, Tooltip("グレネードと予測線を出す手の骨。空ならモデルの中から RightHand を探す。見つからなければ PlayerData の ThrowOffset の位置から出す")]
    private Transform _throwHand;

    [SerializeField, Tooltip("手の骨からのずらし量 (m)。プレイヤーの向き基準で Z が前方、Y が上。手のひらの中に合わせたいときに使う")]
    private Vector3 _handOffset = Vector3.zero;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>投げた瞬間に加えるひねりの強さ。投擲力に対する倍率。</summary>
    private const float SPIN_RATIO = 0.3f;

    private const string THROW_ACTION_NAME = "Throw";
    private const string KEY_THROW = "<Mouse>/leftButton";
    private const string PAD_THROW = "<Gamepad>/rightTrigger";

    /// <summary>手の骨が未設定のときに探す名前。</summary>
    private const string HAND_BONE_NAME = "RightHand";

    /// <summary>
    /// 動くほうの体の骨の根元の名前。モデルには古い体も同居しているので、こちらの下にある手を優先する。
    /// </summary>
    private const string SKELETON_ROOT_NAME = "Hips";

    // NOTE: 投擲入力は ReceiveActions から外しているため、別の入力クラスに分けるまでここで持つ
    private InputAction _throwAction;
    private CharacterController _characterController;
    private PlayerController _playerController;

    private float _cooldownTimer;
    private float _chargeTimer;
    private bool _isCharging;

    /// <summary>true の間は投げられない。爆弾の設置モーション中に使う。</summary>
    private bool _isThrowLocked;
    private float _projectileMass = 1f;

    /// <summary>前のフレームの終わりにカーソルが固定されていたら true。固定し直すクリックで投げないために使う。</summary>
    private bool _wasCursorLocked;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>投げられる状態なら true。</summary>
    public bool CanThrow => _cooldownTimer <= 0f;

    /// <summary>投擲キーが押されている間 true。UI の表示判定に使う。</summary>
    public bool IsThrowHeld => !_isThrowLocked && _throwAction != null && _throwAction.IsPressed();

    /// <summary>クールタイムの残り割合 (1 で投げた直後、0 で投げられる)。UI ゲージ向け。</summary>
    public float CooldownRatio
    {
        get
        {
            if (_data == null || _data.ThrowCooldown <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(_cooldownTimer / _data.ThrowCooldown);
        }
    }

    /// <summary>チャージ量 (0〜1)。Fixed モードでは常に 0。</summary>
    public float ChargeRatio
    {
        get
        {
            if (!_isCharging || _data == null || _data.MaxChargeTime <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(_chargeTimer / _data.MaxChargeTime);
        }
    }

    /// <summary>現在の投擲モード。</summary>
    public ThrowMode Mode => _mode;

    /// <summary>チャージ中なら true。</summary>
    public bool IsCharging => _isCharging;

    /// <summary>今この瞬間に投げたときの生成位置。手の骨があれば手の位置、無ければ PlayerData の ThrowOffset の位置。</summary>
    public Vector3 ThrowOrigin
    {
        get
        {
            if (_throwHand != null)
            {
                return _throwHand.position + transform.rotation * _handOffset;
            }

            return _data != null ? transform.position + transform.rotation * _data.ThrowOffset : transform.position;
        }
    }

    /// <summary>今この瞬間に投げたときの方向（正規化済み）。</summary>
    public Vector3 ThrowDirection => CalculateThrowDirection();

    /// <summary>今この瞬間に投げたときに加わる力 (N·s)。</summary>
    public float PendingImpulse
    {
        get
        {
            if (_data == null)
            {
                return 0f;
            }

            return _mode == ThrowMode.Fixed
                ? _data.FixedThrowImpulse
                : _data.GetChargedImpulse(ChargeRatio);
        }
    }

    /// <summary>今この瞬間に投げたときの初速度 (m/s)。予測線はこれを使う。</summary>
    public Vector3 PendingVelocity => CalculateVelocity(PendingImpulse, PendingStraightness);

    /// <summary>今この瞬間に投げたときの重力の倍率。予測線は Physics.gravity にこれを掛ける。</summary>
    public float PendingGravityScale =>
        _data != null ? _data.GetFlightGravityScale(PendingStraightness) : 1f;

    /// <summary>今この瞬間に投げたときのまっすぐ度 (0〜1)。Fixed モードでは常に 0。</summary>
    public float PendingStraightness =>
        _data != null && _mode == ThrowMode.Charge ? _data.GetStraightness(ChargeRatio) : 0f;

    // ==========================================
    // Events
    // ==========================================

    /// <summary>クールタイムの残り割合が変わったときに発火する。</summary>
    public event Action<float> OnCooldownRatioChanged;

    /// <summary>チャージ量が変わったときに発火する。</summary>
    public event Action<float> OnChargeRatioChanged;

    /// <summary>投げた瞬間に発火する。引数は実際に加えた力。</summary>
    public event Action<float> OnThrown;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        // 長押しチャージに使うので、IsPressed / WasPressedThisFrame で押下状態をそのまま見る。
        _throwAction = new InputAction(THROW_ACTION_NAME, InputActionType.Button, KEY_THROW);
        _throwAction.AddBinding(PAD_THROW);
        _characterController = GetComponent<CharacterController>();
        _playerController = GetComponent<PlayerController>();

        if (_throwHand == null)
        {
            _throwHand = FindHandBone();
        }

        if (_data == null)
        {
            Debug.LogError($"[{nameof(PlayerThrower)}] PlayerData が未設定のため動作できない。", this);
            enabled = false;
            return;
        }

        if (_grenadePrefab == null)
        {
            Debug.LogError($"[{nameof(PlayerThrower)}] グレネードのプレハブが未設定のため動作できない。", this);
            enabled = false;
            return;
        }

        // 予測線は初速 (= 力積 ÷ 質量) が要る。質量はプレハブ側が持っているので控えておく。
        if (_grenadePrefab.TryGetComponent(out Rigidbody prefabBody))
        {
            _projectileMass = prefabBody.mass;
        }
    }

    private void OnEnable()
    {
        _throwAction.Enable();
        _wasCursorLocked = Cursor.lockState == CursorLockMode.Locked;
    }

    private void OnDisable()
    {
        _throwAction.Disable();
    }

    private void OnDestroy()
    {
        _throwAction.Dispose();
    }

    private void Update()
    {
        TickCooldown();

        if (_isThrowLocked)
        {
            return;
        }

        if (_mode == ThrowMode.Fixed)
        {
            UpdateFixedMode();
        }
        else
        {
            UpdateChargeMode();
        }
    }

    private void LateUpdate()
    {
        _wasCursorLocked = Cursor.lockState == CursorLockMode.Locked;
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// 投擲を止める・戻す。止めるときにチャージ中だったら、投げずにチャージを取り消す。
    /// enabled を使わないのは、起爆後に投擲を止める処理 (PlayerDamageReceiver) と取り合わないようにするため。
    /// </summary>
    public void SetThrowLocked(bool isLocked)
    {
        _isThrowLocked = isLocked;

        if (!isLocked || !_isCharging)
        {
            return;
        }

        _isCharging = false;
        _chargeTimer = 0f;
        OnChargeRatioChanged?.Invoke(0f);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void TickCooldown()
    {
        if (_cooldownTimer <= 0f)
        {
            return;
        }

        _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);
        OnCooldownRatioChanged?.Invoke(CooldownRatio);
    }

    private void UpdateFixedMode()
    {
        if (!WasThrowPressedThisFrame() || !CanThrow)
        {
            return;
        }

        Throw(_data.FixedThrowImpulse, 0f);
    }

    private void UpdateChargeMode()
    {
        if (!_isCharging)
        {
            // クールタイム中はチャージ自体を始めさせない。
            // 始められてしまうと、溜め終わった瞬間に飛ぶ挙動になって待ち時間が意味を失う。
            if (WasThrowPressedThisFrame() && CanThrow)
            {
                _isCharging = true;
                _chargeTimer = 0f;
                OnChargeRatioChanged?.Invoke(0f);
            }

            return;
        }

        if (_throwAction.IsPressed())
        {
            _chargeTimer = Mathf.Min(_chargeTimer + Time.deltaTime, _data.MaxChargeTime);
            OnChargeRatioChanged?.Invoke(ChargeRatio);
            return;
        }

        // 離した。WasReleasedThisFrame を待たずに「押していない」で判定するのは、
        // フォーカスが外れてキーを離した場合に溜めっぱなしで固まるのを避けるため。
        float impulse = _data.GetChargedImpulse(ChargeRatio);
        float straightness = PendingStraightness;

        _isCharging = false;
        _chargeTimer = 0f;
        OnChargeRatioChanged?.Invoke(0f);

        Throw(impulse, straightness);
    }

    /// <summary>
    /// 投擲ボタンがこのフレームで押されたら true。
    /// カーソルの固定が外れている間のクリックは、画面に戻るための操作（CursorLocker が固定し直す）なので投げない。
    /// CursorLocker が同じフレームで先に固定し直すこともあるため、前のフレームの状態も見る。
    /// </summary>
    private bool WasThrowPressedThisFrame()
    {
        if (!_throwAction.WasPressedThisFrame())
        {
            return false;
        }

        bool isMouse = _throwAction.activeControl != null && _throwAction.activeControl.device is Mouse;
        return !isMouse || (_wasCursorLocked && Cursor.lockState == CursorLockMode.Locked);
    }

    private void Throw(float impulse, float straightness)
    {
        Vector3 velocity = CalculateVelocity(impulse, straightness);
        // 予測線と同じ位置から出す
        Vector3 spawnPosition = ThrowOrigin;

        GameObject instance = Instantiate(_grenadePrefab, spawnPosition, transform.rotation);

        if (!instance.TryGetComponent(out Rigidbody body))
        {
            Debug.LogError(
                $"[{nameof(PlayerThrower)}] {_grenadePrefab.name} に Rigidbody が無いので投げられない。",
                this);
            Destroy(instance);
            return;
        }

        IgnorePlayerCollision(instance);

        // 予測線と同じ初速・重力で飛ばす。Grenade が無い物は Unity の重力のまま飛ばす。
        if (instance.TryGetComponent(out Grenade grenade))
        {
            float gravityScale = _data.GetFlightGravityScale(straightness);
            grenade.Throw(velocity, gravityScale, _data.GetGravityScaleAfterHit(gravityScale));
        }
        else
        {
            body.AddForce(velocity, ForceMode.VelocityChange);
        }

        // 転がるだけだと置物に見えるので、投げた瞬間に軽く回しておく。
        body.AddTorque(UnityEngine.Random.insideUnitSphere * (impulse * SPIN_RATIO), ForceMode.Impulse);

        _cooldownTimer = _data.ThrowCooldown;
        OnCooldownRatioChanged?.Invoke(CooldownRatio);
        OnThrown?.Invoke(impulse);
    }

    /// <summary>
    /// モデルの中から右手の骨を探す。動くほうの体（Hips の下）にある手を優先し、無ければ最初に見つかった手を使う。
    /// 見つからなければ null（ThrowOffset の位置から出す）。
    /// </summary>
    private Transform FindHandBone()
    {
        Transform fallback = null;

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name != HAND_BONE_NAME)
            {
                continue;
            }

            if (HasAncestorNamed(child, SKELETON_ROOT_NAME))
            {
                return child;
            }

            if (fallback == null)
            {
                fallback = child;
            }
        }

        if (fallback == null)
        {
            Debug.LogWarning(
                $"[{nameof(PlayerThrower)}] 手の骨 {HAND_BONE_NAME} が見つからないので、PlayerData の ThrowOffset の位置から投げる。",
                this);
        }

        return fallback;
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

    private Vector3 CalculateThrowDirection()
    {
        return CalculateThrowDirection(PendingStraightness);
    }

    private Vector3 CalculateThrowDirection(float straightness)
    {
        // transform.right 周りの正回転は下向きなので、投げ上げるには負の角度を与える。
        float angle = 0f;

        if (_data != null)
        {
            // 見上げた分だけ上へ投げる。下を向いたときは今までどおりの角度のまま。
            float lookUpDegrees = _playerController != null ? _playerController.LookUpDegrees : 0f;
            float baseAngle = _data.GetThrowAngleDegrees(straightness);
            angle = Mathf.Max(baseAngle, Mathf.Min(baseAngle + lookUpDegrees, _data.MaxThrowAngleDegrees));
        }

        Quaternion pitch = Quaternion.AngleAxis(-angle, transform.right);
        return (pitch * transform.forward).normalized;
    }

    /// <summary>初速度 (m/s) = 向き × 力積 ÷ 質量 × 速さの倍率。</summary>
    private Vector3 CalculateVelocity(float impulse, float straightness)
    {
        if (_data == null || _projectileMass <= Mathf.Epsilon)
        {
            return Vector3.zero;
        }

        float speed = impulse / _projectileMass * _data.FlightSpeedScale;
        return CalculateThrowDirection(straightness) * speed;
    }

    private void IgnorePlayerCollision(GameObject instance)
    {
        if (_characterController == null)
        {
            return;
        }

        // 生成位置がプレイヤーの判定に少しでも重なると、出た瞬間に弾かれて足元に落ちる。
        foreach (Collider grenadeCollider in instance.GetComponentsInChildren<Collider>())
        {
            Physics.IgnoreCollision(grenadeCollider, _characterController);
        }
    }
}
