using System.Collections.Generic;
using UnityEngine;

namespace Bomb.Battle
{
    /// <summary>
    /// 工場の壁の柄 (Bomb/FactoryWall) を、動く部品に貼り付かせる。
    /// 柄はワールド座標で描くので、そのままだと扉が開くときや爆発で壁が飛ぶときに、柄だけがその場に残って滑って見える。
    /// 始まったときの各部品の位置を覚えてシェーダーに渡し、動いたあとも元の位置の柄で描かせる。
    /// マップのプレハブに付けて使う。
    /// </summary>
    public class FactoryPatternAnchor : MonoBehaviour
    {
        // ==========================================
        // Serialize Fields
        // ==========================================


        // ==========================================
        // Private Fields
        // ==========================================

        private const string SHADER_NAME = "Bomb/FactoryWall";

        /// <summary>行列1つを3つの点 (3行) で入れる。横に並べる部品の数はシェーダーと同じにする。</summary>
        private const int ROWS = 3;
        private const int ITEMS_PER_LINE = 256;

        private static readonly int RestMapId = Shader.PropertyToID("_FactoryRestMap");

        private Texture2D _restMap;

        // ==========================================
        // Unity Messages
        // ==========================================

        private void Awake()
        {
            List<MeshRenderer> targets = FindTargets();

            // 番号 0 は「覚えていない部品」に使うので、1 から始める。
            int lines = targets.Count / ITEMS_PER_LINE + 1;
            Color[] pixels = new Color[ITEMS_PER_LINE * ROWS * lines];

            for (int i = 0; i < targets.Count; i++)
            {
                int index = i + 1;
                Matrix4x4 matrix = targets[i].localToWorldMatrix;

                for (int row = 0; row < ROWS; row++)
                {
                    Vector4 value = matrix.GetRow(row);
                    pixels[index * ROWS + row] = new Color(value.x, value.y, value.z, value.w);
                }

                targets[i].SetShaderUserValue((uint)index);
            }

            _restMap = new Texture2D(ITEMS_PER_LINE * ROWS, lines, TextureFormat.RGBAFloat, false, true)
            {
                name = "FactoryRestMap",
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave,
            };
            _restMap.SetPixels(pixels);
            _restMap.Apply(false, true);
            Shader.SetGlobalTexture(RestMapId, _restMap);
        }

        private void OnDestroy()
        {
            if (_restMap != null)
            {
                Destroy(_restMap);
            }
        }

        // ==========================================
        // Public Methods
        // ==========================================


        // ==========================================
        // Private Methods
        // ==========================================

        private List<MeshRenderer> FindTargets()
        {
            List<MeshRenderer> targets = new List<MeshRenderer>();

            foreach (MeshRenderer meshRenderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                // まとめて描かれる (static の) 部品は動かず、頂点の座標も変わっているので対象にしない。
                if (meshRenderer.isPartOfStaticBatch)
                {
                    continue;
                }

                foreach (Material material in meshRenderer.sharedMaterials)
                {
                    if (material != null && material.shader.name == SHADER_NAME)
                    {
                        targets.Add(meshRenderer);
                        break;
                    }
                }
            }

            return targets;
        }
    }
}
