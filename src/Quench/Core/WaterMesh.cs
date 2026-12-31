using System;
using System.Collections.Generic;
using System.Numerics;

namespace Quench.Core
{
    /// <summary>The water's shape: the cavity cut off at the surface. Two meshes, the wetted wall and the surface itself (seen
    /// from above and from below). Everything is in the bottle's local space; the buffers have a fixed size and are reused.</summary>
    internal sealed class WaterMesh
    {
        private const int Segments = 40;
        private const int MaxRim = 320;
        private const int SurfaceRings = 3;

        /// <summary>Tipped and nearly empty, the water lies in two puddles: one in the shoulder, one in the neck.</summary>
        private const int MaxPuddles = 4;

        private readonly Cavity _cavity;
        private readonly Vector3[] Points;
        private readonly Vector3[] Outward;
        private readonly int[] Faces;

        internal const int SurfaceVertices = 2 * (MaxPuddles + MaxRim * SurfaceRings);
        internal const int SurfaceIndices = 2 * 3 * MaxRim * (2 * SurfaceRings - 1);

        internal readonly Vector3[] Wall;
        internal readonly Vector3[] WallNormals;
        internal readonly int[] WallTriangles;
        internal readonly Vector3[] Surface = new Vector3[SurfaceVertices];
        internal readonly Vector3[] SurfaceNormals = new Vector3[SurfaceVertices];
        internal readonly int[] SurfaceTriangles = new int[SurfaceIndices];

        internal int WallIndexCount { get; private set; }
        internal int SurfaceIndexCount { get; private set; }

        private readonly float[] _over;
        // the cut points, each once, with the two it is joined to
        private readonly Dictionary<long, int> _cuts = new Dictionary<long, int>(MaxRim);
        private readonly Vector3[] _cut = new Vector3[MaxRim];
        private readonly int[] _joinA = new int[MaxRim];
        private readonly int[] _joinB = new int[MaxRim];
        private readonly bool[] _walked = new bool[MaxRim];
        private readonly Vector3[] _rim = new Vector3[MaxRim];
        private int _cutCount, _lastWall, _lastSurface;

        private Vector3 _up, _side, _other, _wave, _middle;
        private float _height, _waveSize;

        internal WaterMesh(Cavity cavity)
        {
            _cavity = cavity;
            int rings = cavity.Rings;
            Points = new Vector3[rings * Segments + 2];
            Outward = new Vector3[Points.Length];
            for (int i = 0; i < rings; i++)
            {
                int a = Math.Max(0, i - 1), b = Math.Min(rings - 1, i + 1);
                float dz = cavity.RingZ(b) - cavity.RingZ(a), dr = cavity.RingRadius(b) - cavity.RingRadius(a);
                for (int s = 0; s < Segments; s++)
                {
                    float angle = MathF.Tau * s / Segments;
                    float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
                    Points[i * Segments + s] = cavity.RingPoint(i, angle);
                    const float step = MathF.Tau / Segments;
                    Outward[i * Segments + s] = Vector3.Normalize(cavity.Round ? new Vector3(cos * dz, sin * dz, -dr)
                        : Vector3.Cross(cavity.RingPoint(i, angle + step) - cavity.RingPoint(i, angle - step), cavity.RingPoint(b, angle) - cavity.RingPoint(a, angle)));
                }
            }

            int bottom = rings * Segments, top = bottom + 1;
            Points[bottom] = new Vector3(0f, cavity.Axis, cavity.Bottom);
            Outward[bottom] = -Vector3.UnitZ;
            Points[top] = new Vector3(0f, cavity.Axis, cavity.Mouth);
            Outward[top] = Vector3.UnitZ;

            // cross(b - a, c - a) points outwards: that is the side Unity draws
            Faces = new int[(rings - 1) * Segments * 6 + Segments * 6];
            int n = 0;
            for (int s = 0; s < Segments; s++)
            {
                int next = (s + 1) % Segments;
                for (int i = 0; i < rings - 1; i++)
                {
                    int a = i * Segments + s, b = i * Segments + next, c = a + Segments, d = b + Segments;
                    Faces[n++] = a; Faces[n++] = b; Faces[n++] = c;
                    Faces[n++] = b; Faces[n++] = d; Faces[n++] = c;
                }
                Faces[n++] = bottom; Faces[n++] = next; Faces[n++] = s;
                int last = (rings - 1) * Segments;
                Faces[n++] = top; Faces[n++] = last + s; Faces[n++] = last + next;
            }

            Wall = new Vector3[Points.Length + MaxRim];
            WallNormals = new Vector3[Wall.Length];
            WallTriangles = new int[Faces.Length * 2];
            _over = new float[Wall.Length];
        }

