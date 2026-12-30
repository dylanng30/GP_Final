using UnityEditor;
using UnityEngine;

namespace Game.Editor.Environment
{
    /// <summary>Ghi mesh sinh ra vào asset có sẵn mà không làm mất tham chiếu từ scene.</summary>
    internal static class MeshAssets
    {
        /// <summary>
        /// Chép nội dung <paramref name="source"/> vào <paramref name="existing"/> rồi hủy source.
        /// Không dùng EditorUtility.CopySerialized: khi số đỉnh thay đổi, Unity vẫn vẽ bằng dữ liệu cũ nên mặt đất bị thủng.
        /// </summary>
        public static Mesh Overwrite(Mesh existing, Mesh source)
        {
            string name = existing.name;
            using (Mesh.MeshDataArray read = MeshUtility.AcquireReadOnlyMeshData(source))
            {
                Mesh.MeshDataArray write = Mesh.AllocateWritableMeshData(1);
                Mesh.MeshData from = read[0], to = write[0];
                to.SetVertexBufferParams(source.vertexCount, source.GetVertexAttributes());
                for (int stream = 0; stream < from.vertexBufferCount; stream++)
                {
                    to.GetVertexData<byte>(stream).CopyFrom(from.GetVertexData<byte>(stream));
                }
                var indices = from.GetIndexData<byte>();
                int indexSize = from.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2 : 4;
                to.SetIndexBufferParams(indices.Length / indexSize, from.indexFormat);
                to.GetIndexData<byte>().CopyFrom(indices);
                to.subMeshCount = from.subMeshCount;
                for (int i = 0; i < from.subMeshCount; i++) to.SetSubMesh(i, from.GetSubMesh(i));
                Mesh.ApplyAndDisposeWritableMeshData(write, existing);
            }
            existing.name = name;
            existing.RecalculateBounds();
            Object.DestroyImmediate(source);
            EditorUtility.SetDirty(existing);
            return existing;
        }
    }
}
