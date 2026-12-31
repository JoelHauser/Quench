using System;
using System.Numerics;

namespace Quench.Core
{
    /// <summary>The underside of the Aquamari's collar, which the game never modelled: with a clear body you would look up
    /// through it and out of the cap. A disc in the neck, facing down, drawn with the label's material. In the bottle's own
    /// space, from its base. (The print on the far side, seen from behind, was tried too: it only muddles the near one.)</summary>
    internal static class InsideMesh
    {
        private const int Segments = 32;

        /// <summary>Over the water's highest point, inside the neck.</summary>
        private const float Height = 0.1790f, Radius = 0.0268f;

        /// <summary>A spot of black rubber in the bottle's texture.</summary>
        private static readonly Vector2 Rubber = new Vector2(0.43f, 0.194f);

        internal static readonly Vector3[] Points = new Vector3[Segments + 1];
        internal static readonly Vector3[] Normals = new Vector3[Segments + 1];
        internal static readonly Vector4[] Tangents = new Vector4[Segments + 1];
        internal static readonly Vector2[] Uv = new Vector2[Segments + 1];
        internal static readonly int[] Triangles = new int[Segments * 3];

        static InsideMesh()
        {
            for (int s = 0; s <= Segments; s++)
            {
                float angle = MathF.Tau * s / Segments, radius = s == Segments ? 0f : Radius;      // the last is the middle
                Points[s] = new Vector3(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius, Height);
                Normals[s] = -Vector3.UnitZ;
                Tangents[s] = new Vector4(1f, 0f, 0f, 1f);
                Uv[s] = Rubber;
                if (s < Segments)
                {
                    Triangles[s * 3] = Segments;
                    Triangles[s * 3 + 1] = (s + 1) % Segments;
                    Triangles[s * 3 + 2] = s;
                }
            }
        }
    }
}