        /// <param name="up">Surface normal in the bottle's space, unit length.</param>
        /// <param name="height">The surface is the plane up·p = height.</param>
        /// <param name="wave">See <see cref="WaterSim.Wave"/>.</param>
        /// <returns>False when nothing is left to draw.</returns>
        internal bool Build(Vector3 up, float height, Vector3 wave)
        {
            _up = up;
            _height = height;
            _side = Vector3.Normalize(Vector3.Cross(up, MathF.Abs(up.X) < 0.8f ? Vector3.UnitX : Vector3.UnitY));
            _other = Vector3.Cross(up, _side);
            _wave = wave;
            // the standing waves are those of a round surface: fade them as the bottle lies down and it gets long
            _waveSize = Math.Clamp((up.Z * up.Z - 0.5f) * 2f, 0f, 1f);
            _middle = MathF.Abs(up.Z) > 0.5f ? new Vector3(0f, _cavity.Axis, (height - up.Y * _cavity.Axis) / up.Z) : Vector3.Zero;

            Array.Copy(Points, Wall, Points.Length);
            Array.Copy(Outward, WallNormals, Points.Length);
            _cuts.Clear();
            _cutCount = 0;
            for (int i = 0; i < Points.Length; i++)
            {
                _over[i] = Over(Points[i]);
            }

            int count = 0;
            for (int f = 0; f < Faces.Length; f += 3)
            {
                count = CutFace(Faces[f], Faces[f + 1], Faces[f + 2], count);
            }

            for (int i = count; i < _lastWall; i++)
            {
                WallTriangles[i] = 0;
            }
            _lastWall = WallIndexCount = count;
            BuildSurface();
            return count > 0;
        }

        private float Ripple(Vector3 p)
        {
            if (_waveSize <= 0f)
            {
                return 0f;
            }

            Vector3 from = p - _middle;
            float a = Vector3.Dot(from, _side) / _cavity.BodyRadius, b = Vector3.Dot(from, _other) / _cavity.BodyRadius;
            float square = a * a + b * b;
            float shrink = square > 1f ? 1f / square : 1f;      // no growing past the rim
            return (_wave.X * (1f - 2f * MathF.Min(square, 1f)) + (_wave.Y * (a * a - b * b) + _wave.Z * 2f * a * b) * shrink) * _waveSize;
        }

        private float Over(Vector3 p) => Vector3.Dot(_up, p) - _height - Ripple(p);

        private int CutFace(int a, int b, int c, int count)
        {
            bool inA = _over[a] < 0f, inB = _over[b] < 0f, inC = _over[c] < 0f;
            int inside = (inA ? 1 : 0) + (inB ? 1 : 0) + (inC ? 1 : 0);
            if (inside == 0)
            {
                return count;
            }
            if (inside == 3)
            {
                return Face(a, b, c, count);
            }
            if (_cutCount + 2 > MaxRim)
            {
                return count;
            }

            // turn it so that a is the odd one out
            if (inside == 1 ? inB : !inB) { int t = a; a = b; b = c; c = t; }
            else if (inside == 1 ? inC : !inC) { int t = a; a = c; c = b; b = t; }

            int ab = CutEdge(a, b), ac = CutEdge(a, c);
            Join(ab - Points.Length, ac - Points.Length);
            Join(ac - Points.Length, ab - Points.Length);
            if (inside == 1)
            {
                return Face(a, ab, ac, count);
            }
            count = Face(ab, b, c, count);
            return Face(ab, c, ac, count);
        }

        private int Face(int a, int b, int c, int count)
        {
            WallTriangles[count++] = a;
            WallTriangles[count++] = b;
            WallTriangles[count++] = c;
            return count;
        }

        private int CutEdge(int a, int b)
        {
            if (a > b) { int t = a; a = b; b = t; }
            long edge = ((long)a << 32) | (uint)b;
            if (_cuts.TryGetValue(edge, out int known))
            {
                return Points.Length + known;       // the neighbouring face has cut it already
            }

            float at = _over[a] / (_over[a] - _over[b]);
            int index = _cutCount++;
            _cuts[edge] = index;
            _cut[index] = Vector3.Lerp(Points[a], Points[b], at);
            _joinA[index] = _joinB[index] = -1;
            _walked[index] = false;
            Wall[Points.Length + index] = _cut[index];
            WallNormals[Points.Length + index] = Vector3.Normalize(Vector3.Lerp(Outward[a], Outward[b], at));
            return Points.Length + index;
        }

