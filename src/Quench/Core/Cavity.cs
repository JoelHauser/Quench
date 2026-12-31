using System;
using System.Numerics;

namespace Quench.Core
{
    /// <summary>The inside of a vanilla bottle, around local Z (the mouth is +Z), measured from the game's own model
    /// (tools/measure_cavity.py, measure_canister.py). Metres. Bottles are round; the canister has a radius per direction. Where the bottle isn't round it follows the narrowest point, so
    /// the water never pokes through the plastic.</summary>
    internal sealed class Cavity
    {
        /// <summary>Kept between the water and the plastic, so the two never flicker against each other.</summary>
        private readonly float Gap;

        /// <summary>The 0.6 l water bottle. Its model is double-walled, so this is the real inner wall.</summary>
        internal static readonly Cavity Water = new Cavity(new[]
        {   // z, inner radius
            -0.1455f, 0.0210f, -0.1425f, 0.0248f, -0.1375f, 0.0285f, -0.1325f, 0.0322f, -0.1275f, 0.0366f,
            -0.1225f, 0.0408f, -0.1175f, 0.0428f, -0.1100f, 0.0436f, -0.1000f, 0.0442f, -0.0800f, 0.0440f,
            -0.0650f, 0.0431f, -0.0500f, 0.0423f, -0.0250f, 0.0424f,  0.0000f, 0.0424f,  0.0250f, 0.0424f,
             0.0400f, 0.0436f,  0.0550f, 0.0447f,  0.0650f, 0.0445f,  0.0750f, 0.0433f,  0.0850f, 0.0412f,
             0.0950f, 0.0380f,  0.1050f, 0.0334f,  0.1100f, 0.0305f,  0.1150f, 0.0268f,  0.1200f, 0.0226f,
             0.1250f, 0.0179f,  0.1300f, 0.0162f,  0.1450f, 0.0160f,  0.1590f, 0.0159f,
        }, bodyRadius: 0.0435f, depth: 0.24f, lyingDepth: 0.08f, middle: 0f, foot: -0.128f, footBlend: 0.02f, dentFrom: 1f, dentTo: 1f);

        /// <summary>The Aquamari, from its base (as it is in the hands). Its model has one wall: 1.2 mm is taken off that. The
        /// grip above 0.13 is dented on one side only, and the neck goes on into the collar.</summary>
        internal static readonly Cavity Aquamari = new Cavity(new[]
        {
            0.0018f, 0.0278f, 0.0045f, 0.0295f, 0.0082f, 0.0316f, 0.0200f, 0.0316f, 0.0320f, 0.0316f,
            0.0440f, 0.0316f, 0.0540f, 0.0316f, 0.0630f, 0.0315f, 0.0750f, 0.0313f, 0.0870f, 0.0311f,
            0.0980f, 0.0309f, 0.1087f, 0.0307f, 0.1200f, 0.0302f, 0.1300f, 0.0297f, 0.1400f, 0.0295f,
            0.1480f, 0.0295f, 0.1560f, 0.0301f, 0.1620f, 0.0308f, 0.1660f, 0.0305f, 0.1710f, 0.0299f,
            0.1745f, 0.0279f, 0.1780f, 0.0259f,
        }, bodyRadius: 0.0312f, depth: 0.16f, lyingDepth: 0.06f, middle: 0.09f, foot: 0.006f, footBlend: 0.006f, dentFrom: 0.134f, dentTo: 0.160f);

