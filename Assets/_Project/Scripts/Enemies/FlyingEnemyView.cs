using UnityEngine;

/// <summary>
/// 飛ぶ敵の見た目。曲がるときに機体を傾け、狙っている間は銃をプレイヤーの方へ上下に向ける。
/// EnemyTurret は水平方向にしか向かないので、上から撃つときの角度はここで付ける。
/// アニメーションが骨を動かしたあとに上書きするため、LateUpdate で動かす。
/// </summary>
[RequireComponent(typeof(EnemyHealth))]
[RequireComponent(typeof(EnemyTurret))]
[DisallowMultipleComponent]
public class FlyingEnemyView : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("傾きと銃の向きの調整値")]
    private FlyingEnemyData _data;

    [SerializeField, Tooltip("傾ける見た目の親。当たり判定は傾けない")]
    private Transform _tiltPivot;

    [SerializeField, Tooltip("上下に向ける銃の骨")]
    private Transform _gunBone;

    [SerializeField, Tooltip("銃口。前 (Z) を銃身の向きに合わせておく")]
    private Transform _muzzle;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>この速さ (度/秒) で曲がると、最大まで傾く。</summary>
    private const float FULL_BANK_YAW_SPEED = 120f;

    private EnemyHealth _health;
    private EnemyTurret _turret;
    private float _previousYaw;
    private float _bank;
    private float _aimWeight;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _health = GetComponent<EnemyHealth>();
        _turret = GetComponent<EnemyTurret>();

        if (_data == null || _tiltPivot == null || _gunBone == null || _muzzle == null)
        {
            Debug.LogError($"[{nameof(FlyingEnemyView)}] Inspector の参照が足りないため動作できない。", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        _previousYaw = transform.eulerAngles.y;
        _bank = 0f;
        _aimWeight = 0f;
    }

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f)
        {
            return;
        }

        // フレームレートが変わっても同じ速さで追いつくようにする。
        float blend = 1f - Mathf.Exp(-_data.ViewSharpness * Time.deltaTime);

        UpdateBank(blend);
        UpdateGun(blend);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    private void UpdateBank(float blend)
    {
        float yaw = transform.eulerAngles.y;
        float yawSpeed = Mathf.DeltaAngle(_previousYaw, yaw) / Time.deltaTime;
        _previousYaw = yaw;

        // 倒れたあとの回転は、やられの動きに任せる。
        float ratio = _health.IsDead ? 0f : Mathf.Clamp(yawSpeed / FULL_BANK_YAW_SPEED, -1f, 1f);

        _bank = Mathf.Lerp(_bank, -ratio * _data.MaxBankDegrees, blend);
        _tiltPivot.localRotation = Quaternion.Euler(0f, 0f, _bank);
    }

    private void UpdateGun(float blend)
    {
        bool isAiming = !_health.IsDead && _turret.IsEngaged;
        _aimWeight = Mathf.Lerp(_aimWeight, isAiming ? 1f : 0f, blend);

        if (_aimWeight <= 0.001f)
        {
            return;
        }

        Vector3 toTarget = _turret.AimPoint - _gunBone.position;

        if (toTarget.sqrMagnitude <= Mathf.Epsilon)
        {
            return;
        }

        float targetPitch = Mathf.Clamp(GetPitchDegrees(toTarget.normalized), -_data.MaxGunDownDegrees, _data.MaxGunUpDegrees);
        float currentPitch = GetPitchDegrees(_muzzle.forward);

        // Unity では右軸のプラス回転で前が下を向く。
        float angle = (currentPitch - targetPitch) * _aimWeight;
        _gunBone.rotation = Quaternion.AngleAxis(angle, transform.right) * _gunBone.rotation;
    }

    /// <summary>水平を 0 度、上をプラスとした角度。</summary>
    private static float GetPitchDegrees(Vector3 direction)
    {
        return Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
    }
}
