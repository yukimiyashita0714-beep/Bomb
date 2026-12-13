using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// チュートリアルの逃げるフェーズを組むエディタ拡張。
/// ・P_Map_Tutorial の AfterEnemies (爆弾を付けたら出てくる敵) に EnemyChaser を付けて、メインの近くに置き直す (歩いて追いかけてきて、近くで撃つ)
/// ・爆弾を付けたときに、カメラが爆弾から EXIT まで飛んで戻ってくる演出を作る
///   (Anim_ShipScene_Exit を複製して道筋だけチュートリアル用に直した Anim_TutorialScene_Exit と、AC_CameraDirector の TutorialScene_Exit ステート)
/// ・Sc_tutorial の CameraDirector を TutorialScene にして、設置したときのカメラ演出をオンにする
/// 警告音は、メインに付けたときに MainTarget が Alarm を鳴らすので、ここでは何もしない。
/// 何度押しても同じ結果になる。カメラの道筋を手で直した後にもう一度押すと、道筋は作り直されることに注意。
/// </summary>
public static class TutorialEscapeSetupMenu
{
    // ==========================================
    // Serialize Fields
    // ==========================================


    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/Tutorial/Setup Escape Phase";
    private const string DIALOG_TITLE = "Tutorial Escape Phase";

    private const string MAP_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Tutorial.prefab";
    private const string SCENE_PATH = "Assets/_Project/Scenes/Sc_tutorial.unity";

    private const string CONTROLLER_PATH = "Assets/_Project/Animations/Camera/AC_CameraDirector.controller";
    private const string SOURCE_CLIP_PATH = "Assets/_Project/Animations/Camera/ShipScene/Anim_ShipScene_Exit.anim";
    private const string CLIP_FOLDER = "Assets/_Project/Animations/Camera/TutorialScene";
    private const string CLIP_PATH = CLIP_FOLDER + "/Anim_TutorialScene_Exit.anim";

    private const string SOURCE_EXIT_STATE_NAME = "ShipScene_Exit";
    private const string SOURCE_LOOK_STATE_NAME = "ShipScene_LookMainTarget";
    private const string TUTORIAL_EXIT_STATE_NAME = "TutorialScene_Exit";
    private const string STAGE_PARAMETER_NAME = "Stage";
    private const int SOURCE_STAGE = 1;
    private const int TUTORIAL_STAGE = 2;

    /// <summary>時間を元に戻す (ChangeTimeScale(1)) イベントの時刻。演出の終わり (5秒) ちょうどだと、遷移が先に起きて呼ばれず、ゲームが止まったままになるので少し前にする。</summary>
    private const float RESUME_EVENT_TIME = 4.95f;

    private const string EXIT_CAMERA_PATH = "ExitCinemachineCamera";
    private const string AFTER_ENEMIES_NAME = "AfterEnemies";

    /// <summary>爆弾を付けたら出てくる敵の位置。メイン (40, 125) の奥の壁 (z 139.8) の手前、左右に1体ずつ。y は今の高さのまま。</summary>
    private static readonly Vector2[] ChaserPositionsXZ = { new Vector2(36f, 137f), new Vector2(44f, 137f) };

    /// <summary>
    /// カメラの道筋 (秒, 位置, 向き)。マップは原点に置いてあるので、位置はそのままワールドの座標。
    /// メインの部屋 → 一直線の通路 → スタートの部屋 (EXIT) を映して、同じ道を戻る。向き 180 度は EXIT の方 (z が小さい方) を見る。
    /// </summary>
    private static readonly (float Time, Vector3 Position, Vector3 Euler)[] CameraKeys =
    {
        (0f, new Vector3(40f, 8f, 116f), new Vector3(20f, 180f, 0f)),
        (0.8f, new Vector3(40f, 3.5f, 96f), new Vector3(5f, 180f, 0f)),
        (2f, new Vector3(40f, 5f, 20f), new Vector3(25f, 180f, 0f)),
        (3.0833333f, new Vector3(40f, 4.5f, 17f), new Vector3(25f, 180f, 0f)),
        (3.9666667f, new Vector3(40f, 3.5f, 60f), new Vector3(5f, 180f, 0f)),
        (5f, new Vector3(40f, 8f, 116f), new Vector3(20f, 180f, 0f)),
    };

    // ==========================================
    // Unity Messages
    // ==========================================

