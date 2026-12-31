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

        /// <summary>In the drink animation the bottle passes the horizontal and reaches the mouth here.</summary>
        private const float Tipped = 2.5f, AtMouth = 2.75f;

        /// <summary>Empty this long before the game ends the drink.</summary>
        private const float Early = 0.15f;

        /// <summary>The smallest sip still takes this long.</summary>
        private const float Shortest = 0.25f;

        /// <summary>The game takes water every 0.4 s. Longer without, and the drink was broken off.</summary>
        private const float Broken = 0.6f;

        /// <summary>The level never runs further ahead of the item than this: a step of 0.4 s, and a bit.</summary>
        private const float MostAhead = 0.2f;

        private bool _planned, _dropped, _running, _tipped, _raised;
        private float _target, _end, _time, _last, _sinceDrop;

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
            _dropped = _running = _tipped = _raised = false;
            _time = _sinceDrop = 0f;
            Shown = _last = now;
            _target = now - amount;
            _end = MathF.Max(Delay + useTime * amount - Early, AtMouth + Shortest);
        }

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

            bool finished = _dropped && actual <= _target + 0.0005f;
            _tipped |= _time >= Tipped && axisUp < 0.09f;
            _raised |= _tipped && axisUp > 0.35f;
            bool broken = _dropped && !finished && (_raised || _sinceDrop > Broken);
            float gap = Shown - (broken ? actual : _target);
            if (gap <= 0f)
            {
                Pouring = false;
                return;
            }

            // looking at your feet the bottle never passes the horizontal: then the clock decides
            _running |= broken || _tipped || (_dropped && _time >= AtMouth);
            Pouring = _running && !(_dropped && !finished && actual - Shown > MostAhead);
            if (Pouring)
            {
                float left = finished || broken ? 0f : _end - _time;
                float speed = MathF.Max(gap / MathF.Max(left, 0.06f), 0.1f);
                Shown -= MathF.Min(gap, speed * dt);
            }
        }
    }
}
