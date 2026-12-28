using System.Collections;
using Bomb.Battle;
using Bomb.Core;
using UnityEngine;

namespace Bomb.UI
{
    public class GameUI : MonoBehaviour
    {
        private enum State
        {
            Enable,
            Disable,
        }

        // ==========================================
        // Serialize Fields
        // ==========================================

        [SerializeField] private Animator _animator;

        [SerializeField] private BombEvent _bombEvent;

        // ==========================================
        // Private Fields
        // ==========================================

        private const float SCORE_HIDE_DISTANCE = 500f;  // スコアを上に動かす距離

        private const float SCORE_HIDE_SECONDS = 1.5f;  // スコアを動かすのにかける時間(秒)

        private GameTimer _gameTimer;   // 時間切れを知らせる

        private HpUI _hpUI;             // HPが0になったことを知らせる

        private ScoreFeedUI _scoreFeedUI;  // 左上のスコア表示

        private bool _isScoreHiding;  // スコアを消し始めたら true

        // ==========================================
        // Properties
        // ==========================================

        // ==========================================
        // Events
        // ==========================================

        // ==========================================
        // Unity Messages
        // ==========================================

        private void Awake()
        {
            _gameTimer = GameTimer.FindOrCreate();
            _hpUI = FindAnyObjectByType<HpUI>();
            _scoreFeedUI = FindAnyObjectByType<ScoreFeedUI>();

            if (_animator != null)
            {
                _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            }
        }

        private void OnEnable()
        {
            if (_bombEvent != null)
            {
                _bombEvent.OnExplosion += GameUIDisplayDisable;   // 爆発
            }
            else
            {
                Debug.LogWarning("BombEventをアタッチして～");
            }

            if (_gameTimer != null)
            {
                _gameTimer.OnTimeUp += GameUIDisplayDisable;      // 時間切れ
            }

            if (_hpUI != null)
            {
                _hpUI.OnHpDepleted += GameUIDisplayDisable;       // やられた
            }
        }

        private void OnDisable()
        {
            if (_bombEvent != null)
            {
                _bombEvent.OnExplosion -= GameUIDisplayDisable;
            }

            if (_gameTimer != null)
            {
                _gameTimer.OnTimeUp -= GameUIDisplayDisable;
            }

            if (_hpUI != null)
            {
                _hpUI.OnHpDepleted -= GameUIDisplayDisable;
            }
        }

        // ==========================================
        // Public Methods
        // ==========================================

        // ==========================================
        // Private Methods
        // ==========================================

        private void GameUIDisplayDisable()
        {
            GameUIDisplay(State.Disable);
            HideScore();
        }

        /// <summary>スコアを消す動きを、一度だけ始める。</summary>
        private void HideScore()
        {
            if (_scoreFeedUI == null || _isScoreHiding)
            {
                return;
            }

            _isScoreHiding = true;
            StartCoroutine(HideScoreRoutine());
        }

        /// <summary>スコアの中身を少しずつ上に動かして、画面外へ出す。</summary>
        private IEnumerator HideScoreRoutine()
        {
            Transform root = _scoreFeedUI.transform;
            RectTransform[] children = new RectTransform[root.childCount];
            Vector2[] startPositions = new Vector2[root.childCount];

            for (int i = 0; i < children.Length; i++)
            {
                children[i] = root.GetChild(i) as RectTransform;

                if (children[i] != null)
                {
                    startPositions[i] = children[i].anchoredPosition;
                }
            }

            float elapsed = 0f;

            while (elapsed < SCORE_HIDE_SECONDS)
            {
                elapsed += Time.unscaledDeltaTime;
                float rate = Mathf.Clamp01(elapsed / SCORE_HIDE_SECONDS);
                Vector2 offset = Vector2.up * (SCORE_HIDE_DISTANCE * rate);

                for (int i = 0; i < children.Length; i++)
                {
                    if (children[i] != null)
                    {
                        children[i].anchoredPosition = startPositions[i] + offset;
                    }
                }

                yield return null;
            }
        }

        private void GameUIDisplay(State state)
        {
            // Animator がなければここで終わる
            if (_animator == null)
            {
                return;   // これより下は実行しない
            }

            switch (state)
            {
                case State.Enable:

                    _animator.SetBool("Display", true);

                    break;

                case State.Disable:

                    _animator.SetBool("Display", false);

                    break;
            }
        }
    }
}