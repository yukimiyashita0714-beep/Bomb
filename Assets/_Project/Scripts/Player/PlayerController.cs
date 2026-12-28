using UnityEngine;

/// <summary>
/// CharacterController を使ったプレイヤーの水平移動・ジャンプ・向き変更を扱う。
/// 速度などの数値は <see cref="PlayerData"/> から読む。
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInputReceiver))]
[DisallowMultipleComponent]
public class PlayerController : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [Header("Data")]
    [SerializeField, Tooltip("移動と投擲の調整値。数値はこのアセット側で変える")]
    private PlayerData _data;

    [Header("References")]
    [SerializeField, Tooltip("移動と向きの基準にするカメラ。未設定ならワールド軸基準で動く")]
    private Transform _cameraTransform;

    [SerializeField, Tooltip("チャージ中かを読む PlayerThrower。空なら同じオブジェクトから探す。無ければチャージ中も遅くならない")]
    private PlayerThrower _thrower;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>この二乗値を下回る入力は無入力として扱う。</summary>
    private const float INPUT_THRESHOLD_SQR = 0.01f;

    /// <summary>接地中に与え続ける下向き速度 (m/s)。</summary>
    private const float GROUND_STICK_VELOCITY = -2f;

    /// <summary>地面へ吸い付けるときに下へ飛ばす球の太さ (体の半径に対する割合)。細めにして、横の壁に当たらないようにする。</summary>
    private const float GROUND_SNAP_RADIUS_RATIO = 0.9f;

    private CharacterController _characterController;
    private PlayerInputReceiver _inputReceiver;

    private float _verticalVelocity;
    private float _currentSpeed;

    /// <summary>今の水平方向の速度。入力の速度へ少しずつ近づけて、動き出しと止まり方を滑らかにする。</summary>
    private Vector3 _horizontalVelocity;

    /// <summary>前のフレームで接地していたら true。段差を下りた瞬間に地面へ吸い付けるかの判断に使う。</summary>
    private bool _wasGrounded;

    /// <summary>true の間は入力で動かない。爆弾の設置モーション中に使う。</summary>
    private bool _isMovementLocked;

    /// <summary>入力を止めている間に、体を寄せていく位置。高さは使わない。</summary>
    private Vector3 _lockedPosition;

    /// <summary>入力を止めている間に、体を向ける方向 (水平)。</summary>
    private Vector3 _lockedForward;

    /// <summary>入力を戻した直後、体の向きをカメラの向きへ滑らかに戻している間 true。</summary>
    private bool _isReturningToCameraYaw;

    /// <summary>入力を止めている間に体を寄せる速さ (m/s)。</summary>
    private const float LOCKED_MOVE_SPEED = 2.5f;

    /// <summary>入力を止めている間と、戻した直後に体を回す速さ (度/秒)。</summary>
    private const float LOCKED_TURN_SPEED = 540f;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>現在の水平移動速度 (m/s)。アニメーションのブレンドなどに使う。</summary>
    public float CurrentSpeed => _currentSpeed;

    /// <summary>接地しているとき true。</summary>
    public bool IsGrounded => _characterController.isGrounded;

    /// <summary>
    /// 体から見た水平移動の向きと速さ。その向きの最高速を 1 とした割合で返す
    /// (x: 右が +、左が -。y: 前が +、後ろが -)。前後左右の移動アニメーションのブレンドに使う。
    /// チャージ中は遅くした最高速を 1 にするので、遅く歩いていても構え歩きのアニメーションが半端に混ざらない。
    /// </summary>
    public Vector2 LocalMoveRatio
    {
        get
        {
            if (_data == null)
            {
                return Vector2.zero;
            }

            float scale = GetSpeedScale();
            Vector3 local = transform.InverseTransformDirection(_horizontalVelocity);
            float frontBackSpeed = (local.z >= 0f ? _data.ForwardSpeed : _data.BackwardSpeed) * scale;
            float strafeSpeed = _data.StrafeSpeed * scale;
            float x = strafeSpeed > 0f ? local.x / strafeSpeed : 0f;
            float y = frontBackSpeed > 0f ? local.z / frontBackSpeed : 0f;

            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }
    }

    /// <summary>カメラで見上げている角度 (度)。水平より下を向いているときは 0。投げる角度に足すのに使う。</summary>
    public float LookUpDegrees
    {
        get
        {
            if (_cameraTransform == null)
            {
                return 0f;
            }

            return Mathf.Max(0f, Mathf.Asin(Mathf.Clamp(_cameraTransform.forward.y, -1f, 1f)) * Mathf.Rad2Deg);
        }
    }

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _inputReceiver = GetComponent<PlayerInputReceiver>();

        if (_thrower == null)
        {
            _thrower = GetComponent<PlayerThrower>();
        }

        if (_data == null)
        {
            Debug.LogError($"[{nameof(PlayerController)}] PlayerData が未設定のため動作できない。", this);
            enabled = false;
            return;
        }

        ApplyStepOffset();
    }

    private void Update()
    {
        if (_isMovementLocked)
        {
            UpdateLockedMovement();
            return;
        }

        Vector3 moveDirection = CalculateMoveDirection(_inputReceiver.Move);

        UpdateHorizontalVelocity(moveDirection * GetDirectionalSpeed(_inputReceiver.Move) * GetSpeedScale());

        Vector3 velocity = _horizontalVelocity;
        _currentSpeed = velocity.magnitude;

        FaceCameraYaw(moveDirection);
        ApplyGravity();
        TryJump();

        velocity.y = _verticalVelocity;
        _characterController.Move(velocity * Time.deltaTime);

        SnapToGround();
        _wasGrounded = _characterController.isGrounded;
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>
    /// 入力での移動・ジャンプ・振り向きを止め、体を position に寄せながら forward に向ける。重力はそのまま働く。
    /// UnlockMovement を呼ぶまで続く。
    /// </summary>
    public void LockMovement(Vector3 position, Vector3 forward)
    {
        Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up);

        _isMovementLocked = true;
        _isReturningToCameraYaw = false;
        _lockedPosition = position;
        _lockedForward = flatForward.sqrMagnitude > INPUT_THRESHOLD_SQR ? flatForward.normalized : transform.forward;
        _horizontalVelocity = Vector3.zero;
        _currentSpeed = 0f;
    }

    /// <summary>入力での移動に戻す。体の向きは、カメラの向きまで滑らかに回して戻す。</summary>
    public void UnlockMovement()
    {
        if (!_isMovementLocked)
        {
            return;
        }

        _isMovementLocked = false;
        _isReturningToCameraYaw = true;
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>入力を止めている間の移動。決められた位置と向きへ寄せ、重力と接地だけを普段どおりに処理する。</summary>
    private void UpdateLockedMovement()
    {
        // 止めている間に押されたジャンプが、戻した瞬間に出ないように消しておく。
        _inputReceiver.ConsumeJumpRequest();

        Vector3 toTarget = Vector3.ProjectOnPlane(_lockedPosition - transform.position, Vector3.up);
        Vector3 step = Vector3.ClampMagnitude(toTarget, LOCKED_MOVE_SPEED * Time.deltaTime);

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            Quaternion.LookRotation(_lockedForward, Vector3.up),
            LOCKED_TURN_SPEED * Time.deltaTime);

        ApplyGravity();

        step.y = _verticalVelocity * Time.deltaTime;
        _characterController.Move(step);

        SnapToGround();
        _wasGrounded = _characterController.isGrounded;
    }

    /// <summary>
    /// カメラの前方を水平面に投影して返す。
    /// カメラ未設定や真上／真下向きで方向が決まらない場合は false。
    /// </summary>
    private bool TryGetCameraForward(out Vector3 forward)
    {
        forward = Vector3.zero;

        if (_cameraTransform == null)
        {
            return false;
        }

        Vector3 flattened = Vector3.ProjectOnPlane(_cameraTransform.forward, Vector3.up);

        // 真下／真上を向いたカメラでは forward が潰れるため、up 側を前方として代用する。
        if (flattened.sqrMagnitude < INPUT_THRESHOLD_SQR)
        {
            flattened = Vector3.ProjectOnPlane(_cameraTransform.up, Vector3.up);
        }

        if (flattened.sqrMagnitude < INPUT_THRESHOLD_SQR)
        {
            return false;
        }

        forward = flattened.normalized;
        return true;
    }

    private Vector3 CalculateMoveDirection(Vector2 input)
    {
        if (input.sqrMagnitude < INPUT_THRESHOLD_SQR)
        {
            return Vector3.zero;
        }

        if (!TryGetCameraForward(out Vector3 forward))
        {
            return new Vector3(input.x, 0f, input.y).normalized;
        }

        Vector3 right = Vector3.Cross(Vector3.up, forward);

        return (forward * input.y + right * input.x).normalized;
    }

    /// <summary>
    /// カメラの向きに正面を合わせる。投擲方向は transform.forward から決まるため、
    /// ここを即座に追従させることで「見ている奥に投げる」が保証される。
    /// </summary>
    private void FaceCameraYaw(Vector3 moveDirection)
    {
        if (!TryGetCameraForward(out Vector3 forward))
        {
            // カメラが無い環境では、従来どおり移動方向を向く。
            RotateTowards(moveDirection);
            return;
        }

        Quaternion cameraRotation = Quaternion.LookRotation(forward, Vector3.up);

        // 設置モーションの直後だけは、体が一瞬で回って見えないように滑らかに戻す。
        if (_isReturningToCameraYaw)
        {
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, cameraRotation, LOCKED_TURN_SPEED * Time.deltaTime);
            _isReturningToCameraYaw = Quaternion.Angle(transform.rotation, cameraRotation) > 0.5f;
            return;
        }

        // 補間を挟まないのは、振り向き中に投げたときだけ狙いがズレるのを避けるため。
        // カメラ側が既に減衰を持っているので、見た目はこれで十分滑らかになる。
        transform.rotation = cameraRotation;
    }

    /// <summary>
    /// 入力の向き (前・後ろ・横) に応じた速さを返す。
    /// 斜めの入力は、前(後ろ)と横の速さを楕円でつなぎ、向きを少し変えただけで速さが跳ねないようにする。
    /// 体は常にカメラの方を向いているので、入力の上下がそのまま前後、左右が横になる。
    /// </summary>
    private float GetDirectionalSpeed(Vector2 input)
    {
        if (input.sqrMagnitude < INPUT_THRESHOLD_SQR)
        {
            return 0f;
        }

        Vector2 direction = input.normalized;
        float frontBackSpeed = direction.y >= 0f ? _data.ForwardSpeed : _data.BackwardSpeed;
        float strafeSpeed = _data.StrafeSpeed;

        // どちらかが 0 だと楕円が作れないので、その向きの成分だけで決める。
        if (frontBackSpeed <= 0f || strafeSpeed <= 0f)
        {
            return Mathf.Abs(direction.y) >= Mathf.Abs(direction.x) ? frontBackSpeed : strafeSpeed;
        }

        // 半径が (横の速さ, 前後の速さ) の楕円の上で、入力の向きに伸ばした点までの長さ。
        float x = direction.x / strafeSpeed;
        float y = direction.y / frontBackSpeed;

        return 1f / Mathf.Sqrt(x * x + y * y);
    }

    /// <summary>
    /// 今の移動の速さの倍率。グレネードをチャージしている間だけ PlayerData の倍率で遅くし、それ以外は 1。
    /// Fixed モード (押した瞬間に投げる) はチャージが無いので遅くならない。
    /// </summary>
    private float GetSpeedScale()
    {
        bool isCharging = _thrower != null && _thrower.enabled && _thrower.IsCharging;
        return isCharging ? _data.ChargeMoveSpeedScale : 1f;
    }

    /// <summary>
    /// 水平方向の速度を目標の速度へ近づける。入力があるときは加速、無いときは減速の値で近づける。
    /// 値が 0 のときは今までどおり即座に目標の速度にする。
    /// </summary>
    private void UpdateHorizontalVelocity(Vector3 targetVelocity)
    {
        bool isAccelerating = targetVelocity.sqrMagnitude > 0f;
        float rate = isAccelerating ? _data.Acceleration : _data.Deceleration;

        if (rate <= 0f)
        {
            _horizontalVelocity = targetVelocity;
            return;
        }

        _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, rate * Time.deltaTime);
    }

    private void RotateTowards(Vector3 direction)
    {
        if (direction.sqrMagnitude < INPUT_THRESHOLD_SQR || _data.TurnSpeedDegrees <= 0f)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            _data.TurnSpeedDegrees * Time.deltaTime);
    }

    private void ApplyGravity()
    {
        // 接地中も下向きに押し付けないと、坂や段差で isGrounded が点滅して落下が始まる。
        if (_characterController.isGrounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = GROUND_STICK_VELOCITY;
            return;
        }

        _verticalVelocity += _data.Gravity * Time.deltaTime;
    }

    /// <summary>
    /// ジャンプせずに乗り越えられる段差の高さを CharacterController に入れる。
    /// Step Offset は体の高さより大きくできない (Unity が警告を出して効かなくなる) ので、そこで止める。
    /// </summary>
    private void ApplyStepOffset()
    {
        float maxStepOffset = _characterController.height;
        _characterController.stepOffset = Mathf.Clamp(_data.StepOffset, 0f, maxStepOffset);
    }

    /// <summary>
    /// 階段や坂を下りるとき、段の縁で一瞬宙に浮いて落ちるのを防ぐ。
    /// 前のフレームまで接地していて、ジャンプでもないのに浮いたら、真下の近い地面まで体を下ろす。
    /// 地面が遠ければ (崖から落ちたときなど) 何もしないので、普通に落ちる。
    /// </summary>
    private void SnapToGround()
    {
        float snapDistance = _data.GroundSnapDistance;

        if (!_wasGrounded || _characterController.isGrounded || _verticalVelocity > 0f || snapDistance <= 0f)
        {
            return;
        }

        Bounds bounds = _characterController.bounds;
        float radius = _characterController.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);

        // 体の一番下の球の中心から、少し細い球を真下へ飛ばす。体の中から始まるので自分の当たり判定には当たらない。
        float castRadius = radius * GROUND_SNAP_RADIUS_RATIO;
        Vector3 origin = bounds.center + Vector3.down * (bounds.extents.y - radius);
        float castDistance = snapDistance + (radius - castRadius) + _characterController.skinWidth;

        if (!Physics.SphereCast(origin, castRadius, Vector3.down, out RaycastHit hit, castDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        // 登れない急な面には吸い付かない。
        if (Vector3.Angle(hit.normal, Vector3.up) > _characterController.slopeLimit)
        {
            return;
        }

        float dropDistance = hit.distance - (radius - castRadius);

        if (dropDistance > 0f)
        {
            _characterController.Move(Vector3.down * (dropDistance + _characterController.skinWidth));
        }
    }

    private void TryJump()
    {
        // 空中で押した分を残すと着地した瞬間に勝手に跳ぶため、接地していなくても毎フレーム消す。
        // 接地中しか跳べないので、二段ジャンプにはならない。
        if (!_inputReceiver.ConsumeJumpRequest() || !_characterController.isGrounded)
        {
            return;
        }

        // 高さ h まで上がる初速は v = √(2|g|h)。重力が負の値なので符号を反転して使う。
        _verticalVelocity = Mathf.Sqrt(Mathf.Max(0f, -2f * _data.Gravity * _data.JumpHeight));
    }
}
