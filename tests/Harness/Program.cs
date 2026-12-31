using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Quench.Core;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int failed = 0;
void Check(string what, bool ok, string detail) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}: {detail}"); if (!ok) failed++; }

static double Solid(Vector3[] v, int[] t, int n) { double s = 0; for (int i = 0; i < n; i += 3) s += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]])) / 6.0; return s; }
static Vector3 Any(Random r) { while (true) { var v = new Vector3(r.NextSingle() * 2 - 1, r.NextSingle() * 2 - 1, r.NextSingle() * 2 - 1); float l = v.Length(); if (l > .05f && l < 1) return v / l; } }

var random = new Random(5);
Console.WriteLine($"cavity {Cavity.Volume * 1e6:0} ml");
{   // the height really holds the volume
    double worst = 0;
    for (int i = 0; i < 3000; i++) { var up = Any(random); float vol = Cavity.Volume * random.NextSingle(); worst = Math.Max(worst, Math.Abs(Cavity.VolumeBelow(up, Cavity.HeightFor(up, vol)) - vol) / Cavity.Volume); }
    Check("height for volume", worst < 0.002, $"worst error {worst:P3}");
}
{   // closed, right way round, right volume, inside the bottle, at any angle, fill and wave
    var m = new WaterMesh(); double worstVol = 0, worstOut = 0, meanVol = 0; int open = 0, bad = 0, n = 0; string at = "", atOut = ""; var past = new int[6];
    double meshFull = 0;
    m.Build(Vector3.UnitZ, 1f, Vector3.Zero); meshFull = Solid(m.Wall, m.WallTriangles, m.WallIndexCount);
    for (int i = 0; i < 6000; i++)
    {
        var up = i < 400 ? Vector3.Normalize(Any(random) * .05f + (i % 2 == 0 ? Vector3.UnitZ : Vector3.UnitX)) : Any(random);
        float fill = 0.01f + 0.97f * random.NextSingle(); float h = Cavity.HeightFor(up, fill * Cavity.Volume);
        var wave = i % 3 == 0 ? Vector3.Zero : new Vector3(random.NextSingle() - .5f, random.NextSingle() - .5f, random.NextSingle() - .5f) * .006f;
        if (!m.Build(up, h, wave)) { bad++; continue; }
        n++;
        for (int k = 0; k < m.WallIndexCount; k++) if (!float.IsFinite(m.Wall[m.WallTriangles[k]].X)) bad++;
        // volume = wall + top side of the surface (every other triangle)
        var top = new List<int>(); for (int k = 0; k < m.SurfaceIndexCount; k += 6) { top.Add(m.SurfaceTriangles[k]); top.Add(m.SurfaceTriangles[k + 1]); top.Add(m.SurfaceTriangles[k + 2]); }
        double vol = Solid(m.Wall, m.WallTriangles, m.WallIndexCount) + Solid(m.Surface, top.ToArray(), top.Count);
        double err = Math.Abs(vol / meshFull - fill); meanVol += err; if (err > worstVol) { worstVol = err; at = $"up {up} fill {fill:0.00} wave {wave * 1000}"; }
        var spots = new List<Vector3>(); for (int k = 0; k < top.Count; k += 3) { Vector3 a = m.Surface[top[k]], b = m.Surface[top[k + 1]], c = m.Surface[top[k + 2]]; spots.Add(a); spots.Add(b); spots.Add((b + c) / 2); spots.Add((a + b + c) / 3); }
        double here = 0; foreach (var p in spots) { if (!float.IsFinite(p.X)) { bad++; continue; } double o = Math.Max(MathF.Sqrt(p.X * p.X + p.Y * p.Y) - Cavity.RadiusAt(p.Z), Math.Max(p.Z - Cavity.Mouth, Cavity.Bottom - p.Z)); here = Math.Max(here, o); worstOut = Math.Max(worstOut, o); if (o >= worstOut) atOut = $"up {up} fill {fill:0.00} at r {MathF.Sqrt(p.X * p.X + p.Y * p.Y) * 1000:0.0} z {p.Z * 1000:0}"; }
        past[(int)Math.Clamp(here * 1000, 0, 5)]++;
        // every edge of the closed shape is used once each way (positions, not indices)
        if (i % 20 == 0)
        {
            var edges = new Dictionary<(int, int, int, int, int, int), int>();
            (int, int, int) K(Vector3 p) => ((int)MathF.Round(p.X * 2e5f), (int)MathF.Round(p.Y * 2e5f), (int)MathF.Round(p.Z * 2e5f));
            void Add(Vector3 p, Vector3 q) { var a = K(p); var b = K(q); if (a == b) return; var k1 = (a.Item1, a.Item2, a.Item3, b.Item1, b.Item2, b.Item3); var k2 = (b.Item1, b.Item2, b.Item3, a.Item1, a.Item2, a.Item3); if (edges.TryGetValue(k2, out int c) && c > 0) edges[k2] = c - 1; else edges[k1] = edges.GetValueOrDefault(k1) + 1; }
            for (int k = 0; k < m.WallIndexCount; k += 3) for (int e = 0; e < 3; e++) Add(m.Wall[m.WallTriangles[k + e]], m.Wall[m.WallTriangles[k + (e + 1) % 3]]);
            for (int k = 0; k < top.Count; k += 3) for (int e = 0; e < 3; e++) Add(m.Surface[top[k + e]], m.Surface[top[k + (e + 1) % 3]]);
            if (edges.Values.Sum() > 6) open++;
        }
    }
    Check("mesh volume", meshFull > 0 && worstVol < 0.02, $"mean {meanVol / n:P2}, worst {worstVol:P2} ({at})");
    Check("surface stays inside the plastic", worstOut < 0.0019, $"worst {worstOut * 1000:0.00} mm past the cavity (plastic is 1.4 mm + 0.5 mm gap); {atOut}; shapes by mm past: {string.Join(' ', past)}");
    Check("no holes", open <= 3, $"{open} of 300 shapes with open edges"); Check("no bad numbers", bad == 0, $"{bad}");
}
{   // faces the way the game draws: cross(b - a, c - a) along the normal, as in the vanilla bottle's own mesh
    var m = new WaterMesh(); int wrong = 0, all = 0;
    void Faces(Vector3[] v, Vector3[] n, int[] t, int count) { for (int k = 0; k < count; k += 3) { var x = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]); if (x.Length() < 1e-9f) continue; all++; if (Vector3.Dot(x, n[t[k]] + n[t[k + 1]] + n[t[k + 2]]) <= 0) wrong++; } }
    for (int i = 0; i < 300; i++) { var up = Any(random); m.Build(up, Cavity.HeightFor(up, (.03f + .9f * random.NextSingle()) * Cavity.Volume), Vector3.Zero); Faces(m.Wall, m.WallNormals, m.WallTriangles, m.WallIndexCount); Faces(m.Surface, m.SurfaceNormals, m.SurfaceTriangles, m.SurfaceIndexCount); }
    Check("faces point outwards", wrong < all * .002, $"{wrong} of {all} the wrong way round");
}
{   // physics
    var s = new WaterSim(); float dt = 1 / 60f; Vector3 c = Vector3.Zero; for (int i = 0; i < 200; i++) s.Advance(c, Vector3.UnitY, 1, dt, 1, false);
    Check("still water is level", (s.Up - Vector3.UnitY).Length() < 1e-4 && s.Unrest < 1e-3, $"{s.Up}");
    float v = 0; Vector3 most = s.Up; for (int i = 0; i < 12; i++) { v += 4 * dt; c.X += v * dt; s.Advance(c, Vector3.UnitY, 1, dt, 1, false); if (s.Up.X > most.X) most = s.Up; }
    Check("shoved forward it climbs the back", most.X > .08f, $"{most}");      // normal leans to the front
    int cross = 0; float last = 0; int settle = -1; for (int i = 0; i < 360; i++) { c.X += v * dt; s.Advance(c, Vector3.UnitY, 1, dt, 1, false); if (last * s.Up.X < 0 && MathF.Abs(s.Up.X) > .003f) cross++; last = s.Up.X; if (MathF.Acos(MathF.Min(1, s.Up.Y)) * 57.3f > 1f) settle = i; }
    Check("it swings a little, then rests", cross >= 1 && cross <= 5 && settle * dt < 1.2f, $"{cross} visible swings, calm after {settle * dt:0.0} s");
    foreach (float fps in new[] { 30f, 60f, 144f, 240f })
    {
        double Lean(Func<float, Vector3> path, float noise) { var q = new WaterSim(); var r = new Random(3); double worst = 0; for (int i = 0; i < fps * 6; i++) { float t = i / fps; q.Advance(path(t) + (noise > 0 ? Any(r) * noise : Vector3.Zero), Vector3.UnitY, .8f, 1 / fps, 1, false); if (t > .5) worst = Math.Max(worst, Math.Acos(Math.Min(1, q.Up.Y)) * 57.3); } return worst; }
        double jitter = Lean(t => new(3 * t, 0, 0), .001f), breath = Lean(t => new(0, .004f * MathF.Sin(t * 2), 0), 0), walk = Lean(t => new(.012f * MathF.Sin(t * 6), .008f * MathF.Sin(t * 12), 1.5f * t), 0), run = Lean(t => new(.05f * MathF.Sin(t * 9), .03f * MathF.Sin(t * 18), 3 * t), 0);
        Check($"at {fps} fps", jitter < 4 && breath < 1 && walk > 1 && walk < 12 && run > walk && run < 34, $"lean in degrees: 1 mm jitter {jitter:0.0}, breathing {breath:0.0}, walking {walk:0.0}, running {run:0.0}");
    }
    var w = new WaterSim(); for (int i = 0; i < 2000; i++) w.Advance(Any(random) * .4f, Any(random), random.NextSingle(), .001f + .05f * random.NextSingle(), 2, true); Check("shaken like mad", float.IsFinite(w.Up.X) && w.Up.Y > .8f, $"{w.Up}");
}
{   // the outline stays inside the plastic, is dense at the rim and clear in the middle
    var e = new EdgeMesh(); e.Look(new Vector3(.5f, 0, 0)); bool finite = e.Facing.All(f => float.IsFinite(f.X)); int wrong = 0;
    for (int k = 0; k < EdgeMesh.Triangles.Length; k += 3) { Vector3 a = EdgeMesh.Points[EdgeMesh.Triangles[k]], x = Vector3.Cross(EdgeMesh.Points[EdgeMesh.Triangles[k + 1]] - a, EdgeMesh.Points[EdgeMesh.Triangles[k + 2]] - a); if (Vector3.Dot(x, EdgeMesh.Normals[EdgeMesh.Triangles[k]]) <= 0) wrong++; }
    Check("outline", finite && wrong == 0 && EdgeMesh.Density(1) < .01f && EdgeMesh.Density(0) > .95f && !e.Look(new Vector3(.5f, 0, 0)), $"{EdgeMesh.Points.Length} points, {wrong} faces the wrong way round");
}
// the game's own drink: 2 s delay, 3 s for a full bottle, steps of 0.4 s with the rest at the end, then the item is floored
static float Actual(float t, float from, float amount) { float use = 3 * amount, x = Math.Clamp(t - 2, 0, use); if (x < use) x = MathF.Floor(x / .4f + 1e-4f) * .4f; return Math.Max(0, from - amount * x / use); }
if (args.Length > 0)
{
    var frames = File.ReadAllLines(args[0]).Select(l => l.Split(' ').Select(float.Parse).ToArray()).ToArray();
    foreach (var (from, amount, fps) in new[] { (1f, 1f, 60f), (1f, 1f, 25f), (1f, 1f, 144f), (.4f, .4f, 60f), (1f, .5f, 60f), (.1f, .1f, 60f) })
    {
        var sim = new WaterSim(); var level = new WaterLevel(); float dt = 1 / fps, first = -1, done = -1, prev = from, jump = 0, lean = 0; bool rose = false; float target = from - amount;
        level.Plan(from, amount, 3); bool full = amount == 1 && fps == 60; float gameEnd = 2 + 3 * amount;
        using var o = full && args.Length > 1 ? new StreamWriter(args[1]) : null;
        for (float t = dt; t <= frames[^1][0]; t += dt)
        {
            float x = t * 30; int k = Math.Min((int)x, frames.Length - 2); float u = Math.Min(1, x - k);
            Vector3 L(int at) => Vector3.Lerp(new(frames[k][at], frames[k][at + 1], frames[k][at + 2]), new(frames[k + 1][at], frames[k + 1][at + 1], frames[k + 1][at + 2]), u);
            Vector3 pos = L(1), X = Vector3.Normalize(L(4)), Y = Vector3.Normalize(L(7)), Z = Vector3.Normalize(L(10));
            level.Advance(Actual(t, from, amount), Z.Y, dt); sim.Advance(pos, Z, level.Shown, dt, 1, level.Pouring);
            if (first < 0 && level.Shown < from - .001f) first = t; if (done < 0 && level.Shown <= target + .001f) done = t;
            rose |= level.Shown > prev + 1e-6f; jump = MathF.Max(jump, prev - level.Shown); prev = level.Shown; if (t > .1f) lean = MathF.Max(lean, MathF.Acos(MathF.Min(1, sim.Up.Y)) * 57.3f);
            var up = new Vector3(Vector3.Dot(sim.Up, X), Vector3.Dot(sim.Up, Y), Vector3.Dot(sim.Up, Z)); float h = Cavity.HeightFor(up, level.Shown * .965f * Cavity.Volume);
            o?.WriteLine($"{t} {level.Shown} {up.X} {up.Y} {up.Z} {h} {sim.Wave.X} {sim.Wave.Y} {sim.Wave.Z} {X.X} {X.Y} {X.Z} {Y.X} {Y.Y} {Y.Z} {Z.X} {Z.Y} {Z.Z} {pos.X} {pos.Y} {pos.Z}");
        }
        // the out clip lasts 2.83 s, so even a sip isn't lowered before that
        float lowered = MathF.Max(gameEnd, 2.83f); // the bottle is still tipped for another 0.2 s
        Check($"drinking {amount:P0} of {from:P0} at {fps} fps", first > 2.45f && done > 0 && done <= lowered + (amount < .3f ? .35f : 0f) && !rose && jump < .05f, $"runs from {first:0.00} to {done:0.00} s, the game lowers it from {lowered:0.00} s; biggest step {jump:P1}; surface leans {lean:0} degrees at most");
    }
    {   // broken off half way: the level ends at what the item really holds
        var level = new WaterLevel(); level.Plan(1, 1, 3); for (float t = 0; t < 6; t += 1 / 60f) level.Advance(Actual(MathF.Min(t, 3.7f), 1, 1), t is > 2.55f and < 3.9f ? -.3f : .6f, 1 / 60f);
        float real = Actual(3.7f, 1, 1); Check("broken off", MathF.Abs(level.Shown - real) < .12f && !level.Pouring, $"shows {level.Shown:P0}, the item holds {real:P0}");
        level = new WaterLevel(); level.Plan(1, 1, 3); for (float t = 0; t < 4; t += 1 / 60f) level.Advance(1, .6f, 1 / 60f); Check("put away before a sip", level.Shown == 1, $"shows {level.Shown:P0}");
        level = new WaterLevel(); level.Plan(1, 1, 3); float at = 0; for (float t = 0; t < 6 && level.Shown > 0; t += 1 / 60f) { level.Advance(Actual(t, 1, 1), .5f, 1 / 60f); at = t; } Check("looking at your feet", at < 5, $"empty at {at:0.00} s");
    }
}
{   // cost
    var m = new WaterMesh(); var s = new WaterSim(); var outline = new EdgeMesh(); var sw = Stopwatch.StartNew(); int n = 3000;
    for (int i = 0; i < n; i++) { float t = i / 60f; s.Advance(new(.05f * MathF.Sin(t * 9), 0, 0), Vector3.UnitY, .5f, 1 / 60f, 1, false); outline.Look(new(.5f + i * .001f, 0, 0)); var up = Vector3.Normalize(new Vector3(MathF.Sin(t), .1f, MathF.Cos(t))); m.Build(up, Cavity.HeightFor(up, .5f * Cavity.Volume), s.Wave); }
    double ms = sw.Elapsed.TotalMilliseconds / n; Check("cost", ms < .5, $"{ms:0.000} ms a frame per bottle");
}
if (args.Length > 2)
{   // for tools/preview.py: water, surface and outline as raw triangles for one moment of sim.txt
    var m = new WaterMesh(); var rows = File.ReadAllLines(args[1]).Select(l => l.Split(' ').Select(float.Parse).ToArray()).ToArray(); Directory.CreateDirectory(args[2]);
    void Dump(string name, Vector3[] v, Vector3[] n, int[] t, int count) { using var o = new StreamWriter(Path.Combine(args[2], name)); for (int k = 0; k < count; k++) { var p = v[t[k]]; var q = n[t[k]]; o.WriteLine($"{p.X} {p.Y} {p.Z} {q.X} {q.Y} {q.Z}"); } }
    foreach (float at in new[] { 1.5f, 3.6f, 4.5f, 5.2f }) { var r = rows.MinBy(q => MathF.Abs(q[0] - at)); bool water = r[1] * .965f > .004f && m.Build(new(r[2], r[3], r[4]), r[5], new(r[6], r[7], r[8])); Dump($"{at}_wall.txt", m.Wall, m.WallNormals, m.WallTriangles, water ? m.WallIndexCount : 0); Dump($"{at}_top.txt", m.Surface, m.SurfaceNormals, m.SurfaceTriangles, water ? m.SurfaceIndexCount : 0); File.WriteAllText(Path.Combine(args[2], $"{at}_row.txt"), string.Join(' ', r)); }
    Dump("edge.txt", EdgeMesh.Points, EdgeMesh.Normals, EdgeMesh.Triangles, EdgeMesh.Triangles.Length);
}
Console.WriteLine(failed == 0 ? "ALL PASS" : $"{failed} FAILED"); return failed;