        /// <summary>The purified water canister: a box with its corners off, sloping down to the handle. Seen from an axis nearer
        /// the spout: per height the distance to the wall in 21 directions, from the front (-Y) over +X to the back; the other
        /// side is the same.</summary>
        internal static readonly Cavity Canister = new Cavity(new[]
        {
            -0.1745f, 0.0813f, 0.0816f, 0.0838f, 0.0883f, 0.0932f, 0.0928f, 0.0890f, 0.0820f, 0.0776f, 0.0755f, 0.0752f,
                0.0755f, 0.0776f, 0.0820f, 0.0890f, 0.1003f, 0.1179f, 0.1476f, 0.1704f, 0.1678f, 0.1671f,
            -0.1635f, 0.0890f, 0.0893f, 0.0917f, 0.0967f, 0.1009f, 0.1005f, 0.0946f, 0.0871f, 0.0825f, 0.0803f, 0.0800f,
                0.0803f, 0.0825f, 0.0871f, 0.0946f, 0.1065f, 0.1253f, 0.1568f, 0.1790f, 0.1755f, 0.1748f,
            -0.1510f, 0.0978f, 0.0981f, 0.1007f, 0.1062f, 0.1097f, 0.1092f, 0.1010f, 0.0929f, 0.0881f, 0.0857f, 0.0854f,
                0.0857f, 0.0881f, 0.0929f, 0.1010f, 0.1136f, 0.1337f, 0.1672f, 0.1888f, 0.1842f, 0.1835f,
            -0.1385f, 0.1045f, 0.1049f, 0.1077f, 0.1135f, 0.1163f, 0.1158f, 0.1058f, 0.0974f, 0.0923f, 0.0899f, 0.0895f,
                0.0899f, 0.0923f, 0.0974f, 0.1058f, 0.1191f, 0.1401f, 0.1752f, 0.1960f, 0.1909f, 0.1902f,
            -0.1260f, 0.1054f, 0.1058f, 0.1086f, 0.1145f, 0.1173f, 0.1167f, 0.1065f, 0.0980f, 0.0929f, 0.0904f, 0.0901f,
                0.0904f, 0.0929f, 0.0980f, 0.1065f, 0.1198f, 0.1410f, 0.1763f, 0.1969f, 0.1918f, 0.1911f,
            -0.0800f, 0.1054f, 0.1058f, 0.1086f, 0.1145f, 0.1173f, 0.1167f, 0.1065f, 0.0980f, 0.0929f, 0.0904f, 0.0901f,
                0.0904f, 0.0929f, 0.0980f, 0.1065f, 0.1198f, 0.1410f, 0.1763f, 0.1969f, 0.1918f, 0.1911f,
            -0.0300f, 0.1054f, 0.1058f, 0.1086f, 0.1145f, 0.1173f, 0.1167f, 0.1065f, 0.0980f, 0.0929f, 0.0904f, 0.0901f,
                0.0904f, 0.0929f, 0.0980f, 0.1065f, 0.1198f, 0.1410f, 0.1763f, 0.1969f, 0.1918f, 0.1911f,
            0.0200f, 0.1054f, 0.1058f, 0.1086f, 0.1145f, 0.1173f, 0.1167f, 0.1065f, 0.0980f, 0.0929f, 0.0904f, 0.0901f,
                0.0904f, 0.0929f, 0.0980f, 0.1065f, 0.1198f, 0.1410f, 0.1763f, 0.1969f, 0.1918f, 0.1911f,
            0.0490f, 0.1054f, 0.1058f, 0.1086f, 0.1145f, 0.1173f, 0.1167f, 0.1065f, 0.0980f, 0.0929f, 0.0904f, 0.0901f,
                0.0904f, 0.0929f, 0.0980f, 0.1065f, 0.1198f, 0.1410f, 0.1763f, 0.1969f, 0.1918f, 0.1911f,
            0.0615f, 0.1024f, 0.1028f, 0.1056f, 0.1113f, 0.1114f, 0.1109f, 0.1000f, 0.0920f, 0.0872f, 0.0849f, 0.0846f,
                0.0849f, 0.0872f, 0.0920f, 0.1000f, 0.1126f, 0.1324f, 0.1657f, 0.1763f, 0.1718f, 0.1711f,
            0.0740f, 0.0992f, 0.0996f, 0.1023f, 0.1078f, 0.1050f, 0.1046f, 0.0930f, 0.0856f, 0.0812f, 0.0791f, 0.0787f,
                0.0791f, 0.0812f, 0.0857f, 0.0931f, 0.1048f, 0.1233f, 0.1457f, 0.1542f, 0.1502f, 0.1497f,
            0.0865f, 0.0960f, 0.0964f, 0.0990f, 0.1014f, 0.0987f, 0.0970f, 0.0861f, 0.0793f, 0.0751f, 0.0732f, 0.0729f,
                0.0732f, 0.0751f, 0.0793f, 0.0862f, 0.0970f, 0.1142f, 0.1256f, 0.1322f, 0.1287f, 0.1282f,
            0.0990f, 0.0928f, 0.0932f, 0.0957f, 0.0949f, 0.0924f, 0.0892f, 0.0793f, 0.0729f, 0.0691f, 0.0673f, 0.0670f,
                0.0673f, 0.0691f, 0.0729f, 0.0793f, 0.0893f, 0.1030f, 0.1056f, 0.1101f, 0.1072f, 0.1068f,
            0.1115f, 0.0897f, 0.0900f, 0.0924f, 0.0883f, 0.0860f, 0.0815f, 0.0723f, 0.0665f, 0.0630f, 0.0614f, 0.0611f,
                0.0614f, 0.0630f, 0.0665f, 0.0723f, 0.0815f, 0.0835f, 0.0855f, 0.0880f, 0.0856f, 0.0853f,
            0.1160f, 0.0885f, 0.0888f, 0.0907f, 0.0860f, 0.0837f, 0.0787f, 0.0699f, 0.0642f, 0.0609f, 0.0592f, 0.0590f,
                0.0592f, 0.0609f, 0.0642f, 0.0699f, 0.0762f, 0.0764f, 0.0783f, 0.0800f, 0.0779f, 0.0776f,
        }, bodyRadius: 0.11f, depth: 0.28f, lyingDepth: 0.17f, middle: 0f, foot: float.MinValue, footBlend: 1f, dentFrom: 1f, dentTo: 1f, half: 20, axis: -0.045f, slices: 40, damping: 0.45f, gap: 0.0015f);