        private void Join(int from, int to)
        {
            if (_joinA[from] < 0) _joinA[from] = to; else _joinB[from] = to;
        }

        private void BuildSurface()
        {
            int count = 0, used = 0, puddles = 0;
            const int half = SurfaceVertices / 2;
            for (int start = 0; start < _cutCount && puddles < MaxPuddles; start++)
            {
                if (_walked[start])
                {
                    continue;
                }

                int length = Walk(start);
                if (length < 3)
                {
                    continue;
                }

                Vector3 centre = Centre(length);
                Put(puddles, OnSurface(centre), half);
                for (int r = 0; r < SurfaceRings; r++)
                {
                    float part = (r + 1f) / SurfaceRings;
                    for (int i = 0; i < length; i++)
                    {
                        Vector3 p = r == SurfaceRings - 1 ? _rim[i] : OnSurface(centre + (_rim[i] - centre) * part);
                        Put(MaxPuddles + r * MaxRim + used + i, p, half);
                    }
                }

                for (int i = 0; i < length; i++)
                {
                    int here = MaxPuddles + used + i, next = MaxPuddles + used + (i + 1 == length ? 0 : i + 1);
                    count = Both(puddles, next, here, half, count);
                    for (int r = 1; r < SurfaceRings; r++)
                    {
                        int inner = (r - 1) * MaxRim, outer = r * MaxRim;
                        count = Both(inner + here, inner + next, outer + here, half, count);
                        count = Both(inner + next, outer + next, outer + here, half, count);
                    }
                }
                used += length;
                puddles++;
            }

            for (int i = count; i < _lastSurface; i++)
            {
                SurfaceTriangles[i] = 0;
            }
            _lastSurface = SurfaceIndexCount = count;
        }

        /// <summary>Follows one puddle's outline from cut to cut, counter-clockwise seen from above, into _rim.</summary>
        private int Walk(int start)
        {
            int length = 0, at = start, from = -1;
            while (at >= 0 && !_walked[at])
            {
                _walked[at] = true;
                _rim[length++] = _cut[at];
                int next = _joinA[at] == from || _joinA[at] < 0 ? _joinB[at] : _joinA[at];
                from = at;
                at = next;
            }

            float area = 0f;
            for (int i = 1; i + 1 < length; i++)
            {
                area += Vector3.Dot(_up, Vector3.Cross(_rim[i] - _rim[0], _rim[i + 1] - _rim[0]));
            }
            if (area < 0f)
            {
                Array.Reverse(_rim, 0, length);
            }
            return length;
        }

        /// <summary>The middle of the outline's box, not the mean: points crowd where the cavity's rings are close.</summary>
        private Vector3 Centre(int length)
        {
            float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
            for (int i = 0; i < length; i++)
            {
                float a = Vector3.Dot(_rim[i], _side), b = Vector3.Dot(_rim[i], _other);
                minA = MathF.Min(minA, a); maxA = MathF.Max(maxA, a);
                minB = MathF.Min(minB, b); maxB = MathF.Max(maxB, b);
            }
            return _side * ((minA + maxA) * 0.5f) + _other * ((minB + maxB) * 0.5f) + _up * _height;
        }

        private Vector3 OnSurface(Vector3 p) => p - _up * Over(p);

        private void Put(int index, Vector3 p, int half)
        {
            const float e = 0.002f;
            float here = Ripple(p);
            Vector3 normal = Vector3.Normalize(_up - _side * ((Ripple(p + _side * e) - here) / e) - _other * ((Ripple(p + _other * e) - here) / e));
            Surface[index] = Surface[index + half] = p;
            SurfaceNormals[index] = normal;
            SurfaceNormals[index + half] = -normal;
        }

        private int Both(int a, int b, int c, int half, int count)
        {
            SurfaceTriangles[count++] = a;
            SurfaceTriangles[count++] = c;
            SurfaceTriangles[count++] = b;
            SurfaceTriangles[count++] = a + half;
            SurfaceTriangles[count++] = b + half;
            SurfaceTriangles[count++] = c + half;
            return count;
        }
    }
}
