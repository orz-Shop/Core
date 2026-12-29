using System;
using System.Collections.Generic;
using UnityEngine;

namespace OrzShop.Core.Editor
{
    public enum TriangleRayMode
    {
        FrontFaces,
        BothSides,
        // Scale-relative determinant and edge tolerance for fitting to small surfaces.
        Surface
    }

    public readonly struct TriangleHit
    {
        public readonly int TriangleIndex;
        public readonly Vector3 Barycentric;
        public readonly Vector3 Point;
        public readonly float Distance;

        internal TriangleHit(int triangle, Vector3 barycentric, Vector3 point, float distance)
        {
            TriangleIndex = triangle;
            Barycentric = barycentric;
            Point = point;
            Distance = distance;
        }
    }

    /// <summary>Indexed triangles. The caller owns the arrays and must refit after moving vertices.
    /// Changes to the index buffer require a new tree. Rays use the same space as the vertices.</summary>
    public sealed class TriangleBvh
    {
        private const int LeafSize = 8;
        private readonly Vector3[] _vertices;
        private readonly int[] _indices;
        private readonly int[] _order;
        private readonly Node[] _nodes;
        private int _nodeCount;

        private struct Node
        {
            public Bounds Bounds;
            public int Start, Count, Left, Right;
        }

        private struct Visit
        {
            public int Index;
            public float Entry;
        }

        // Build-only data. Reuse the three comparisons at every level without retaining
        // the bounding boxes and centroids for the lifetime of a cached mesh.
        private sealed class AxisComparer : IComparer<int>
        {
            public readonly float[] Values;
            public AxisComparer(int count) => Values = new float[count];
            public int Compare(int a, int b) => Values[a].CompareTo(Values[b]);
        }

        public TriangleBvh(Vector3[] vertices, int[] indices)
        {
            _vertices = vertices ?? throw new ArgumentNullException(nameof(vertices));
            _indices = indices ?? throw new ArgumentNullException(nameof(indices));
            if (indices.Length % 3 != 0)
                throw new ArgumentException("Expected triangle indices.", nameof(indices));
            int count = indices.Length / 3;
            _order = new int[count];
            // Median splits produce at least four triangles per non-root leaf.
            _nodes = new Node[Math.Max(1, count / 2)];
            if (count == 0) return;

            var bounds = new Bounds[count];
            var axes = new[] { new AxisComparer(count), new AxisComparer(count), new AxisComparer(count) };
            for (int i = 0; i < count; ++i)
            {
                _order[i] = i;
                GetTriangle(i, out var a, out var b, out var c);
                bounds[i] = MeshGeometry.TriangleBounds(a, b, c);
                Vector3 center = (a + b + c) / 3f;
                axes[0].Values[i] = center.x;
                axes[1].Values[i] = center.y;
                axes[2].Values[i] = center.z;
            }
            Build(0, count, bounds, axes);
        }

        private void GetTriangle(int index, out Vector3 a, out Vector3 b, out Vector3 c)
        {
            int start = index * 3;
            a = _vertices[_indices[start]];
            b = _vertices[_indices[start + 1]];
            c = _vertices[_indices[start + 2]];
        }

        private int Build(int start, int count, Bounds[] bounds, AxisComparer[] axes)
        {
            int index = _nodeCount++;
            ref Node node = ref _nodes[index];
            int first = _order[start];
            node.Bounds = bounds[first];
            var centers = new Bounds(new Vector3(axes[0].Values[first], axes[1].Values[first], axes[2].Values[first]), Vector3.zero);
            for (int i = start + 1; i < start + count; ++i)
            {
                int t = _order[i];
                node.Bounds.Encapsulate(bounds[t]);
                if (count > LeafSize)
                    centers.Encapsulate(new Vector3(axes[0].Values[t], axes[1].Values[t], axes[2].Values[t]));
            }
            if (count <= LeafSize)
            {
                node.Start = start;
                node.Count = count;
                return index;
            }
            var size = centers.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            Array.Sort(_order, start, count, axes[axis]);
            int half = count / 2;
            node.Left = Build(start, half, bounds, axes);
            node.Right = Build(start + half, count - half, bounds, axes);
            return index;
        }

        public void Refit()
        {
            // Children are allocated after their parent.
            for (int i = _nodeCount - 1; i >= 0; --i)
            {
                ref Node node = ref _nodes[i];
                if (node.Count == 0)
                {
                    node.Bounds = _nodes[node.Left].Bounds;
                    node.Bounds.Encapsulate(_nodes[node.Right].Bounds);
                    continue;
                }
                for (int j = 0; j < node.Count; j++)
                {
                    GetTriangle(_order[node.Start + j], out var a, out var b, out var c);
                    var bounds = MeshGeometry.TriangleBounds(a, b, c);
                    if (j == 0) node.Bounds = bounds;
                    else node.Bounds.Encapsulate(bounds);
                }
            }
        }