        // z, then the radius: one, or one per direction
        private readonly float[] Wall;
        private readonly int _stride, _half;

        /// <summary>Y of the middle axis.</summary>
        internal readonly float Axis;

        /// <summary>One radius all round.</summary>
        internal bool Round => _half == 0;

        internal readonly int Rings;
        internal readonly float Bottom, Mouth;

        /// <summary>For the sloshing: the body's radius, how deep a full bottle is standing and lying.</summary>
        internal readonly float BodyRadius, Depth, LyingDepth;

        /// <summary>Part of critical damping: a swing or two and it is calm. More for a big, slow body of water.</summary>
        internal readonly float Damping;

        /// <summary>The height the bottle's movement is taken at.</summary>
        internal readonly float Middle;

        private readonly int Slices;
        private readonly float[] SliceZ;
        private readonly float[] SliceR;        // the widest, when it isn't round
        private readonly float[] SliceArea;
        private readonly Vector2[] SliceEdge;    // the outline of each slice, when it isn't round
        private const int Around = 40;
        private readonly float SliceHeight;
        private readonly float _foot, _footBlend, _dentFrom, _dentTo;

        internal readonly float Volume;

        private Cavity(float[] wall, float bodyRadius, float depth, float lyingDepth, float middle, float foot, float footBlend, float dentFrom, float dentTo, int half = 0, float axis = 0f, int slices = 96, float damping = 0.21f, float gap = 0.0005f)
        {
            Gap = gap;
            Damping = damping;
            Wall = wall;
            _half = half;
            _stride = half + 2;
            Axis = axis;
            Slices = slices;
            SliceZ = new float[slices];
            SliceR = new float[slices];
            SliceArea = new float[slices];
            SliceEdge = Round ? null : new Vector2[slices * Around];
            Rings = wall.Length / _stride;
            Bottom = wall[0];
            Mouth = wall[wall.Length - _stride];
            BodyRadius = bodyRadius;
            Depth = depth;
            LyingDepth = lyingDepth;
            Middle = middle;
            _foot = foot;
            _footBlend = footBlend;
            _dentFrom = dentFrom;
            _dentTo = dentTo;
            SliceHeight = (Mouth - Bottom) / Slices;
            for (int i = 0; i < Slices; i++)
            {
                SliceZ[i] = Bottom + (i + 0.5f) * SliceHeight;
                if (Round)
                {
                    SliceR[i] = RadiusAt(SliceZ[i]);
                    SliceArea[i] = MathF.PI * SliceR[i] * SliceR[i];
                }
                else
                {
                    for (int s = 0; s < Around; s++)
                    {
                        float angle = MathF.Tau * s / Around, r = RadiusAt(SliceZ[i], angle);
                        SliceEdge[i * Around + s] = new Vector2(MathF.Cos(angle) * r, MathF.Sin(angle) * r + axis);
                        SliceR[i] = MathF.Max(SliceR[i], r);
                    }
                    SliceArea[i] = AreaUnder(i, default, 1f);
                }
                Volume += SliceArea[i] * SliceHeight;
            }
        }

