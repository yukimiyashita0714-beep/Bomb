using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HpUI : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField] private Animator _animator;

    [SerializeField] private Image _hpValue;

    [SerializeField] private PlayerData _data; 

    [SerializeField, Tooltip("ダメージを受け取るプレイヤー。爆風の自傷ダメージもここから届く")]
    private PlayerDamageReceiver _damageReceiver;

    [Header("Look (SF 風の HUD 用。Bomb/Setup/HUD (HP & Timer) で設定される。空なら今まで通り)")]
    [SerializeField, Tooltip("HP の数字を出すテキスト。未設定なら出さない")]
    private TMP_Text _hpValueText;

    [SerializeField, Tooltip("オンにすると、HP が少ないときにバーを危険色で点滅させる")]
    private bool _useDangerColor;

    [SerializeField, Tooltip("ふだんのバーの色")]
    private Color _normalColor = new Color(0.25f, 0.9f, 1f, 1f);

    [SerializeField, Tooltip("HP が少ないときのバーの色")]
    private Color _dangerColor = new Color(1f, 0.25f, 0.3f, 1f);

    [SerializeField, Range(0f, 1f), Tooltip("HP がこの割合以下になったら危険色にする")]
    private float _dangerRatio = 0.3f;

    // ==========================================
    // Private Fields
    // ==========================================

    private float _hp;

    private float _recoveryCooltimer;
    private float _recoveryTimer;

    private bool _isDepleted;

    /// <summary>危険色の点滅の速さ（1 秒あたりの往復回数）。</summary>
    private const float DANGER_BLINK_SPEED = 4f;

    /// <summary>点滅で一番暗くなったときの明るさ。</summary>
    private const float DANGER_BLINK_MIN = 0.45f;

    // ==========================================
    // Properties
    // ==========================================

    // ==========================================
    // Events
    // ==========================================

    /// <summary>HP が 0 になった瞬間に一度だけ送る。ゲームオーバーのきっかけに使う。</summary>
    public event Action OnHpDepleted;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void OnEnable()
    {
        if (_damageReceiver != null)
        {
            _damageReceiver.OnDamaged += Damage;
        }
    }

    private void Start()
    {
        _hp = _data.MaxHp;
    }

    private void Update()
    {
        HpRecovery();
        Display();
    }

    private void OnDisable()
    {
        if (_damageReceiver != null)
        {
            _damageReceiver.OnDamaged -= Damage;
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    public void Recovery(float value)
    {
        if (_data.MaxHp == _hp)
        {
            return;
        }

        _hp += value;

        if (_data.MaxHp <= _hp)
        {
            _hp = _data.MaxHp;
        }

        _animator.SetTrigger("Recovery");
    }

    public void Damage(float value)
    {
        _hp -= value;

        if (_hp <= 0)
        {
            _hp = 0;
        }

        if (_hp <= 0 && !_isDepleted)
        {
            _isDepleted = true;
            OnHpDepleted?.Invoke();
        }

        //再生までのクールタイムリセット
        _recoveryCooltimer = _data.HpRecoveryCooltime;

        _animator.SetTrigger("Damage");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void Display()
    {
        float ratio = _hp / _data.MaxHp;
        _hpValue.fillAmount = ratio;

        if (_hpValueText != null)
        {
            _hpValueText.text = Mathf.CeilToInt(_hp).ToString("000");
        }

        if (_useDangerColor)
        {
            _hpValue.color = GetBarColor(ratio);
        }
    }

    /// <summary>HP が少ないときは危険色で点滅させ、それ以外はふだんの色にする。</summary>
    private Color GetBarColor(float ratio)
    {
        if (ratio > _dangerRatio)
        {
            return _normalColor;
        }

        // ポーズ中も点滅が止まらないよう実時間で数える
        float blink = Mathf.Lerp(DANGER_BLINK_MIN, 1f, Mathf.PingPong(Time.unscaledTime * DANGER_BLINK_SPEED, 1f));
        return new Color(_dangerColor.r * blink, _dangerColor.g * blink, _dangerColor.b * blink, _dangerColor.a);
    }

    private void HpRecovery()
    {
        //自動回復オフなら何もしない (毎フレーム見るのでプレイ中の切り替えも反映される)
        if (!_data.IsAutoRegenEnabled)
        {
            return;
        }

        //クールタイム
        if (0 < _recoveryCooltimer)
        {
            _recoveryCooltimer -= Time.deltaTime;
            return;
        }

        //間隔
        if (0 < _recoveryTimer)
        {
            _recoveryTimer -= Time.deltaTime;
            return;
        }

        //再生までの間隔リセット
        _recoveryTimer = _data.HpRecoveryInterval;
        Recovery(_data.HpRecoveryValue);
    }

    // ==========================================
    // Debug
    // ==========================================

    [ContextMenu("Damage10")]
    private void DamageDebug()
    {
        Damage(10);
    }
}
