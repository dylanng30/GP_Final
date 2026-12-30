using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor.Environment
{
    /// <summary>
    /// Tạo một mesh thô duy nhất để nhân vật đổ bóng, gộp mọi bộ phận đang hiện và gắn vào cùng bộ xương.
    /// Bóng chỉ cần đúng hình dáng, nên cách này bớt được hàng chục nghìn tam giác và hàng chục lần gọi vẽ cho mỗi hero.
    /// </summary>
    internal static class ShadowProxyBuilder
    {
        public const string ProxyName = "ShadowProxy";

        private const string OutputFolder = "Assets/_Project/02_Art/3D/MainCharacters/ShadowProxies";
        private const int ShadowLod = 4;
        private const int TransparentQueue = 2500;

        // Bộ phận nhỏ hơn chừng này (m) lẫn vào bóng thân nên bỏ.
        private const float MinPartSize = 0.35f;

        public static bool IsProxy(Component component) => component.name == ProxyName;

        /// <summary>Trả về số tam giác của mesh bóng, 0 nếu nhân vật không có bộ phận nào cần đổ bóng.</summary>
        public static int Build(GameObject root, string prefabName)
        {
            foreach (Transform old in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == ProxyName).ToArray()) Object.DestroyImmediate(old.gameObject);

            Renderer[] parts = root.GetComponentsInChildren<Renderer>(true).Where(r => IsShadowPart(r, root.transform)).ToArray();
            SkinnedMeshRenderer main = parts.OfType<SkinnedMeshRenderer>().OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
            if (main == null) return 0;

            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var triangles = new List<int>();
            var bones = new List<Transform>();
            var bindPoses = new List<Matrix4x4>();
            foreach (Renderer part in parts)
            {
                Append(part, positions, normals, weights, triangles, bones, bindPoses);
                part.shadowCastingMode = ShadowCastingMode.Off;
            }

            var mesh = new Mesh { name = prefabName + "_Shadow" };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bindPoses.ToArray();
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(OutputFolder).Replace('\\', '/'), Path.GetFileName(OutputFolder));
            AssetDatabase.CreateAsset(mesh, $"{OutputFolder}/{mesh.name}.asset");

            var proxy = new GameObject(ProxyName) { layer = main.gameObject.layer }.AddComponent<SkinnedMeshRenderer>();
            proxy.transform.SetParent(main.transform.parent, false);
            proxy.sharedMesh = mesh;
            proxy.bones = bones.ToArray();
            proxy.rootBone = main.rootBone;
            Bounds bounds = main.localBounds;
            bounds.Expand(bounds.size * 0.4f);
            proxy.localBounds = bounds;
            proxy.quality = SkinQuality.Bone2;
            proxy.sharedMaterial = main.sharedMaterials[0];
            proxy.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            proxy.receiveShadows = false;
            return triangles.Count / 3;
        }

        /// <summary>Mesh đặc đang hiện của nhân vật. Bỏ VFX trong suốt và các dạng biến hình đang tắt.</summary>
        private static bool IsShadowPart(Renderer renderer, Transform root)
        {
            Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                : renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null || !renderer.enabled || renderer.bounds.size.magnitude < MinPartSize) return false;
            if (renderer.sharedMaterials.Any(m => m == null || m.renderQueue >= TransparentQueue)) return false;
            if (renderer.GetComponentInParent<Canvas>(true) != null) return false;

            for (Transform t = renderer.transform; t != null && t != root; t = t.parent)
            {
                if (!t.gameObject.activeSelf) return false;
            }
            return true;
        }

        private static void Append(Renderer part, List<Vector3> positions, List<Vector3> normals, List<BoneWeight> weights,
            List<int> triangles, List<Transform> bones, List<Matrix4x4> bindPoses)
        {
            var skinned = part as SkinnedMeshRenderer;
            Mesh mesh = skinned != null ? skinned.sharedMesh : part.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] sourcePositions = mesh.vertices;
            Vector3[] sourceNormals = mesh.normals;
            BoneWeight[] sourceWeights = mesh.boneWeights;
            bool isSkinned = skinned != null && sourceWeights.Length == sourcePositions.Length && skinned.bones.Length > 0;

            Matrix4x4[] sourcePoses = isSkinned ? mesh.bindposes : null;
            Transform[] sourceBones = isSkinned ? skinned.bones : null;
            // Chỉ đăng ký xương thật sự có đỉnh bám vào, vì mỗi bộ phận thường mang theo cả bộ xương.
            var boneMap = new Dictionary<int, int>();
            var remap = new Dictionary<int, int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                foreach (int vertex in mesh.GetIndices(sub, Mathf.Min(ShadowLod, mesh.lodCount - 1), true))
                {
                    if (!remap.TryGetValue(vertex, out int index))
                    {
                        index = positions.Count;
                        remap.Add(vertex, index);
                        positions.Add(sourcePositions[vertex]);
                        normals.Add(sourceNormals[vertex]);
                        weights.Add(isSkinned ? Remap(sourceWeights[vertex]) : new BoneWeight { boneIndex0 = IndexOf(part.transform, Matrix4x4.identity), weight0 = 1f });
                    }
                    triangles.Add(index);
                }
            }

            int IndexOf(Transform bone, Matrix4x4 bindPose)
            {
                for (int i = 0; i < bones.Count; i++)
                {
                    if (bones[i] == bone && bindPoses[i] == bindPose) return i;
                }
                bones.Add(bone);
                bindPoses.Add(bindPose);
                return bones.Count - 1;
            }

            int MapBone(int source, float influence)
            {
                if (influence <= 0f) return 0;
                if (!boneMap.TryGetValue(source, out int mapped)) boneMap.Add(source, mapped = IndexOf(sourceBones[source], sourcePoses[source]));
                return mapped;
            }

            BoneWeight Remap(BoneWeight weight)
            {
                weight.boneIndex0 = MapBone(weight.boneIndex0, weight.weight0);
                weight.boneIndex1 = MapBone(weight.boneIndex1, weight.weight1);
                weight.boneIndex2 = MapBone(weight.boneIndex2, weight.weight2);
                weight.boneIndex3 = MapBone(weight.boneIndex3, weight.weight3);
                return weight;
            }
        }
    }
}
