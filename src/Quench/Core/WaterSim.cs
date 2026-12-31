using System;
using System.Numerics;

namespace Quench.Core
{
    /// <summary>How the water moves: the surface is a damped pendulum chasing the pull it feels (gravity minus the bottle's own
    /// acceleration), at the frequency water of this depth sloshes at, with three small standing waves on top.
    /// The acceleration never comes from frame-to-frame differences: 1 mm of jitter would read as a 1 g shove. A second,
    /// smoothly following point is pulled along by the bottle, and the pull on that point is the acceleration.</summary>
    internal sealed class WaterSim
    {
        private const float Gravity = 9.81f;
        private const float Step = 1f / 240f;
        private const float MaxWave = 0.0015f;

        /// <summary>How tightly the smooth point follows, 1/s. Walking and turning come through, camera shake doesn't.</summary>
        private const float Follow = 20f;

        /// <summary>Shoves flatten out towards this, m/s2: the surface leans about 22 degrees, plus the swing past it.</summary>
        private const float MostPull = 4f;

        private const float WaveRate = 34f, WaveDamping = 0.2f;

        private readonly Cavity _cavity;
        private bool _started;
        private Vector3 _position, _smooth, _smoothSpeed, _pull;
        private Vector3 _up = Vector3.UnitY, _upSpeed;
        private Vector3 _wave, _waveSpeed;
        private float _leftOver, _glugPhase;

        /// <summary>The surface's normal, world space, unit length.</summary>
        internal Vector3 Up => _up;

        /// <summary>Heights of the standing waves, metres: X the middle against the rim, Y and Z the two saddle shapes.</summary>
        internal Vector3 Wave => _wave;

        /// <summary>How much is still moving; small enough means the water has come to rest.</summary>
        internal float Unrest { get; private set; }

        internal WaterSim(Cavity cavity)
        {
            _cavity = cavity;
        }

        internal void Reset()
        {
            _started = false;
        }

        /// <param name="centre">Middle of the bottle, world space.</param>
        /// <param name="axis">The bottle's own axis, world space, unit length.</param>
        /// <param name="fill">How full, 0 to 1: shallow water moves slower and calms down sooner.</param>
        /// <param name="strength">1 is real water; 0 keeps the surface level.</param>
        /// <param name="pouring">Water is running out: air glugs back in.</param>
        internal void Advance(Vector3 centre, Vector3 axis, float fill, float dt, float strength, bool pouring)
        {
            // a first frame, a hitch or a jump (teleport, the hands coming out of storage) is not a shove
            if (!_started || dt > 0.1f || Vector3.Distance(centre, _position) > 1f)
            {
                _started = true;
                _position = _smooth = centre;
                _smoothSpeed = _pull = Vector3.Zero;
                _up = Vector3.UnitY;
                _upSpeed = _wave = _waveSpeed = Vector3.Zero;
                _leftOver = 0f;
                Unrest = 1f;
                return;
            }

            if (dt < 1e-5f)
            {
                return;
            }

            // across the body when it stands (1.84 is the first zero of J1'), end to end when it lies down
            float lying = 1f - axis.Y * axis.Y;
            float across = 1.84f / _cavity.BodyRadius, along = MathF.PI / (_cavity.Mouth - _cavity.Bottom);
            float deep = MathF.Max(fill, 0.03f);
            float standing = across * MathF.Tanh(across * deep * _cavity.Depth), flat = along * MathF.Tanh(along * deep * _cavity.LyingDepth);
            float rate = standing + (flat - standing) * lying;
            float empty = 1f - fill;
            float still = strength <= 0.001f ? 1f : _cavity.Damping + 0.25f * empty * empty;
            float upright = 1f - lying;
            Vector3 side = Perpendicular(axis);
            Vector3 other = Vector3.Cross(axis, side);

            Vector3 from = _position, target = _up;
            float before = _leftOver, total = before + dt;
            int steps = (int)(total / Step);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 here = Vector3.Lerp(from, centre, Math.Clamp((i * Step - before) / dt, 0f, 1f));
                Vector3 shove = (here - _smooth) * (Follow * Follow) - _smoothSpeed * (2f * Follow);
                _smoothSpeed += shove * Step;
                _smooth += _smoothSpeed * Step;

                Vector3 pull = shove * (strength / (1f + shove.Length() / MostPull));
                Vector3 jolt = pull - _pull;
                _pull = pull;

                // pushed forward, the water is left behind: it climbs the back wall, so the normal leans forward
                Vector3 felt = new Vector3(pull.X, MathF.Max(Gravity + pull.Y, Gravity * 0.5f), pull.Z);
                float weight = felt.Length();
                target = felt / weight;
                float square = rate * weight;       // the frequency, squared
                _upSpeed += ((target - _up) * square - _upSpeed * (2f * still * MathF.Sqrt(square))) * Step;
                _up += _upSpeed * Step;

                _waveSpeed += new Vector3(jolt.Y, Vector3.Dot(jolt, side), Vector3.Dot(jolt, other)) * (0.006f * upright);
                if (pouring && strength > 0f)
                {
                    _glugPhase = (_glugPhase + Step * MathF.Tau * 4.5f) % MathF.Tau;
                    _waveSpeed.X += MathF.Sin(_glugPhase) * 0.5f * strength * Step;
                }
                _waveSpeed += (_wave * -(WaveRate * WaveRate) - _waveSpeed * (2f * WaveDamping * WaveRate)) * Step;
                _wave += _waveSpeed * Step;
            }
            _leftOver = total - steps * Step;
            _position = centre;

            _up = Vector3.Normalize(_up);
            _upSpeed -= _up * Vector3.Dot(_upSpeed, _up);
            LimitTilt();
            _wave = Vector3.Clamp(_wave, new Vector3(-MaxWave), new Vector3(MaxWave));
            Unrest = Vector3.Distance(_up, target) + _upSpeed.Length() * 0.05f + _wave.Length() * 100f + _pull.Length() * 0.01f;
        }

        /// <summary>The surface never leans past 28 degrees, however hard the bottle is shaken.</summary>
        private void LimitTilt()
        {
            const float lowest = 0.8829f;
            if (_up.Y >= lowest)
            {
                return;
            }

            float flat = MathF.Sqrt(_up.X * _up.X + _up.Z * _up.Z);
            float scale = flat > 1e-6f ? MathF.Sqrt(1f - lowest * lowest) / flat : 0f;
            _up = Vector3.Normalize(new Vector3(_up.X * scale, lowest, _up.Z * scale));
            _upSpeed *= 0.5f;
        }

        private static Vector3 Perpendicular(Vector3 v) =>
            Vector3.Normalize(Vector3.Cross(v, MathF.Abs(v.X) < 0.8f ? Vector3.UnitX : Vector3.UnitZ));
    }
}
