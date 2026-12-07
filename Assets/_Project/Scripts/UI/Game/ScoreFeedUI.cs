using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// ゲーム中に点が入るたびに、画面の左上に「ENEMY DOWN +300」のような通知を出す。
/// 通知の上には今のスコア（敵とサブターゲットの点の合計）を出し、点が入ると数字が増えていく。
/// 新しい通知は一番上に出て、古いものは下へ押し出される。決まった数を超えるか、決まった秒数がたつと消える。
/// </summary>
/// <remarks>
/// 見た目はシーンにある見本（_template）を複製して作る。見本は Bomb/UI/Score Feed のメニューで作る。
/// 点数はリザルトと同じ ResultScreenData から読むので、点数を変えるときは SO_ResultScreenData だけ直せばよい。
/// ポーズ中（Time.timeScale = 0）は通知も止まる。
/// 残り時間ボーナスとクリアボーナスは脱出したときに決まるので、ここのスコアには入らない。
/// </remarks>
public class ScoreFeedUI : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("件数・秒数・色などの調整値")]
    private ScoreFeedData _data;

    [SerializeField, Tooltip("点数を読むリザルトの設定。リザルトの点数とそろえるため")]
    private ResultScreenData _scoreData;

    [SerializeField, Tooltip("通知を並べる親。左上の角が基準")]
    private RectTransform _container;

    [SerializeField, Tooltip("複製して使う通知の見本。ふだんは非表示にしておく")]
    private ScoreFeedItem _template;

    [SerializeField, Tooltip("今のスコアの数字")]
    private TMP_Text _scoreText;

    // ==========================================
    // Private Fields
    // ==========================================

    /// <summary>出ている通知。0 番が一番新しい（一番上）。</summary>
    private readonly List<Entry> _entries = new List<Entry>();

    /// <summary>押し出されて消えている途中の通知。並びには数えない。</summary>
    private readonly List<Entry> _leavingEntries = new List<Entry>();

    /// <summary>今のスコア（本当の値）。</summary>
    private int _score;

    /// <summary>画面に出しているスコア。_score に向かって増えていく。</summary>
    private float _shownScore;

    /// <summary>数字を増やし始めたときに出していた値。</summary>
    private float _countFromScore;

    /// <summary>数字を増やし始めてからの秒数。</summary>
    private float _countAge;

    /// <summary>数字がふくらみ始めてからの秒数。</summary>
    private float _pulseAge = float.MaxValue;

    /// <summary>1 件分の通知の状態。</summary>
    private class Entry
    {
        public ScoreFeedItem Item;
        public float Age;
        public float FadeAge;
        public float FadeSeconds;
        public bool IsLeaving;
        public bool IsPop;
        public float TargetY;
        public float CurrentY;
    }

    // ==========================================
    // Properties
    // ==========================================

    /// <summary>今のスコア（敵とサブターゲットの点の合計）。</summary>
    public int Score => _score;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        if (_template != null)
        {
            _template.gameObject.SetActive(false);
        }

        UpdateScoreText();
    }

    private void OnEnable()
    {
        ScoreEvents.OnScored += HandleScored;
    }

    private void OnDisable()
    {
        ScoreEvents.OnScored -= HandleScored;
    }

    private void Update()
    {
        if (_data == null)
        {
            return;
        }

        float deltaTime = Time.deltaTime;

        UpdateEntries(deltaTime);
        UpdateLeavingEntries(deltaTime);
        UpdateScore(deltaTime);
    }

    // ==========================================
    // Public Methods
    // ==========================================

    /// <summary>通知を 1 件出す。ScoreEvents を通さずに出したいときにも使える。</summary>
    public void Show(ScoreKind kind)
    {
        if (_data == null || _template == null || _container == null)
        {
            Debug.LogWarning($"[{nameof(ScoreFeedUI)}] Data / Template / Container のどれかが空。Bomb/UI/Score Feed を実行し直す。", this);
            return;
        }

        bool isSubTarget = kind == ScoreKind.SubTarget;
        string label = isSubTarget ? _data.SubTargetLabel : _data.EnemyLabel;
        Color color = isSubTarget ? _data.SubTargetColor : _data.EnemyColor;
        int points = GetPoints(kind);
        AddScore(points);

        ScoreFeedItem item = Instantiate(_template, _container);
        item.gameObject.SetActive(true);
        item.name = "ScoreFeedItem_" + kind;
        item.Setup(label, "+" + points.ToString("N0"), color);

        Entry entry = new Entry
        {
            Item = item,
            IsPop = isSubTarget,
        };

        _entries.Insert(0, entry);
        PushOutOverflow();
        RecalculateTargets();

        // 新しい通知は一番上の位置から始める（下からせり上がらないように）
        entry.CurrentY = entry.TargetY;
        ApplyLayout(entry, 0f);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    private void HandleScored(ScoreKind kind)
    {
        Show(kind);
    }

    /// <summary>スコアを足して、数字が増える動きを始める。</summary>
    private void AddScore(int points)
    {
        _score += points;
        _countFromScore = _shownScore;
        _countAge = 0f;
        _pulseAge = 0f;
    }

    /// <summary>出しているスコアを本当の値に近づけ、ふくらみを戻す。</summary>
    private void UpdateScore(float deltaTime)
    {
        if (_scoreText == null)
        {
            return;
        }

        if (_shownScore < _score)
        {
            _countAge += deltaTime;
            float t = Mathf.Clamp01(_countAge / _data.ScoreCountUpSeconds);
            float eased = 1f - (1f - t) * (1f - t);
            _shownScore = Mathf.Lerp(_countFromScore, _score, eased);

            if (t >= 1f)
            {
                _shownScore = _score;
            }

            UpdateScoreText();
        }

        _pulseAge += deltaTime;
        float pulse = Mathf.Clamp01(_pulseAge / _data.ScorePulseSeconds);
        float scale = Mathf.Lerp(_data.ScorePulseScale, 1f, 1f - (1f - pulse) * (1f - pulse));
        _scoreText.rectTransform.localScale = new Vector3(scale, scale, 1f);
    }

    private void UpdateScoreText()
    {
        if (_scoreText != null)
        {
            _scoreText.text = Mathf.RoundToInt(_shownScore).ToString("N0");
        }
    }

    /// <summary>リザルトと同じ点数を返す。設定が無ければ予備の値。</summary>
    private int GetPoints(ScoreKind kind)
    {
        if (kind == ScoreKind.SubTarget)
        {
            return _scoreData != null ? _scoreData.PointsPerSubTarget : _data.FallbackSubTargetPoints;
        }

        return _scoreData != null ? _scoreData.PointsPerEnemy : _data.FallbackEnemyPoints;
    }

    /// <summary>決まった数を超えた分を、古いもの（下）から押し出す。</summary>
    private void PushOutOverflow()
    {
        while (_entries.Count > _data.MaxCount)
        {
            int lastIndex = _entries.Count - 1;
            Entry oldest = _entries[lastIndex];
            _entries.RemoveAt(lastIndex);
            StartLeaving(oldest, _data.PushOutSeconds);
        }
    }

    /// <summary>並び順から、それぞれの通知がいるべき高さを決める。</summary>
    private void RecalculateTargets()
    {
        float y = 0f;

        foreach (Entry entry in _entries)
        {
            entry.TargetY = y;
            y -= entry.Item.Height + _data.Spacing;
        }
    }

    private void UpdateEntries(float deltaTime)
    {
        bool isRemoved = false;

        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            entry.Age += deltaTime;

            if (entry.Age >= _data.LifeSeconds)
            {
                _entries.RemoveAt(i);
                StartLeaving(entry, _data.FadeOutSeconds);
                isRemoved = true;
                continue;
            }

            ApplyLayout(entry, deltaTime);
        }

        if (isRemoved)
        {
            RecalculateTargets();
        }
    }

    private void UpdateLeavingEntries(float deltaTime)
    {
        for (int i = _leavingEntries.Count - 1; i >= 0; i--)
        {
            Entry entry = _leavingEntries[i];
            entry.Age += deltaTime;
            entry.FadeAge += deltaTime;

            if (entry.FadeAge >= entry.FadeSeconds)
            {
                _leavingEntries.RemoveAt(i);
                Destroy(entry.Item.gameObject);
                continue;
            }

            ApplyLayout(entry, deltaTime);
        }
    }

    /// <summary>並びから外して、フェードしながら消す。</summary>
    private void StartLeaving(Entry entry, float fadeSeconds)
    {
        entry.IsLeaving = true;
        entry.FadeAge = 0f;
        entry.FadeSeconds = fadeSeconds;
        _leavingEntries.Add(entry);
    }

    /// <summary>位置・透明度・大きさを今の状態に合わせる。</summary>
    private void ApplyLayout(Entry entry, float deltaTime)
    {
        // 押し出されたときに、すっと下へずれる
        float blend = 1f - Mathf.Exp(-_data.MoveSharpness * deltaTime);
        entry.CurrentY = Mathf.Lerp(entry.CurrentY, entry.TargetY, blend);

        // 左からすべり込む
        float slide = Mathf.Clamp01(entry.Age / _data.SlideInSeconds);
        float easedSlide = 1f - (1f - slide) * (1f - slide);
        float x = -_data.SlideInDistance * (1f - easedSlide);

        entry.Item.Rect.anchoredPosition = new Vector2(x, entry.CurrentY);

        float alpha = easedSlide;

        if (entry.IsLeaving)
        {
            alpha *= 1f - Mathf.Clamp01(entry.FadeAge / entry.FadeSeconds);
        }

        entry.Item.Group.alpha = alpha;

        float scale = 1f;

        if (entry.IsPop)
        {
            float pop = Mathf.Clamp01(entry.Age / _data.SubTargetPopSeconds);
            scale = Mathf.Lerp(_data.SubTargetPopScale, 1f, 1f - (1f - pop) * (1f - pop));
        }

        entry.Item.Rect.localScale = new Vector3(scale, scale, 1f);
    }
}