    // ==========================================
    // Public Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    public static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        StringBuilder report = new StringBuilder();

        SetupChasers(report);
        AnimationClip clip = CreateCameraClip(report);

        if (clip != null)
        {
            SetupController(clip, report);
        }

        SetupScene(report);

        AssetDatabase.SaveAssets();
        Debug.Log($"[{nameof(TutorialEscapeSetupMenu)}]\n{report}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), "OK");
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>AfterEnemies の敵に EnemyChaser を付けて、メインの近くに置き直す。</summary>
    private static void SetupChasers(StringBuilder report)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(MAP_PREFAB_PATH);

        try
        {
            Transform group = FindDeep(root.transform, AFTER_ENEMIES_NAME);

            if (group == null)
            {
                report.AppendLine($"{AFTER_ENEMIES_NAME} が見つからないので、追いかける敵は作っていません。");
                return;
            }

            int index = 0;

            foreach (Transform enemy in group)
            {
                if (enemy.GetComponent<EnemyHealth>() == null)
                {
                    continue;
                }

                if (enemy.GetComponent<EnemyChaser>() == null)
                {
                    enemy.gameObject.AddComponent<EnemyChaser>();
                }

                if (index < ChaserPositionsXZ.Length)
                {
                    Vector2 xz = ChaserPositionsXZ[index];
                    enemy.position = new Vector3(xz.x, enemy.position.y, xz.y);
                    enemy.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                }

                index++;
            }

            PrefabUtility.SaveAsPrefabAsset(root, MAP_PREFAB_PATH);
            report.AppendLine($"追いかける敵: {index} 体 (AfterEnemies) に EnemyChaser を付けて、メインの奥の壁の前に置きました。");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>Anim_ShipScene_Exit を複製して、ExitCinemachineCamera の道筋だけチュートリアル用に直す。</summary>
    private static AnimationClip CreateCameraClip(StringBuilder report)
    {
        if (!AssetDatabase.IsValidFolder(CLIP_FOLDER))
        {
            AssetDatabase.CreateFolder("Assets/_Project/Animations/Camera", "TutorialScene");
        }

        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(CLIP_PATH);

        if (clip == null)
        {
            if (!AssetDatabase.CopyAsset(SOURCE_CLIP_PATH, CLIP_PATH))
            {
                report.AppendLine($"{SOURCE_CLIP_PATH} を複製できなかったので、カメラの演出は作っていません。");
                return null;
            }

            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(CLIP_PATH);
        }

        // ExitCinemachineCamera の位置と向きの線を全部消してから、チュートリアル用の道筋を入れ直す。
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            if (binding.path == EXIT_CAMERA_PATH && binding.type == typeof(Transform))
            {
                AnimationUtility.SetEditorCurve(clip, binding, null);
            }
        }

        SetTransformCurves(clip, "m_LocalPosition", key => key.Position);
        SetTransformCurves(clip, "localEulerAnglesRaw", key => key.Euler);
        MoveResumeEvent(clip);

        EditorUtility.SetDirty(clip);
        report.AppendLine($"カメラの道筋: {CLIP_PATH} (メイン → 通路 → EXIT → 戻る, 5秒)");
        return clip;
    }

    /// <summary>ChangeTimeScale(1) のイベントを、演出が終わる少し前へ動かす。</summary>
    private static void MoveResumeEvent(AnimationClip clip)
    {
        AnimationEvent[] events = AnimationUtility.GetAnimationEvents(clip);

        foreach (AnimationEvent animationEvent in events)
        {
            if (animationEvent.functionName == "ChangeTimeScale" && animationEvent.intParameter == 1)
            {
                animationEvent.time = RESUME_EVENT_TIME;
            }
        }

        AnimationUtility.SetAnimationEvents(clip, events);
    }

    private static void SetTransformCurves(AnimationClip clip, string propertyName, System.Func<(float Time, Vector3 Position, Vector3 Euler), Vector3> selector)
    {
        string[] axes = { "x", "y", "z" };

        for (int axis = 0; axis < axes.Length; axis++)
        {
            AnimationCurve curve = new AnimationCurve();

            foreach ((float Time, Vector3 Position, Vector3 Euler) key in CameraKeys)
            {
                curve.AddKey(new Keyframe(key.Time, selector(key)[axis]));
            }

            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }

            EditorCurveBinding binding = EditorCurveBinding.FloatCurve(EXIT_CAMERA_PATH, typeof(Transform), $"{propertyName}.{axes[axis]}");
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }
    }

