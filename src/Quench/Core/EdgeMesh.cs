using System;
using System.Numerics;

namespace Quench.Core
{
    /// <summary>The bottle's outline. Real clear plastic is hard to see face on and dense where it curves away, because there
    /// you look along the wall. The game's shaders can't do that with ordinary blending, so this is a smooth hull inside the
    /// plastic whose texture coordinate is how squarely each point faces the eye; the texture is a ramp from dense to clear.</summary>
    internal sealed class EdgeMesh
    {
        private const int Segments = 48;

        /// <summary>From the cavity (which already leaves a gap) into the 1.4 mm wall: never outside the plastic.</summary>
        private const float IntoWall = 0.0011f;

        internal static readonly Vector3[] Points;
        internal static readonly Vector3[] Normals;
        internal static readonly int[] Triangles;

        /// <summary>X: 1 facing the eye, 0 edge on.</summary>
        internal readonly Vector2[] Facing = new Vector2[Points.Length];

        private Vector3 _lastEye = new Vector3(float.MaxValue);

        static EdgeMesh()
        {
            int rings = Cavity.Rings, n = 0;
            Points = new Vector3[rings * Segments];
            Normals = new Vector3[rings * Segments];
            Triangles = new int[(rings - 1) * Segments * 6];
            for (int i = 0; i < rings; i++)
            {
                int a = Math.Max(0, i - 1), b = Math.Min(rings - 1, i + 1);
                float dz = Cavity.RingZ(b) - Cavity.RingZ(a), dr = Cavity.RingRadius(b) - Cavity.RingRadius(a);
                float radius = Cavity.RingRadius(i) + IntoWall;
                for (int s = 0; s < Segments; s++)
                {
                    float angle = MathF.Tau * s / Segments, cos = MathF.Cos(angle), sin = MathF.Sin(angle);
                    Points[i * Segments + s] = new Vector3(cos * radius, sin * radius, Cavity.RingZ(i));
                    Normals[i * Segments + s] = Vector3.Normalize(new Vector3(cos * dz, sin * dz, -dr));
                    if (i + 1 < rings)
                    {
                        int p = i * Segments + s, q = i * Segments + (s + 1) % Segments, r = p + Segments, t = q + Segments;
                        Triangles[n++] = p; Triangles[n++] = q; Triangles[n++] = r;
                        Triangles[n++] = q; Triangles[n++] = t; Triangles[n++] = r;
                    }
                }
            }
        }

        /// <param name="eye">The camera in the bottle's own space.</param>
        /// <returns>False when nothing changed.</returns>
        internal bool Look(Vector3 eye)
        {
            if (Vector3.DistanceSquared(eye, _lastEye) < 1e-6f)
            {
                return false;
            }

            _lastEye = eye;
            for (int i = 0; i < Points.Length; i++)
            {
                Vector3 to = eye - Points[i];
                float facing = Vector3.Dot(to, Normals[i]) / MathF.Max(to.Length(), 1e-5f);
                // the real foot is ribbed and stands outside this hull: an outline there would be a second, false one
                float body = Math.Clamp((Points[i].Z + 0.128f) / 0.02f, 0f, 1f);
                Facing[i] = new Vector2(1f - (1f - Math.Clamp(facing, 0f, 1f)) * body, 0.5f);
            }
            return true;
        }

        /// <summary>The ramp's density, 0 to 1.</summary>
        internal static float Density(float facing)
        {
            float edge = 1f - Math.Clamp(facing, 0f, 1f);
            return edge * edge * (0.6f + 0.4f * edge);
        }

        /// <summary>The ramp's brightness, 0 to 1: a thin dark line at the very rim, a pale band inside it. One of the two
        /// stands out against any background.</summary>
        internal static float Brightness(float facing)
        {
            float t = Math.Clamp((facing - 0.12f) / 0.23f, 0f, 1f);
            return 0.22f + 0.78f * t * t * (3f - 2f * t);
        }
    }
}