        public bool Raycast(Ray ray, TriangleRayMode mode, out TriangleHit hit, Predicate<int> visible = null)
            => Raycast(ray, ray.direction, mode, visible, null, out hit);

        internal bool Raycast(Ray ray, Vector3 direction, TriangleRayMode mode, Predicate<int> visible,
            bool[] allowed, out TriangleHit hit)
        {
            hit = default;
            if (_nodeCount == 0 || !_nodes[0].Bounds.IntersectRay(ray)) return false;
            // A median split halves the range at each level. An Int32 index buffer
            // cannot exceed 30 levels, including the one pending sibling per level.
            Span<Visit> stack = stackalloc Visit[32];
            stack[0] = default;
            int top = 1;
            float best = float.PositiveInfinity, bestU = 0, bestV = 0;
            int triangle = -1;
            while (top > 0)
            {
                Visit visit = stack[--top];
                if (visit.Entry > best) continue;
                ref Node node = ref _nodes[visit.Index];
                if (node.Count == 0)
                {
                    int left = node.Left, right = node.Right;
                    bool l = _nodes[left].Bounds.IntersectRay(ray, out float dl) && dl <= best;
                    bool r = _nodes[right].Bounds.IntersectRay(ray, out float dr) && dr <= best;
                    // Surface sampling resolves equal-depth seams in right-first order.
                    // Picking visits the nearer child first and reuses its entry distance.
                    if (l && r && mode != TriangleRayMode.Surface && dl < dr)
                    {
                        stack[top++] = new Visit { Index = right, Entry = dr };
                        stack[top++] = new Visit { Index = left, Entry = dl };
                    }
                    else
                    {
                        if (l) stack[top++] = new Visit { Index = left, Entry = dl };
                        if (r) stack[top++] = new Visit { Index = right, Entry = dr };
                    }
                    continue;
                }
                for (int i = node.Start; i < node.Start + node.Count; ++i)
                {
                    int t = _order[i];
                    if (allowed != null && (t >= allowed.Length || !allowed[t])) continue;
                    if (visible != null && !visible(t)) continue;
                    GetTriangle(t, out var a, out var b, out var c);
                    if (Intersect(ray.origin, direction, a, b, c, mode, out float d, out float u, out float v) && d < best)
                    {
                        best = d;
                        triangle = t;
                        bestU = u;
                        bestV = v;
                    }
                }
            }
            if (triangle < 0) return false;
            var weights = new Vector3(Mathf.Max(0, 1f - bestU - bestV), Mathf.Max(0, bestU), Mathf.Max(0, bestV));
            weights /= weights.x + weights.y + weights.z;
            hit = new TriangleHit(triangle, weights, ray.origin + direction * best, best);
            return true;
        }

        public static bool IntersectsTriangle(Ray ray, Vector3 a, Vector3 b, Vector3 c,
            TriangleRayMode mode, out float distance) =>
            Intersect(ray.origin, ray.direction, a, b, c, mode, out distance, out _, out _);

        private static bool Intersect(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c,
            TriangleRayMode mode, out float distance, out float u, out float v)
        {
            const float epsilon = 1e-7f;
            distance = u = v = 0;
            Vector3 e1 = b - a, e2 = c - a;
            Vector3 p = Vector3.Cross(direction, e2);
            float determinant = Vector3.Dot(e1, p);
            bool surface = mode == TriangleRayMode.Surface;
            if (surface)
            {
                float scale = Mathf.Sqrt(e1.sqrMagnitude * e2.sqrMagnitude);
                if (scale <= 0 || Mathf.Abs(determinant) <= 1e-8f * scale) return false;
            }
            else if ((mode == TriangleRayMode.FrontFaces ? determinant : Mathf.Abs(determinant)) < epsilon)
                return false;

            // Fold the upper limit to float before comparing: at the last accepted
            // ULP, evaluating 1 + tolerance at higher precision can reject a seam.
            const float tolerance = 1e-5f;
            float lower = surface ? -tolerance : 0f;
            float upper = surface ? 1f + tolerance : 1f;
            float inv = 1f / determinant;
            Vector3 s = origin - a;
            u = Vector3.Dot(s, p) * inv;
            if (u < lower || u > upper) return false;
            Vector3 q = Vector3.Cross(s, e1);
            v = Vector3.Dot(direction, q) * inv;
            if (v < lower || u + v > upper) return false;
            distance = Vector3.Dot(e2, q) * inv;
            return surface ? distance >= 0 : distance > epsilon;
        }
    }
}