        /// <summary>How well this shape stands for the bottle's outline at a height, 0 to 1. Where the real one isn't round and
        /// stands outside it (a ribbed foot, a dent), an outline here would be a second, false one; and a foot that curves in
        /// would be one dark ring.</summary>
        internal float OutlineAt(float z) => MathF.Min(Math.Clamp((z - _foot) / _footBlend, 0f, 1f), Math.Clamp(MathF.Max(z - _dentTo, _dentFrom - z) / 0.006f, 0f, 1f));

        internal float RingZ(int ring) => Wall[ring * _stride];

        internal float RingRadius(int ring, float angle = 0f)
        {
            if (Round) return Wall[ring * 2 + 1] - Gap;
            // from the front, either way round
            float at = (angle / MathF.PI + 0.5f) * _half;
            at -= MathF.Floor(at / (2 * _half)) * 2 * _half;
            if (at > _half) at = 2 * _half - at;
            int i = Math.Min((int)at, _half - 1), from = ring * _stride + 1 + i;
            return Wall[from] + (Wall[from + 1] - Wall[from]) * (at - i) - Gap;
        }

        internal Vector3 RingPoint(int ring, float angle)
        {
            float radius = RingRadius(ring, angle);
            return new Vector3(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius + Axis, RingZ(ring));
        }

        internal float RadiusAt(float z, float angle = 0f)
        {
            if (z <= Bottom) return RingRadius(0, angle);
            for (int i = 1; i < Rings; i++)
            {
                if (z > RingZ(i)) continue;
                float t = (z - RingZ(i - 1)) / (RingZ(i) - RingZ(i - 1));
                return RingRadius(i - 1, angle) + (RingRadius(i, angle) - RingRadius(i - 1, angle)) * t;
            }
            return RingRadius(Rings - 1, angle);
        }

        /// <summary>Volume below the plane up·p = height.</summary>
        internal float VolumeBelow(Vector3 up, float height)
        {
            float side = MathF.Sqrt(up.X * up.X + up.Y * up.Y);
            float volume = 0f;
            for (int i = 0; i < Slices; i++)
            {
                float r = SliceR[i];
                float rest = height - up.Z * SliceZ[i] - up.Y * Axis;
                if (rest >= side * r)
                {
                    volume += SliceArea[i];
                }
                else if (rest > -side * r && !Round)
                {
                    volume += AreaUnder(i, new Vector2(up.X, up.Y), rest + up.Y * Axis);
                }
                else if (rest > -side * r)
                {
                    float x = rest / side;
                    volume += r * r * (MathF.PI - MathF.Acos(Math.Clamp(x / r, -1f, 1f))) + x * MathF.Sqrt(MathF.Max(0f, r * r - x * x));
                }
            }
            return volume * SliceHeight;
        }

        /// <summary>The part of a slice where side·p is under the limit.</summary>
        private float AreaUnder(int slice, Vector2 side, float limit)
        {
            float twice = 0f;
            Vector2 first = default, last = default;
            bool any = false;
            void Add(Vector2 p)
            {
                if (any) twice += last.X * p.Y - last.Y * p.X; else first = p;
                any = true;
                last = p;
            }

            int start = slice * Around;
            Vector2 a = SliceEdge[start + Around - 1];
            float overA = Vector2.Dot(side, a) - limit;
            for (int s = 0; s < Around; s++)
            {
                Vector2 b = SliceEdge[start + s];
                float overB = Vector2.Dot(side, b) - limit;
                if (overA < 0f != overB < 0f) Add(Vector2.Lerp(a, b, overA / (overA - overB)));
                if (overB < 0f) Add(b);
                a = b;
                overA = overB;
            }
            if (any) Add(first);
            return twice * 0.5f;
        }

        /// <summary>Where the surface sits for this much water: the plane up·p = result has the volume below it.</summary>
        internal float HeightFor(Vector3 up, float volume)
        {
            float low = -0.3f, high = 0.3f;
            for (int i = 0; i < 19; i++)
            {
                float middle = (low + high) * 0.5f;
                if (VolumeBelow(up, middle) < volume) low = middle; else high = middle;
            }
            return (low + high) * 0.5f;
        }
    }
}