    /// <summary>
    /// AC_CameraDirector に TutorialScene_Exit を足す。ShipScene_Exit へ入る・出る遷移を、Stage を 2 にして複製する。
    /// 開始時の ShipScene_LookMainTarget へ入る遷移も Stage 2 用に複製して、始まりのカメラは今と同じにする。
    /// </summary>
    private static void SetupController(AnimationClip clip, StringBuilder report)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CONTROLLER_PATH);

        if (controller == null)
        {
            report.AppendLine($"{CONTROLLER_PATH} が見つからないので、カメラの演出はつないでいません。");
            return;
        }

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState shipExit = FindState(machine, SOURCE_EXIT_STATE_NAME);
        AnimatorState shipLook = FindState(machine, SOURCE_LOOK_STATE_NAME);

        if (shipExit == null)
        {
            report.AppendLine($"{SOURCE_EXIT_STATE_NAME} ステートが見つからないので、カメラの演出はつないでいません。");
            return;
        }

        AnimatorState tutorialExit = FindState(machine, TUTORIAL_EXIT_STATE_NAME);

        if (tutorialExit == null)
        {
            Vector3 position = Vector3.zero;

            foreach (ChildAnimatorState child in machine.states)
            {
                if (child.state == shipExit)
                {
                    position = child.position + new Vector3(0f, 80f, 0f);
                }
            }

            tutorialExit = machine.AddState(TUTORIAL_EXIT_STATE_NAME, position);
        }

        tutorialExit.motion = clip;
        tutorialExit.speed = shipExit.speed;
        tutorialExit.writeDefaultValues = shipExit.writeDefaultValues;

        int added = 0;

        // ShipScene_Exit へ入る遷移 (ステートから・Any State から) を複製する。
        foreach (ChildAnimatorState child in machine.states)
        {
            foreach (AnimatorStateTransition transition in child.state.transitions)
            {
                if (transition.destinationState == shipExit && !HasStageTransition(child.state.transitions, tutorialExit))
                {
                    CopyTransition(transition, child.state.AddTransition(tutorialExit));
                    added++;
                }

                if (shipLook != null && transition.destinationState == shipLook && !HasStageTransition(child.state.transitions, shipLook, TUTORIAL_STAGE))
                {
                    CopyTransition(transition, child.state.AddTransition(shipLook));
                    added++;
                }
            }
        }

        foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
        {
            if (transition.destinationState == shipExit && !HasStageTransition(machine.anyStateTransitions, tutorialExit))
            {
                CopyTransition(transition, machine.AddAnyStateTransition(tutorialExit));
                added++;
            }

            if (shipLook != null && transition.destinationState == shipLook && !HasStageTransition(machine.anyStateTransitions, shipLook, TUTORIAL_STAGE))
            {
                CopyTransition(transition, machine.AddAnyStateTransition(shipLook));
                added++;
            }
        }

        // ShipScene_Exit から出る遷移 (演出が終わってプレイヤーのカメラへ戻る) を複製する。
        if (tutorialExit.transitions.Length == 0)
        {
            foreach (AnimatorStateTransition transition in shipExit.transitions)
            {
                AnimatorStateTransition copy = transition.destinationState != null
                    ? tutorialExit.AddTransition(transition.destinationState)
                    : tutorialExit.AddExitTransition();
                CopyTransition(transition, copy);

                // 演出を最後まで流してから戻す (時間を戻すイベントを確実に通すため)。
                copy.exitTime = 1f;
                added++;
            }
        }

        EditorUtility.SetDirty(controller);
        report.AppendLine($"カメラのステート: {TUTORIAL_EXIT_STATE_NAME} (遷移を {added} 本足しました)");
    }

    /// <summary>行き先が同じで、Stage が 2 の条件を持つ遷移がもうあるか。</summary>
    private static bool HasStageTransition(AnimatorStateTransition[] transitions, AnimatorState destination, int stage = TUTORIAL_STAGE)
    {
        foreach (AnimatorStateTransition transition in transitions)
        {
            if (transition.destinationState != destination)
            {
                continue;
            }

            foreach (AnimatorCondition condition in transition.conditions)
            {
                if (condition.parameter == STAGE_PARAMETER_NAME && Mathf.Approximately(condition.threshold, stage))
                {
                    return true;
                }
            }

            // 行き先が TutorialScene_Exit なら、Stage の条件が無くても複製済みとみなす。
            if (destination.name == TUTORIAL_EXIT_STATE_NAME)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>遷移の設定を写す。Stage が 1 の条件は 2 に直す。</summary>
    private static void CopyTransition(AnimatorStateTransition source, AnimatorStateTransition target)
    {
        target.hasExitTime = source.hasExitTime;
        target.exitTime = source.exitTime;
        target.hasFixedDuration = source.hasFixedDuration;
        target.duration = source.duration;
        target.offset = source.offset;
        target.interruptionSource = source.interruptionSource;
        target.orderedInterruption = source.orderedInterruption;
        target.canTransitionToSelf = source.canTransitionToSelf;

        List<AnimatorCondition> conditions = new List<AnimatorCondition>();

        foreach (AnimatorCondition condition in source.conditions)
        {
            AnimatorCondition copy = condition;

            if (copy.parameter == STAGE_PARAMETER_NAME && Mathf.Approximately(copy.threshold, SOURCE_STAGE))
            {
                copy.threshold = TUTORIAL_STAGE;
            }

            conditions.Add(copy);
        }

        target.conditions = conditions.ToArray();
    }

    private static AnimatorState FindState(AnimatorStateMachine machine, string name)
    {
        foreach (ChildAnimatorState child in machine.states)
        {
            if (child.state.name == name)
            {
                return child.state;
            }
        }

        return null;
    }

    /// <summary>Sc_tutorial の CameraDirector を TutorialScene にして、設置したときのカメラ演出をオンにする。</summary>
    private static void SetupScene(StringBuilder report)
    {
        var scene = EditorSceneManager.GetActiveScene();

        if (scene.path != SCENE_PATH)
        {
            scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        }

        CameraDirector director = Object.FindFirstObjectByType<CameraDirector>();

        if (director == null)
        {
            report.AppendLine("Sc_tutorial に CameraDirector が無いので、カメラの設定は変えていません。");
            return;
        }

        SerializedObject serializedDirector = new SerializedObject(director);
        serializedDirector.FindProperty("_stage").enumValueIndex = TUTORIAL_STAGE;
        serializedDirector.FindProperty("_isPlantAnimationEnabled").boolValue = true;
        serializedDirector.ApplyModifiedProperties();
        report.AppendLine("Sc_tutorial: CameraDirector を TutorialScene にして、設置したときのカメラ演出をオンにしました。");

        SetupPhaseSwitcher(scene, report);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>
    /// EnemyPhaseSwitcher に BeforeEnemies / AfterEnemies を入れておく。
    /// 空のままだと、シーンを読み込んでいる途中 (Awake) では名前で探しても見つからず、
    /// AfterEnemies が最初から出たままになる (Sc_Main / Sc_Ship は入れてある)。
    /// </summary>
    private static void SetupPhaseSwitcher(UnityEngine.SceneManagement.Scene scene, StringBuilder report)
    {
        EnemyPhaseSwitcher switcher = Object.FindFirstObjectByType<EnemyPhaseSwitcher>(FindObjectsInactive.Include);

        if (switcher == null)
        {
            report.AppendLine("Sc_tutorial に EnemyPhaseSwitcher が無いので、メニュー Bomb/Enemy/Enemy Phase Switcher で付けてください。");
            return;
        }

        Transform before = EnemyPhaseSwitcher.FindRootInScene(scene, EnemyPhaseSwitcher.BEFORE_ROOT_NAME);
        Transform after = EnemyPhaseSwitcher.FindRootInScene(scene, EnemyPhaseSwitcher.AFTER_ROOT_NAME);

        SerializedObject serializedSwitcher = new SerializedObject(switcher);
        serializedSwitcher.FindProperty("_beforeRoot").objectReferenceValue = before;
        serializedSwitcher.FindProperty("_afterRoot").objectReferenceValue = after;
        serializedSwitcher.ApplyModifiedProperties();

        report.AppendLine($"EnemyPhaseSwitcher: Before={(before != null ? before.name : "なし")} / After={(after != null ? after.name : "なし")} を入れました (設置するまで AfterEnemies を隠す)。");
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name)
            {
                return child;
            }

            Transform found = FindDeep(child, name);

            if (found != null)
            {
                return found;
            }
        }

        return null;
    }
}
