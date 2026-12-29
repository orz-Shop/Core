using System;
using UnityEngine;

namespace OrzShop.Core.Editor
{
    public static class MeshGeometry
    {
        // GetIndexCount also works on meshes without a readable CPU copy.
        public static long TriangleCount(Mesh mesh)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));
            long count = 0;
            int subMeshes = mesh.subMeshCount;
            for (int i = 0; i < subMeshes; i++)
                if (mesh.GetTopology(i) == MeshTopology.Triangles)
                    count += mesh.GetIndexCount(i) / 3;
            return count;
        }

        public static Bounds TriangleBounds(Vector3 a, Vector3 b, Vector3 c)
        {
            var bounds = new Bounds(a, Vector3.zero);
            bounds.Encapsulate(b);
            bounds.Encapsulate(c);
            return bounds;
        }
    }
}
