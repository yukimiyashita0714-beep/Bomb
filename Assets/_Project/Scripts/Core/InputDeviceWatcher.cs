using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.XInput;

namespace Bomb.Core
{
    /// <summary>
    /// 今操作している機器の種類。ボタン表記 (ButtonLabels) の切り替えに使う。
    /// </summary>
    public enum InputDeviceKind
    {
        /// <summary>キーボード／マウス。</summary>
        KeyboardMouse,

        /// <summary>Xbox コントローラー (XInput)。</summary>
        Xbox,

        /// <summary>PlayStation コントローラー (DualShock / DualSense)。</summary>
        PlayStation,

        /// <summary>上のどれでもないゲームパッド (Switch Pro など)。表記は Xbox と同じにする。</summary>
        OtherGamepad,
    }

    /// <summary>
    /// 開始時とゲームパッドの接続変更時は接続状況を見て、操作時は最後に使った機器に切り替える。
    /// コントローラーのときは Xbox / PlayStation / その他 のどれかも見分ける。
    /// シーンに置く必要はない。ゲーム開始時に自動で動き出す。
    ///
    /// 【使い方】
    ///   今どちらか知りたいとき : InputDeviceWatcher.IsGamepad (true ならコントローラー)
    ///   切り替わった瞬間を知りたいとき : InputDeviceWatcher.OnDeviceChanged += 関数; (引数 bool は IsGamepad と同じ)
    ///   機器の種類まで知りたいとき : InputDeviceWatcher.CurrentKind / OnDeviceKindChanged
    ///   ボタンの表記がほしいとき : ButtonLabels.Get(ButtonAction.Interact) (今の機器に合った文字が返る)
    ///   登録したら OnDisable などで -= で外すこと。
    /// </summary>
    public static class InputDeviceWatcher
    {
        // ==========================================
        // Serialize Fields
        // ==========================================

        // ==========================================
        // Private Fields
        // ==========================================

        /// <summary>これより小さい入力 (スティックのわずかな揺れなど) では切り替えない。</summary>
        private const float MIN_INPUT_MAGNITUDE = 0.2f;

        private static bool _isGamepad;
        private static bool _isInitialized;
        private static InputDeviceKind _currentKind;
        private static InputDeviceKind _lastGamepadKind;

        // ==========================================
        // Unity Messages
        // ==========================================

        /// <summary>前回の再生で登録したイベントを解除する。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            InputSystem.onActionChange -= HandleActionChange;
            InputSystem.onDeviceChange -= HandleDeviceChange;
            OnDeviceChanged = null;
            OnDeviceKindChanged = null;
            _isInitialized = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            if (_isInitialized)
            {
                return;
            }

            _isInitialized = true;

            Gamepad gamepad = Gamepad.current;
            _isGamepad = gamepad != null;
            _lastGamepadKind = GetKind(gamepad) ?? InputDeviceKind.Xbox;
            _currentKind = _isGamepad ? _lastGamepadKind : InputDeviceKind.KeyboardMouse;

            InputSystem.onActionChange += HandleActionChange;
            InputSystem.onDeviceChange += HandleDeviceChange;
        }

        // ==========================================
        // Properties
        // ==========================================

        /// <summary>現在の操作表示がコントローラー用なら true、キーボード／マウス用なら false。</summary>
        public static bool IsGamepad
        {
            get
            {
                Initialize();
                return _isGamepad;
            }
        }

        /// <summary>現在の操作表示に使う機器の種類。</summary>
        public static InputDeviceKind CurrentKind
        {
            get
            {
                Initialize();
                return _currentKind;
            }
        }

        /// <summary>
        /// 最後に選ばれたコントローラーの種類。キーボード操作中でも「コントローラー用の説明」を出すときに使う。
        /// </summary>
        public static InputDeviceKind LastGamepadKind
        {
            get
            {
                Initialize();
                return _lastGamepadKind;
            }
        }

        // ==========================================
        // Events
        // ==========================================

        /// <summary>操作する機器が切り替わったときに呼ばれる。引数はコントローラーなら true。</summary>
        public static event Action<bool> OnDeviceChanged;

        /// <summary>
        /// 操作する機器の種類が切り替わったときに呼ばれる。
        /// Xbox から PS への持ち替えのように、IsGamepad が変わらない切り替えでも呼ばれる。
        /// </summary>
        public static event Action<InputDeviceKind> OnDeviceKindChanged;

        // ==========================================
        // Public Methods
        // ==========================================

        /// <summary>機器から種類を判定する。キーボード／マウス／ゲームパッド以外は null。</summary>
        public static InputDeviceKind? GetKind(InputDevice device)
        {
            // NOTE: DualSense (PS5) は DualShockGamepad の派生なのでここでまとめて拾える。
            if (device is DualShockGamepad)
            {
                return InputDeviceKind.PlayStation;
            }

            if (device is XInputController)
            {
                return InputDeviceKind.Xbox;
            }

            if (device is Gamepad)
            {
                return InputDeviceKind.OtherGamepad;
            }

            if (device is Keyboard || device is Mouse)
            {
                return InputDeviceKind.KeyboardMouse;
            }

            return null;
        }

        // ==========================================
        // Private Methods
        // ==========================================

        private static void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad gamepad))
            {
                return;
            }

            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
            {
                SetCurrentKind(GetKind(gamepad).Value);
                return;
            }

            if (change != InputDeviceChange.Removed && change != InputDeviceChange.Disconnected)
            {
                return;
            }

            foreach (Gamepad remainingGamepad in Gamepad.all)
            {
                if (remainingGamepad != gamepad)
                {
                    SetCurrentKind(GetKind(remainingGamepad).Value);
                    return;
                }
            }

            SetCurrentKind(InputDeviceKind.KeyboardMouse);
        }

        /// <summary>
        /// 入力アクションが動くたびに呼ばれる。動かした部品がどの機器のものかを見て切り替える。
        /// 有効になっているアクション (移動・ジャンプ・インタラクト・カメラなど) しか届かないが、ゲーム中はそれで足りる。
        /// </summary>
        private static void HandleActionChange(object actionOrMap, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed)
            {
                return;
            }

            if (!(actionOrMap is InputAction action) || action.activeControl == null)
            {
                return;
            }

            InputControl control = action.activeControl;

            // 大きさが測れない部品は -1 が返るので、そのときは判定せずに通す。
            float magnitude = control.EvaluateMagnitude();

            if (magnitude >= 0f && magnitude < MIN_INPUT_MAGNITUDE)
            {
                return;
            }

            InputDeviceKind? kind = GetKind(control.device);

            if (kind == null)
            {
                return;
            }

            SetCurrentKind(kind.Value);
        }

        private static void SetCurrentKind(InputDeviceKind newKind)
        {
            bool isGamepad = newKind != InputDeviceKind.KeyboardMouse;

            if (isGamepad)
            {
                _lastGamepadKind = newKind;
            }

            bool isKindChanged = newKind != _currentKind;
            bool isGamepadChanged = isGamepad != _isGamepad;

            _currentKind = newKind;
            _isGamepad = isGamepad;

            if (isGamepadChanged)
            {
                OnDeviceChanged?.Invoke(_isGamepad);
            }

            if (isKindChanged)
            {
                OnDeviceKindChanged?.Invoke(_currentKind);
            }
        }
    }
}
