using System;
using System.Numerics;

namespace Quench.Core
{
    /// <summary>The inside of the vanilla bottle: a surface of revolution around local Z (the mouth is +Z), measured from the
    /// game's own double-walled model (tools/measure_cavity.py). Metres. Where the ribbed foot isn't round it follows the
    /// narrowest point, so the water never pokes through the plastic.</summary>
    internal static class Cavity
    {
        /// <summary>Kept between the water and the plastic, so the two never flicker against each other.</summary>
        private const float Gap = 0.0005f;

        // z, inner radius
        private static readonly float[] Wall =
        {
            -0.1455f, 0.0210f, -0.1425f, 0.0248f, -0.1375f, 0.0285f, -0.1325f, 0.0322f, -0.1275f, 0.0366f,
            -0.1225f, 0.0408f, -0.1175f, 0.0428f, -0.1100f, 0.0436f, -0.1000f, 0.0442f, -0.0800f, 0.0440f,
            -0.0650f, 0.0431f, -0.0500f, 0.0423f, -0.0250f, 0.0424f,  0.0000f, 0.0424f,  0.0250f, 0.0424f,
             0.0400f, 0.0436f,  0.0550f, 0.0447f,  0.0650f, 0.0445f,  0.0750f, 0.0433f,  0.0850f, 0.0412f,
             0.0950f, 0.0380f,  0.1050f, 0.0334f,  0.1100f, 0.0305f,  0.1150f, 0.0268f,  0.1200f, 0.0226f,
             0.1250f, 0.0179f,  0.1300f, 0.0162f,  0.1450f, 0.0160f,  0.1590f, 0.0159f,
        };

        internal static readonly int Rings = Wall.Length / 2;
        internal static readonly float Bottom = Wall[0];
        internal static readonly float Mouth = Wall[Wall.Length - 2];

        /// <summary>Radius the first sloshing mode is worked out for.</summary>
        internal const float BodyRadius = 0.0435f;

        private const int Slices = 96;
        private static readonly float[] SliceZ = new float[Slices];
        private static readonly float[] SliceR = new float[Slices];
        private static readonly float SliceHeight;

        internal static readonly float Volume;

        static Cavity()
        {
            SliceHeight = (Mouth - Bottom) / Slices;
            for (int i = 0; i < Slices; i++)
            {
                SliceZ[i] = Bottom + (i + 0.5f) * SliceHeight;
                SliceR[i] = RadiusAt(SliceZ[i]);
                Volume += MathF.PI * SliceR[i] * SliceR[i] * SliceHeight;
            }
        }

        internal static float RingZ(int ring) => Wall[ring * 2];

        internal static float RingRadius(int ring) => Wall[ring * 2 + 1] - Gap;

        internal static float RadiusAt(float z)
        {
            if (z <= Bottom) return RingRadius(0);
            for (int i = 1; i < Rings; i++)
            {
                if (z > RingZ(i)) continue;
                float t = (z - RingZ(i - 1)) / (RingZ(i) - RingZ(i - 1));
                return RingRadius(i - 1) + (RingRadius(i) - RingRadius(i - 1)) * t;
            }
            return RingRadius(Rings - 1);
        }

        /// <summary>Volume below the plane up·p = height.</summary>
        internal static float VolumeBelow(Vector3 up, float height)
        {
            float side = MathF.Sqrt(up.X * up.X + up.Y * up.Y);
            float volume = 0f;
            for (int i = 0; i < Slices; i++)
            {
                float r = SliceR[i];
                float rest = height - up.Z * SliceZ[i];
                if (rest >= side * r)
                {
                    volume += MathF.PI * r * r;
                }
                else if (rest > -side * r)
                {
                    float x = rest / side;
                    volume += r * r * (MathF.PI - MathF.Acos(Math.Clamp(x / r, -1f, 1f))) + x * MathF.Sqrt(MathF.Max(0f, r * r - x * x));
                }
            }
            return volume * SliceHeight;
        }

        /// <summary>Where the surface sits for this much water: the plane up·p = result has the volume below it.</summary>
        internal static float HeightFor(Vector3 up, float volume)
        {
            float low = -0.2f, high = 0.2f;
            for (int i = 0; i < 18; i++)
            {
                float middle = (low + high) * 0.5f;
                if (VolumeBelow(up, middle) < volume) low = middle; else high = middle;
            }
            return (low + high) * 0.5f;
        }
    }
}
