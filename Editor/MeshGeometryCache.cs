using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OrzShop.Core.Editor
{
    /// <summary>Local-space mesh data shared by raycasters. Acquire again after editing the source.</summary>
    public sealed class MeshSnapshot
    {
        public Mesh Source { get; }
        public ReadOnlyMemory<Vector3> Vertices { get; }
        public ReadOnlyMemory<int> Triangles { get; }
        public ReadOnlyMemory<Vector3> Normals => _normals ??= Source.normals;
        private Vector3[] _normals;
        internal readonly TriangleBvh Tree;
        internal readonly string AssetPath;
        private readonly int _dirtyCount;
        internal bool Invalidated;

        internal MeshSnapshot(Mesh source)
        {
            Source = source;
            AssetPath = AssetDatabase.GetAssetPath(source);
            _dirtyCount = EditorUtility.GetDirtyCount(source);
            var vertices = source.vertices;
            var triangles = source.triangles;
            Vertices = vertices;
            Triangles = triangles;
            Tree = new TriangleBvh(vertices, triangles);
        }

        public bool IsCurrent => !Invalidated && Source != null && _dirtyCount == EditorUtility.GetDirtyCount(Source);
    }

    public static class MeshGeometryCache
    {
        private const int Capacity = 8;
        private static readonly Dictionary<int, MeshSnapshot> Entries = new Dictionary<int, MeshSnapshot>();
        private static readonly Queue<int> Order = new Queue<int>(Capacity);

        static MeshGeometryCache() => Undo.undoRedoPerformed += Clear;

        public static MeshSnapshot Get(Mesh mesh)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));
            if (!mesh.isReadable)
                throw new InvalidOperationException($"Mesh '{mesh.name}' is not readable. Enable Read/Write.");

            // Transient meshes can be rewritten without dirty or import notifications.
            if (!EditorUtility.IsPersistent(mesh)) return new MeshSnapshot(mesh);
            int id = mesh.GetInstanceID();
            if (Entries.TryGetValue(id, out var entry) && ReferenceEquals(entry.Source, mesh) && entry.IsCurrent)
                return entry;

            var current = new MeshSnapshot(mesh);
            if (entry != null) entry.Invalidated = true;
            else
            {
                if (Order.Count == Capacity)
                {
                    int oldest = Order.Dequeue();
                    Entries[oldest].Invalidated = true;
                    Entries.Remove(oldest);
                }
                Order.Enqueue(id);
            }
            Entries[id] = current;
            return current;
        }

        public static void Clear()
        {
            foreach (var entry in Entries.Values) entry.Invalidated = true;
            Entries.Clear();
            Order.Clear();
        }

        internal static void InvalidateAssets(string[] paths)
        {
            if (paths.Length == 0) return;
            // Check every embedded mesh, including multiple sub-assets of the same FBX.
            for (int i = Order.Count; i > 0; --i)
            {
                int key = Order.Dequeue();
                var entry = Entries[key];
                if (entry.Source == null || Array.IndexOf(paths, entry.AssetPath) >= 0)
                {
                    entry.Invalidated = true;
                    Entries.Remove(key);
                }
                else Order.Enqueue(key);
            }
        }
    }

    internal sealed class MeshCachePostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            MeshGeometryCache.InvalidateAssets(imported);
            MeshGeometryCache.InvalidateAssets(deleted);
            MeshGeometryCache.InvalidateAssets(movedFrom);
        }
    }

    /// <summary>Two-sided surface sampling. One instance per transform, sharing local geometry.</summary>
    public sealed class MeshRaycaster
    {
        public MeshSnapshot Geometry { get; }
        private Matrix4x4 _localToWorld, _inverse;
        private bool _hasInverse;

        public MeshRaycaster(Mesh mesh) => Geometry = MeshGeometryCache.Get(mesh);

        public bool RaycastWorld(Matrix4x4 localToWorld, Ray ray, out TriangleHit hit, bool[] allowedTriangles = null)
        {
            hit = default;
            if (!_hasInverse || !_localToWorld.Equals(localToWorld))
            {
                _localToWorld = localToWorld;
                _inverse = localToWorld.inverse;
                _hasInverse = true;
            }
            Vector3 origin = _inverse.MultiplyPoint3x4(ray.origin);
            Vector3 direction = _inverse.MultiplyVector(ray.direction);
            if (direction.sqrMagnitude <= 1e-16f) return false;
            direction = direction.normalized;
            // Ray normalizes a second time. Use that ray for box tests, but preserve
            // the once-normalized vector for edge hits and position interpolation.
            if (!Geometry.Tree.Raycast(new Ray(origin, direction), direction, TriangleRayMode.Surface,
                    null, allowedTriangles, out var local)) return false;
            Vector3 point = localToWorld.MultiplyPoint3x4(local.Point);
            hit = new TriangleHit(local.TriangleIndex, local.Barycentric, point, Vector3.Distance(ray.origin, point));
            return true;
        }
    }
}
