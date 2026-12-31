using System;

namespace Quench.Core
{
    /// <summary>How full the bottle looks. The game takes the water off the item in steps of 0.4 s, starts before the bottle is
    /// at the mouth, and lowers it the moment the last step is taken. Following those steps always ends late, with water left.
    /// So a drink is planned: how much goes and when it ends are known at the start, and the level runs down evenly, from
    /// the bottle being tipped until just before it is lowered.</summary>
    internal sealed class WaterLevel
    {
        /// <summary>The game's DrinkStartDelay: when it starts taking water, from the bottle coming into the hands.</summary>
        private const float Delay = 2f;

        /// <summary>What a bottle's drink animation does.</summary>
        internal sealed class Motion
        {
            /// <summary>Seconds: tipped far enough to pour, and at the mouth.</summary>
            internal float Tipped, AtMouth;

            /// <summary>The axis' world-up part under which it counts as tipped, and over which it is lowered again.</summary>
            internal float TippedUnder, RaisedOver;

            /// <summary>The level never runs further ahead of the item than this: a step of 0.4 s, and a bit.</summary>
            internal float MostAhead;

            /// <summary>Used up whole: broken off, the item is gone, but the water shouldn't vanish while it is lowered.</summary>
            internal bool OneUse;

            /// <summary>Poured down the throat: it passes the horizontal.</summary>
            internal static readonly Motion Water = new Motion { Tipped = 2.5f, AtMouth = 2.75f, TippedUnder = 0.09f, RaisedOver = 0.35f, MostAhead = 0.2f };

            /// <summary>Sucked through a spout: never past 78 degrees, so looking up or down a little says nothing about it
            /// being lowered. A drink broken off shows in the steps alone, so the level stays closer to them: it starts when
            /// the game does, a moment after the spout is at the mouth.</summary>
            internal static readonly Motion Aquamari = new Motion { Tipped = 1.95f, AtMouth = 2f, TippedUnder = 0.36f, RaisedOver = 2f, MostAhead = 0.17f };

            /// <summary>The canister: cap off first, tipped to the mouth at 3.6 s, then one long drink.</summary>
            internal static readonly Motion Canister = new Motion { Tipped = 3.5f, AtMouth = 3.6f, TippedUnder = 0.6f, RaisedOver = 2f, MostAhead = 0.2f, OneUse = true };
        }

        /// <summary>Empty this long before the game ends the drink.</summary>
        private const float Early = 0.15f;

        /// <summary>The smallest sip still takes this long.</summary>
        private const float Shortest = 0.25f;

        /// <summary>Of a full bottle, per second: so that the last drop does run out. Under the canister's own pace (13 s).</summary>
        private const float Slowest = 0.03f;

        /// <summary>The game takes water every 0.4 s. Longer without, and the drink was broken off.</summary>
        private const float Broken = 0.6f;

        private readonly Motion _motion;
        private bool _planned, _dropped, _running, _tipped, _raised, _stopped;
        private float _target, _end, _time, _last, _sinceDrop;

        internal WaterLevel(Motion motion)
        {
            _motion = motion;
        }

        /// <summary>0 to 1.</summary>
        internal float Shown { get; private set; }

        internal bool Pouring { get; private set; }

        /// <param name="now">What the item holds, 0 to 1.</param>
        /// <param name="amount">What will be drunk, in the same measure.</param>
        /// <param name="useTime">Seconds the game takes for a full bottle.</param>
        internal void Plan(float now, float amount, float useTime)
        {
            now = Math.Clamp(now, 0f, 1f);
            amount = Math.Clamp(amount, 0f, now);
            _planned = true;
            _dropped = _running = _tipped = _raised = _stopped = false;
            _time = _sinceDrop = 0f;
            Shown = _last = now;
            _target = now - amount;
            _end = MathF.Max(Delay + useTime * amount - Early, _motion.AtMouth + Shortest);
        }

        /// <summary>The player stops here: no more runs out, and the item is brought to what shows.</summary>
        internal void Stop() => _stopped = true;

        /// <param name="actual">What the item holds, 0 to 1.</param>
        /// <param name="axisUp">World-up part of the bottle's axis: 1 upright, 0 lying, -1 upside down.</param>
        internal void Advance(float actual, float axisUp, float dt)
        {
            actual = Math.Clamp(actual, 0f, 1f);
            if (!_planned)
            {
                Shown = actual;
                return;
            }

            _time += dt;
            _sinceDrop += dt;
            if (actual < _last - 0.0001f)
            {
                _dropped = true;
                _sinceDrop = 0f;
            }
            _last = actual;

            _stopped |= _motion.OneUse && actual <= 0f && _time < _end - 0.1f;
            if (_stopped)
            {
                // the item holds whole units, so there can be a last drop between the two
                Pouring = false;
                if (!_motion.OneUse && Shown > actual)
                {
                    Shown = MathF.Max(actual, Shown - 0.4f * dt);
                }
                return;
            }

            bool finished = _dropped && actual <= _target + 0.0005f;
            _tipped |= _time >= _motion.Tipped && axisUp < _motion.TippedUnder;
            _raised |= _tipped && axisUp > _motion.RaisedOver;
            bool broken = _dropped && !finished && (_raised || _sinceDrop > Broken);
            float gap = Shown - (broken ? actual : _target);
            if (gap <= 0f)
            {
                Pouring = false;
                return;
            }

            // looking at your feet the bottle never passes the horizontal: then the clock decides
            _running |= broken || _tipped || (_dropped && _time >= _motion.AtMouth);
            Pouring = _running && !(_dropped && !finished && actual - Shown > _motion.MostAhead);
            if (Pouring)
            {
                float left = finished || broken ? 0f : _end - _time;
                float speed = MathF.Max(gap / MathF.Max(left, 0.06f), Slowest);
                Shown -= MathF.Min(gap, speed * dt);
            }
        }
    }
}
