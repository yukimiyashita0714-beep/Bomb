using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 船マップ (P_Map_Ship) のドアだけ、当たり判定を見た目どおりの MeshCollider にするエディタ拡張。
/// 「Destructible Wall Box Colliders」で壁と一緒に箱 (BoxCollider) になったドアの枠と扉を、メッシュの形の判定に戻す。
/// ・対象: P_Map_Ship の「Doors」の下にある、メッシュを持つ物 (扉枠 door_Frame と扉 doorL)。
/// ・壊れたときに使う破片用の箱 (DestructibleBlock の Debris Collider) は残す。物理で動く間は凸の判定が要るため。
/// ・箱の isTrigger / sharedMaterial / enabled は MeshCollider に引き継ぐ。
/// プレハブを直接書き換える (作り直さないので、手で直した所は残る)。何度実行しても同じ結果になる。
/// </summary>
public static class ShipDoorColliderSetupMenu
{
    // ==========================================
    // Private Fields
    // ==========================================

    private const string MENU_PATH = "Bomb/Setup/Ship Map/Door Mesh Colliders";
    private const string DIALOG_TITLE = "Ship Door Mesh Colliders";

    private const string MAP_PREFAB_PATH = "Assets/_Project/Prefabs/P_Map_Ship.prefab";
    private const string DOOR_GROUP_NAME = "Doors";
    private const string DEBRIS_COLLIDER_PROPERTY = "_debrisCollider";

    // ==========================================
    // Public Methods
    // ==========================================

    [MenuItem(MENU_PATH)]
    public static void SetupDoorMeshColliders()
    {
        StringBuilder report = new StringBuilder();
        GameObject root = PrefabUtility.LoadPrefabContents(MAP_PREFAB_PATH);

        try
        {
            Transform doors = FindDeep(root.transform, DOOR_GROUP_NAME);

            if (doors == null)
            {
                report.AppendLine($"・{DOOR_GROUP_NAME} が見つからなかったので、何もしなかった。");
                ShowReport(report);
                return;
            }

            HashSet<Collider> debrisColliders = CollectDebrisColliders(doors);
            int replacedBoxCount = 0;
            int addedMeshCount = 0;
            int skippedCount = 0;

            foreach (MeshFilter meshFilter in doors.GetComponentsInChildren<MeshFilter>(true))
            {
                if (meshFilter.sharedMesh == null)
                {
                    skippedCount++;
                    continue;
                }

                if (ConvertToMeshCollider(meshFilter, debrisColliders, out int removedBoxes))
                {
                    addedMeshCount++;
                }

                replacedBoxCount += removedBoxes;
            }

            PrefabUtility.SaveAsPrefabAsset(root, MAP_PREFAB_PATH);

            report.AppendLine($"・ドアの部品の BoxCollider {replacedBoxCount} 個を外し、MeshCollider を {addedMeshCount} 個付けた。");
            report.AppendLine($"・破片用の箱 (Debris Collider) {debrisColliders.Count} 個はそのまま残した。");

            if (skippedCount > 0)
            {
                report.AppendLine($"・メッシュが無い MeshFilter {skippedCount} 個は飛ばした。");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        ShowReport(report);
    }

    // ==========================================
    // Private Methods
    // ==========================================

    /// <summary>ドアの DestructibleBlock が破片用に使っている箱を集める (これは外さない)。</summary>
    private static HashSet<Collider> CollectDebrisColliders(Transform doors)
    {
        HashSet<Collider> colliders = new HashSet<Collider>();

        foreach (DestructibleBlock block in doors.GetComponentsInChildren<DestructibleBlock>(true))
        {
            SerializedProperty property = new SerializedObject(block).FindProperty(DEBRIS_COLLIDER_PROPERTY);

            if (property != null && property.objectReferenceValue is Collider collider)
            {
                colliders.Add(collider);
            }
        }

        return colliders;
    }

    /// <summary>
    /// メッシュを持つ物の BoxCollider を外し、同じメッシュの MeshCollider を付ける (もう付いていれば付けない)。
    /// MeshCollider を新しく付けたら true。removedBoxes に外した箱の数を返す。
    /// </summary>
    private static bool ConvertToMeshCollider(MeshFilter meshFilter, HashSet<Collider> debrisColliders, out int removedBoxes)
    {
        GameObject target = meshFilter.gameObject;
        removedBoxes = 0;

        bool isTrigger = false;
        PhysicsMaterial physicsMaterial = null;
        bool isEnabled = true;

        foreach (BoxCollider box in target.GetComponents<BoxCollider>())
        {
            if (debrisColliders.Contains(box))
            {
                continue;
            }

            isTrigger = box.isTrigger;
            physicsMaterial = box.sharedMaterial;
            isEnabled = box.enabled;
            Object.DestroyImmediate(box);
            removedBoxes++;
        }

        MeshCollider meshCollider = target.GetComponent<MeshCollider>();

        if (meshCollider != null)
        {
            meshCollider.sharedMesh = meshFilter.sharedMesh;
            return false;
        }

        meshCollider = target.AddComponent<MeshCollider>();
        meshCollider.sharedMesh = meshFilter.sharedMesh;
        meshCollider.isTrigger = isTrigger;
        meshCollider.sharedMaterial = physicsMaterial;
        meshCollider.enabled = isEnabled;
        return true;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == name)
            {
                return child;
            }
        }

        return null;
    }

    private static void ShowReport(StringBuilder report)
    {
        string text = report.Length > 0 ? report.ToString() : "変更はなかった。";
        Debug.Log($"[{DIALOG_TITLE}]\n{text}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, text, "OK");
    }
}
