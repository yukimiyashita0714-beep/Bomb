using UnityEngine;

/// <summary>
/// 罠がある場所の床に置く目印 (スイッチの板・黄黒のしま模様の線) の光り方を切り替える。
/// 罠の本体 (<see cref="LockdownZone"/> / <see cref="EmergencyBulkhead"/>) が、状態が変わるたびに <see cref="SetState"/> を呼ぶ。
/// 色はマテリアルを複製せずに MaterialPropertyBlock で変えるので、同じマテリアルを使う目印がいくつあっても軽い。
/// </summary>
public class TrapFloorMarker : MonoBehaviour
{
    /// <summary>目印の状態。</summary>
    public enum State
    {
        /// <summary>爆弾を置く前。ぼんやり光る。</summary>
        Idle,

        /// <summary>作動待ち。点滅する。</summary>
        Armed,

        /// <summary>作動中。強く光る。</summary>
        Fired,

        /// <summary>終わったあと。光らない。</summary>
        Off,
    }

    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("色と光り方の調整値")]
    private TrapFloorMarkerData _data;

    [SerializeField, Tooltip("光らせる目印の見た目。空なら子から全部探す")]
    private Renderer[] _renderers;

    // ==========================================
    // Private Fields
    // ==========================================

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock _propertyBlock;
    private State _state = State.Idle;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        EnsureInitialized();

        // 罠の本体の Awake が先に状態を決めていることがあるので、今の状態をそのまま見た目に反映する。
        SetState(_state);
    }

    private void Update()
    {
        if (_state != State.Armed || _data == null)
        {
            return;
        }

        float blink = Mathf.PingPong(Time.time * _data.ArmedBlinkPerSecond * 2f, 1f);
        Apply(_data.ArmedColor, _data.GetArmedIntensity(blink));
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>目印の状態を変える。</summary>
    public void SetState(State state)
    {
        _state = state;

        if (_data == null)
        {
            return;
        }

        switch (state)
        {
            case State.Idle:
                Apply(_data.IdleColor, _data.IdleIntensity);
                break;

            case State.Armed:
                Apply(_data.ArmedColor, _data.GetArmedIntensity(1f));
                break;

            case State.Fired:
                Apply(_data.FiredColor, _data.FiredIntensity);
                break;

            case State.Off:
                Apply(_data.OffColor, 0f);
                break;
        }
    }

    /// <summary>
    /// しま模様の繰り返し回数を、目印の長さに合わせて決める (しまが伸びて見えないように)。
    /// </summary>
    /// <param name="target">繰り返しを変える見た目。</param>
    /// <param name="tiling">横・縦の繰り返し回数。</param>
    public void SetTiling(Renderer target, Vector2 tiling)
    {
        if (target == null)
        {
            return;
        }

        EnsureInitialized();
        target.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetVector("_BaseMap_ST", new Vector4(tiling.x, tiling.y, 0f, 0f));
        target.SetPropertyBlock(_propertyBlock);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>罠の本体から、自分の Awake より先に呼ばれても動くように準備する。</summary>
    private void EnsureInitialized()
    {
        if (_propertyBlock == null)
        {
            _propertyBlock = new MaterialPropertyBlock();
        }

        if (_renderers == null || _renderers.Length == 0)
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
        }
    }

    private void Apply(Color color, float intensity)
    {
        EnsureInitialized();

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] == null)
            {
                continue;
            }

            _renderers[i].GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(EmissionColorId, color * intensity);
            _renderers[i].SetPropertyBlock(_propertyBlock);
        }
    }
}
