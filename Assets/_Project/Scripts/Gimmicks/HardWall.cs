using System;
using System.Collections;
using Bomb.Core;
using UnityEngine;

/// <summary>
/// 罠でせり上がる・降りてくる「硬い壁」。グレネードが決まった回数 (初期値 3 回) 当たると砕ける。
/// グレネードは相手が何者かを知らずに <see cref="IDamageable"/> だけを見て当てるので、ここもそれを実装する。
/// マップの壁 (DestructibleBlock) とは別物で、1発では壊れず、壊れても復活しない。
/// 閉まっている (道をふさいでいる) 間だけ当たり判定があり、開いている間は見た目も当たり判定も消える。
/// Rigidbody を持たないので、メインターゲットの爆発に飛ばされず、代わりに爆発の合図 (BombEvent.OnExplosion) で砕ける。
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class HardWall : MonoBehaviour, IDamageable
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("壊れるまでの回数や、当たったときの見た目の調整値")]
    private HardWallData _data;

    [SerializeField, Tooltip("見た目のオブジェクト。当たったときはこれだけを揺らす (当たり判定は揺らさない)")]
    private Transform _visual;

    [SerializeField, Tooltip("砕けたときに破片を出す。空なら破片を出さずに消える")]
    private WallDebrisSpawner _debrisSpawner;

    [SerializeField, Tooltip("開いているときの位置。閉まった位置 (置いた位置) からのずれ (ローカル, m)。床下に沈めるなら下向き、天井へ上げるなら上向き")]
    private Vector3 _openOffset = new Vector3(0f, -4.2f, 0f);

    // ==========================================
    // Private Fields
    // ==========================================

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private BoxCollider _collider;
    private Renderer[] _renderers;
    private MaterialPropertyBlock _propertyBlock;
    private BombEvent _bombEvent;

    private Vector3 _closedLocalPosition;
    private Vector3 _visualLocalPosition;
    private Coroutine _moveRoutine;
    private Coroutine _hitRoutine;

    private int _hitCount;
    private bool _isClosed;
    private bool _isBroken;

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>閉まっていて (または閉まる途中で) 道をふさいでいるなら true。</summary>
    public bool IsClosed => _isClosed;

    /// <summary>砕けたなら true。砕けた壁はもう閉まらない。</summary>
    public bool IsBroken => _isBroken;

    /// <summary>閉まっている間にグレネードが当たったら、跳ね返さずにすぐ爆発させるなら true。</summary>
    public bool DetonatesGrenadesOnContact => _isClosed && !_isBroken && (_data == null || _data.DetonatesGrenadesOnContact);

    // ==========================================
    // Events
    // ==========================================

    /// <summary>砕けたときに呼ばれる。</summary>
    public event Action<HardWall> OnBroken;

    /// <summary>
    /// メインターゲットの爆発の合図から砕けるまでの時間 (秒) に足す待ち時間。
    /// 最後の爆発の演出 (FinalExplosionDirector) で爆発が遅くなるシーンだけが入れる。普段は 0。
    /// </summary>
    public float ExtraMainBlastDelaySeconds { get; set; }

    /// <summary>
    /// true なら、メインターゲットの爆発の合図で砕けない。爆発の範囲の外にある壁を残すために使う。
    /// 最後の爆発の演出 (FinalExplosionDirector) があるシーンだけが入れる。普段は false。
    /// </summary>
    public bool IgnoresMainBlast { get; set; }

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        _collider = GetComponent<BoxCollider>();
        _renderers = GetComponentsInChildren<Renderer>(true);
        _propertyBlock = new MaterialPropertyBlock();

        if (_visual == null)
        {
            _visual = transform;
        }

        // 置いた位置が「閉まった位置」。最初は開いた位置に隠しておく。
        _closedLocalPosition = transform.localPosition;
        _visualLocalPosition = _visual.localPosition;
        transform.localPosition = _closedLocalPosition + _openOffset;
        SetPresence(false);
        ApplyColor(0f);
    }

    private void OnEnable()
    {
        _bombEvent = FindFirstObjectByType<BombEvent>();

        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion += HandleMainExplosion;
        }
    }

    private void OnDisable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnExplosion -= HandleMainExplosion;
        }
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>閉める (道をふさぐ)。砕けていれば何もしない。</summary>
    /// <param name="seconds">閉まりきるまでの時間 (秒)。</param>
    public void Close(float seconds)
    {
        if (_isBroken || _isClosed)
        {
            return;
        }

        _isClosed = true;
        _hitCount = 0;
        ApplyColor(0f);

        // 動き始めから当たり判定を入れて、閉まる途中でもすり抜けられないようにする。
        SetPresence(true);
        StartMove(_closedLocalPosition, seconds, false);
    }

    /// <summary>開く (道を空ける)。砕けていれば何もしない。開ききったら見た目と当たり判定を消す。</summary>
    /// <param name="seconds">開ききるまでの時間 (秒)。</param>
    public void Open(float seconds)
    {
        if (_isBroken || !_isClosed)
        {
            return;
        }

        _isClosed = false;
        _collider.enabled = false;
        StartMove(_closedLocalPosition + _openOffset, seconds, true);
    }

    /// <summary>開いているときの位置のずれを変える。エディタで壁の大きさを変えたときに使う。</summary>
    public void SetOpenOffset(Vector3 openOffset)
    {
        _openOffset = openOffset;
    }

    /// <summary>爆風が当たったときに呼ばれる。量に関係なく、1回当たるごとに数える。</summary>
    public void TakeDamage(float amount)
    {
        if (!_isClosed || _isBroken)
        {
            return;
        }

        _hitCount++;

        if (_hitCount >= GetHitsToBreak())
        {
            Break();
            return;
        }

        if (_hitRoutine != null)
        {
            StopCoroutine(_hitRoutine);
        }

        _hitRoutine = StartCoroutine(HitFeedbackRoutine());
    }

    /// <summary>今すぐ砕く。閉まっていなければ何もしない。</summary>
    public void Break()
    {
        if (_isBroken || !_isClosed)
        {
            return;
        }

        _isBroken = true;
        _isClosed = false;
        StopAllCoroutines();
        _moveRoutine = null;
        _hitRoutine = null;
        _visual.localPosition = _visualLocalPosition;
        _collider.enabled = false;

        if (_debrisSpawner != null && _debrisSpawner.CanShatter)
        {
            // 破片の出し方は WallDebrisSpawner に任せる (壁の見た目もそこで隠す)。
            _debrisSpawner.Shatter(Vector3.zero);
        }

        SetRenderersVisible(false);
        OnBroken?.Invoke(this);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private int GetHitsToBreak()
    {
        return _data != null ? _data.HitsToBreak : 3;
    }

    /// <summary>メインターゲットの爆発の合図。閉まっている壁は、爆風が届くころに砕ける。</summary>
    private void HandleMainExplosion()
    {
        if (IgnoresMainBlast || !_isClosed || _isBroken || !isActiveAndEnabled)
        {
            return;
        }

        StartCoroutine(BreakAfterRoutine((_data != null ? _data.MainBlastDelaySeconds : 0f) + ExtraMainBlastDelaySeconds));
    }

    private IEnumerator BreakAfterRoutine(float seconds)
    {
        // 爆発の演出中は時間が止まることがあるので、実時間で待つ。
        yield return new WaitForSecondsRealtime(seconds);
        Break();
    }

    private void StartMove(Vector3 targetLocalPosition, float seconds, bool hidesAtEnd)
    {
        if (_moveRoutine != null)
        {
            StopCoroutine(_moveRoutine);
        }

        _moveRoutine = StartCoroutine(MoveRoutine(targetLocalPosition, seconds, hidesAtEnd));
    }

    private IEnumerator MoveRoutine(Vector3 targetLocalPosition, float seconds, bool hidesAtEnd)
    {
        Vector3 startLocalPosition = transform.localPosition;
        float elapsedSeconds = 0f;

        while (elapsedSeconds < seconds)
        {
            elapsedSeconds += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedSeconds / seconds);
            float progress = _data != null ? _data.EvaluateMove(t) : t;
            transform.localPosition = Vector3.LerpUnclamped(startLocalPosition, targetLocalPosition, progress);
            yield return null;
        }

        transform.localPosition = targetLocalPosition;
        _moveRoutine = null;

        if (hidesAtEnd)
        {
            SetPresence(false);
        }
    }

    /// <summary>当たるたびに、色を壊れる寸前の色へ近づけ、一瞬光らせて揺らす。</summary>
    private IEnumerator HitFeedbackRoutine()
    {
        float damageRatio = _hitCount / (float)GetHitsToBreak();
        float flashSeconds = _data != null ? _data.HitFlashSeconds : 0.25f;
        float shakeSeconds = _data != null ? _data.HitShakeSeconds : 0.2f;
        float shakeDistance = _data != null ? _data.HitShakeDistance : 0.08f;
        float duration = Mathf.Max(flashSeconds, shakeSeconds);
        float elapsedSeconds = 0f;

        while (elapsedSeconds < duration)
        {
            elapsedSeconds += Time.deltaTime;

            float flash = 1f - Mathf.Clamp01(elapsedSeconds / flashSeconds);
            ApplyColor(damageRatio, flash);

            float shake = 1f - Mathf.Clamp01(elapsedSeconds / shakeSeconds);
            _visual.localPosition = _visualLocalPosition + UnityEngine.Random.insideUnitSphere * (shakeDistance * shake);
            yield return null;
        }

        _visual.localPosition = _visualLocalPosition;
        ApplyColor(damageRatio);
        _hitRoutine = null;
    }

    /// <summary>傷み具合 (0〜1) と光り具合 (0〜1) を、マテリアルを複製せずに見た目へ反映する。</summary>
    private void ApplyColor(float damageRatio, float flash = 0f)
    {
        if (_data == null)
        {
            return;
        }

        Color baseColor = Color.Lerp(_data.IntactColor, _data.CrackedColor, damageRatio);
        Color emission = _data.HitFlashColor * flash;

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null)
            {
                continue;
            }

            _renderers[i].GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, baseColor);
            _propertyBlock.SetColor(EmissionColorId, emission);
            _renderers[i].SetPropertyBlock(_propertyBlock);
        }
    }

    /// <summary>見た目と当たり判定をまとめて出す・消す。</summary>
    private void SetPresence(bool isPresent)
    {
        _collider.enabled = isPresent;
        SetRenderersVisible(isPresent);
    }

    private void SetRenderersVisible(bool isVisible)
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
            {
                _renderers[i].enabled = isVisible;
            }
        }
    }
}
