using Bomb.Core;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TimerUI : MonoBehaviour
{
    // ==========================================
    // Serialize Fields
    // ==========================================

    [SerializeField, Tooltip("残り時間を読むタイマー。空ならシーンから探す")]
    private GameTimer _gameTimer;

    [SerializeField] private Animator _animator;
    [SerializeField] private BombEvent _bombEvent;

    [SerializeField, Tooltip("時間のテキスト")]
    private TextMeshProUGUI _timerText;

    [SerializeField, Tooltip("旧設定。GameTimer が無いシーンで GameTimer を作るときだけ使う")]
    private float _limitTime;

    [SerializeField, Tooltip("旧設定。GameTimer が無いシーンで GameTimer を作るときだけ使う")]
    private float _bombLimitTime;

    [SerializeField, Tooltip("旧設定。GameTimer が無いシーンで GameTimer を作るときだけ使う")]
    private float _gameOverDelay;

    [Header("Look (SF 風の HUD 用。Bomb/UI/HUD (HP & Timer) で設定される。空なら今まで通り)")]
    [SerializeField, Tooltip("オンにすると、残りが少ないときや爆弾を付けた後に数字を警告色にする")]
    private bool _useWarningColor;

    [SerializeField, Tooltip("ふだんの数字の色")]
    private Color _normalTextColor = Color.white;

    [SerializeField, Tooltip("残りが少ないときと、爆弾を付けた後の数字の色")]
    private Color _warningTextColor = new Color(1f, 0.25f, 0.3f, 1f);

    [SerializeField, Min(0f), Tooltip("残りがこの秒数以下になったら警告色にする")]
    private float _warningSeconds = 30f;

    [SerializeField, Tooltip("爆弾を付けたら色を変える線・枠・文字")]
    private Graphic[] _accentGraphics;

    [SerializeField, Tooltip("爆弾を付けた後の線・枠・文字の色")]
    private Color _bombAccentColor = new Color(1f, 0.25f, 0.3f, 1f);

    [SerializeField, Tooltip("数字の後ろに少しずらして重ねる色ずれ用の文字。数字と同じ内容にそろえる")]
    private TMP_Text[] _ghostTexts;

    // ==========================================
    // Private Fields
    // ==========================================

    private bool _isHidden;

    /// <summary>旧シーンから GameTimer に移す設定（秒）。</summary>
    public float LegacyLimitTime => _limitTime;
    public float LegacyBombLimitTime => _bombLimitTime;
    public float LegacyGameOverDelay => _gameOverDelay;

    // ==========================================
    // Unity Messages
    // ==========================================

    private void Awake()
    {
        GetTimer();
    }

    private void OnEnable()
    {
        SubscribePlant();
    }

    private void Start()
    {
        if (_bombEvent == null)
        {
            SubscribePlant();
        }
    }

    private void OnDisable()
    {
        if (_bombEvent != null)
        {
            _bombEvent.OnPlant -= HandlePlant;
        }
    }

    private void Update()
    {
        if (_gameTimer == null)
        {
            return;
        }

        if (_isHidden != _gameTimer.IsOperatingTimeMode)
        {
            SetHidden(_gameTimer.IsOperatingTimeMode);
        }

        Display();
    }

    // ==========================================
    // Public Methods
    // ==========================================

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>読むタイマーを取る。無ければ GameTimer.FindOrCreate で用意する。</summary>
    private GameTimer GetTimer()
    {
        if (_gameTimer == null)
        {
            _gameTimer = GameTimer.FindOrCreate();
        }

        return _gameTimer;
    }

    private void SubscribePlant()
    {
        if (_bombEvent == null)
        {
            _bombEvent = FindFirstObjectByType<BombEvent>();
        }

        if (_bombEvent != null)
        {
            _bombEvent.OnPlant += HandlePlant;
        }
    }

    private void HandlePlant()
    {
        if (_animator != null)
        {
            _animator.SetTrigger("Bomb");
        }
        ApplyBombAccentColor();
    }

    private void SetHidden(bool isHidden)
    {
        _isHidden = isHidden;
        if (!TryGetComponent(out CanvasGroup canvasGroup))
        {
            if (!isHidden)
            {
                return;
            }

            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        canvasGroup.alpha = isHidden ? 0f : 1f;
        canvasGroup.blocksRaycasts = !isHidden;
    }

    /// <summary>
    /// タイマーの時間の表示
    /// </summary>
    private void Display()
    {
        float remaining = _gameTimer.IsPlantBomb ? _gameTimer.EscapeRemainingSeconds : _gameTimer.PlantRemainingSeconds;
        int minutes = (int)(remaining / 60);
        int seconds = (int)(remaining % 60);

        //表示
        _timerText.text = $"{minutes:00} : {seconds:00}";

        if (_ghostTexts != null)
        {
            foreach (TMP_Text ghost in _ghostTexts)
            {
                if (ghost != null)
                {
                    ghost.text = _timerText.text;
                }
            }
        }

        if (_useWarningColor)
        {
            bool isWarning = _gameTimer.IsPlantBomb || remaining <= _warningSeconds;
            _timerText.color = isWarning ? _warningTextColor : _normalTextColor;
        }
    }

    /// <summary>爆弾を付けたら、HUD の線・枠・文字を警告の色に変える。元の透明度は残す。</summary>
    private void ApplyBombAccentColor()
    {
        if (_accentGraphics == null)
        {
            return;
        }

        foreach (Graphic graphic in _accentGraphics)
        {
            if (graphic == null)
            {
                continue;
            }

            graphic.color = new Color(_bombAccentColor.r, _bombAccentColor.g, _bombAccentColor.b, graphic.color.a);
        }
    }
}
