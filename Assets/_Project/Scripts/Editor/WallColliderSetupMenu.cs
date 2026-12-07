using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 壊せる壁 (DestructibleBlock を持つ物) の子にある MeshCollider を、メッシュの範囲に合わせた BoxCollider に置き換えるエディタ拡張。
/// アセットの壁は凹型 MeshCollider で、厚みの無い面だけのメッシュも多く、速いグレネードがすり抜けることがある。
/// 箱にすると厚みができ、判定も軽くなる。
/// ・対象: 選んでいる物の子。何も選んでいなければ、開いているプレハブ (プレハブ編集画面) か、アクティブなシーン全体。
/// ・DestructibleBlock を持たない壁 (壊せない壁) には触らない。
/// ・外壁 (OuterWall レイヤーの壁) も触らない。ブロック本体か MeshCollider の付いた物が OuterWall レイヤーなら飛ばす。
///   外壁はグレネードでは壊れず、メインターゲットの爆発で飛ぶだけなので、元の形の判定のまま残す。
///   OuterWall レイヤーがプロジェクトに無ければ、何も除外しない。
/// ・メッシュが未設定の MeshCollider は置き換えず、警告を出して飛ばす。
/// ・isTrigger / sharedMaterial / enabled は元の MeshCollider から引き継ぐ。
/// Ctrl+Z 1回で全部元に戻せる。Sc_Ship の壁は P_Map_Ship の中にあるので、プレハブを開いてから実行すること。
/// </summary>
public static class WallColliderSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/Map/Asset/Destructible Wall Box Colliders";
    private const string DIALOG_TITLE = "Destructible Wall Box Colliders";
    private const string UNDO_NAME = "Replace Destructible Wall Mesh Colliders";
    private const string OUTER_WALL_LAYER_NAME = "OuterWall";

    /// <summary>
    /// 箱の一番薄い辺の長さ。面だけのメッシュは厚みが 0 になり、すり抜けの元になるので最低限の厚みを持たせる。
    /// ShipMapBuilder / MapAssetSetupMenu の破片用の箱と同じ値。
    /// </summary>
    private const float MIN_BOX_SIZE = 0.05f;

    // ==========================================
    // Private Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    private static void Setup()
    {
        List<DestructibleBlock> blocks = CollectTargetBlocks(out string targetName);

        // 同じ MeshCollider を二重に処理しないよう、先に集めてから置き換える。
        // 壁の中に別の壁が入っている場合、両方の GetComponentsInChildren に同じ物が出てくる。
        HashSet<MeshCollider> meshColliders = new HashSet<MeshCollider>();
        HashSet<MeshCollider> outerWallColliders = new HashSet<MeshCollider>();

        // レイヤーが無ければ -1 になり、どのオブジェクトとも一致しないので何も除外しない。
        int outerWallLayer = LayerMask.NameToLayer(OUTER_WALL_LAYER_NAME);
        int outerWallBlockCount = 0;

        foreach (DestructibleBlock block in blocks)
        {
            bool isOuterWallBlock = outerWallLayer >= 0 && block.gameObject.layer == outerWallLayer;

            if (isOuterWallBlock)
            {
                outerWallBlockCount++;
            }

            foreach (MeshCollider meshCollider in block.GetComponentsInChildren<MeshCollider>(true))
            {
                if (isOuterWallBlock || (outerWallLayer >= 0 && meshCollider.gameObject.layer == outerWallLayer))
                {
                    outerWallColliders.Add(meshCollider);
                    continue;
                }

                meshColliders.Add(meshCollider);
            }
        }

        // 外壁の中に壊せる壁が入っている場合、内側の壁から集めた分も外壁として扱う。
        meshColliders.ExceptWith(outerWallColliders);

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UNDO_NAME);

        int replacedCount = 0;
        int skippedCount = 0;

        foreach (MeshCollider meshCollider in meshColliders)
        {
            if (ReplaceWithBox(meshCollider))
            {
                replacedCount++;
            }
            else
            {
                skippedCount++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        string message = $"対象: {targetName}\n"
            + $"壊せる壁 {blocks.Count - outerWallBlockCount} 個の MeshCollider {replacedCount} 個を BoxCollider に置き換えた。";

        if (outerWallColliders.Count > 0)
        {
            message += $"\n外壁 ({OUTER_WALL_LAYER_NAME} レイヤー) なので飛ばした物: MeshCollider {outerWallColliders.Count} 個 (外壁のブロック {outerWallBlockCount} 個)";
        }

        if (skippedCount > 0)
        {
            message += $"\nメッシュ未設定で飛ばした物: {skippedCount} 個 (Console の警告を参照)";
        }

        if (replacedCount > 0)
        {
            message += "\n保存 (Ctrl+S) を忘れないこと。";
        }

        Debug.Log($"[{nameof(WallColliderSetupMenu)}] {message}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, message, "OK");
    }

    /// <summary>
    /// 置き換えの対象になる DestructibleBlock を集める。
    /// 選んでいる物があればその子、無ければ開いているプレハブ、それも無ければアクティブなシーン全体。
    /// </summary>
    private static List<DestructibleBlock> CollectTargetBlocks(out string targetName)
    {
        List<DestructibleBlock> blocks = new List<DestructibleBlock>();
        GameObject[] selected = Selection.gameObjects;

        if (selected.Length > 0)
        {
            foreach (GameObject root in selected)
            {
                blocks.AddRange(root.GetComponentsInChildren<DestructibleBlock>(true));
            }

            targetName = selected.Length == 1 ? selected[0].name : $"選択中の {selected.Length} 個";
            return Distinct(blocks);
        }

        PrefabStage prefabStage = PrefabStageUtility.GetCurrentPrefabStage();

        if (prefabStage != null)
        {
            blocks.AddRange(prefabStage.prefabContentsRoot.GetComponentsInChildren<DestructibleBlock>(true));
            targetName = $"プレハブ {prefabStage.prefabContentsRoot.name}";
            return blocks;
        }

        Scene scene = SceneManager.GetActiveScene();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            blocks.AddRange(root.GetComponentsInChildren<DestructibleBlock>(true));
        }

        targetName = $"シーン {scene.name}";
        return blocks;
    }

    /// <summary>親子を両方選んだときに同じ壁が二重に入るので、重複を取り除く。</summary>
    private static List<DestructibleBlock> Distinct(List<DestructibleBlock> blocks)
    {
        return new List<DestructibleBlock>(new HashSet<DestructibleBlock>(blocks));
    }

    /// <summary>
    /// MeshCollider を、同じ GameObject に付けた BoxCollider に置き換える。置き換えたら true。
    /// 箱はメッシュの範囲 (sharedMesh.bounds、自分のローカル座標) に合わせる。
    /// </summary>
    private static bool ReplaceWithBox(MeshCollider meshCollider)
    {
        Mesh mesh = meshCollider.sharedMesh;

        if (mesh == null)
        {
            Debug.LogWarning($"[{nameof(WallColliderSetupMenu)}] メッシュが未設定のため飛ばした: {GetPath(meshCollider.transform)}", meshCollider);
            return false;
        }

        GameObject target = meshCollider.gameObject;
        Bounds bounds = mesh.bounds;

        BoxCollider box = Undo.AddComponent<BoxCollider>(target);
        box.center = bounds.center;
        box.size = new Vector3(
            Mathf.Max(MIN_BOX_SIZE, bounds.size.x),
            Mathf.Max(MIN_BOX_SIZE, bounds.size.y),
            Mathf.Max(MIN_BOX_SIZE, bounds.size.z));
        box.isTrigger = meshCollider.isTrigger;
        box.sharedMaterial = meshCollider.sharedMaterial;
        box.enabled = meshCollider.enabled;

        Undo.DestroyObjectImmediate(meshCollider);
        return true;
    }

    /// <summary>警告に出すための、ヒエラルキー上の場所 ("親/子/孫")。</summary>
    private static string GetPath(Transform target)
    {
        string path = target.name;

        for (Transform parent = target.parent; parent != null; parent = parent.parent)
        {
            path = $"{parent.name}/{path}";
        }

        return path;
    }
}
