using System;
using System.Runtime.InteropServices;
using Quench.Core;
using EFT.UI.WeaponModding;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using Numerics = System.Numerics;

namespace Quench.Game
{
    internal enum Where { Hands, Loose, Inspected }

    /// <summary>One bottle in the world, or in the inspect window: its vanilla renderer with the clear look, and the plastic and water added under it.</summary>
    internal sealed class Bottle
    {
        private const string PartPrefix = "Quench ";

        /// <summary>How much of the cavity a new bottle fills: the water line is just under the neck.</summary>
        private const float FullPart = 0.965f;

        /// <summary>Further away than this the water can't be made out.</summary>
        private const float LooseRange = 12f;

        private readonly Kind _kind;
        private readonly GameObject _root;
        private readonly Component _owner;
        private readonly MeshRenderer _body;
        private readonly Transform _place;
        private readonly Material _original;
        private readonly FoodDrinkComponent _drink;
        private readonly Where _where;
        private readonly WeaponPreview _preview;

        private readonly WaterSim _sim;
        private readonly WaterLevel _level;

        /// <summary>Where the shape's origin is in the model's space.</summary>
        private readonly Vector3 _offset;
        private readonly bool _turned;

        private float _startedAt = float.MaxValue;

        // only while it is clear: a raid can have dozens of bottles lying around
        private WaterMesh _shape;
        private MeshRenderer _plastic, _shine, _edge, _water, _surface, _inside;
        private Mesh _insideMesh, _waterMesh, _surfaceMesh, _edgeMesh;
        private EdgeMesh _outline;
        private Il2CppStructArray<Vector2> _edgeFacing;
        private Il2CppStructArray<Vector3> _wallPoints, _wallNormals, _surfacePoints, _surfaceNormals;
        private Il2CppStructArray<int> _wallTriangles, _surfaceTriangles;
        private Matrix4x4 _lastPlace;
        private float _restTime, _lastShown = -1f;
        private bool _dressed, _hasWater, _partsOn;

        /// <summary>The bottle's own renderer under a hands or loot model, or null.</summary>
        internal static MeshRenderer FindBody(GameObject root, Kind kind, Where where)
        {
            string name = where == Where.Hands || kind.LooseBody == null ? kind.Body : kind.LooseBody;
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer != null && renderer.name == name)
                {
                    return renderer;
                }
            }
            return null;
        }

        internal Bottle(Kind kind, GameObject root, Component owner, MeshRenderer body, Item item, Where where)
        {
            _kind = kind;
            _sim = new WaterSim(kind.Cavity);
            _level = new WaterLevel(kind.Motion);
            _offset = where == Where.Hands ? default : new Vector3 { x = kind.LooseOffset.X, y = kind.LooseOffset.Y, z = kind.LooseOffset.Z };
            _turned = where != Where.Hands && kind.LooseTurned;
            _root = root;
            _owner = owner;
            _body = body;
            _place = body.transform;
            _original = body.sharedMaterial;
            _drink = item.TryCast<FoodDrink>()?.FoodDrinkComponent;
            _where = where;
            _preview = where == Where.Inspected ? owner.TryCast<WeaponPreview>() : null;
        }

        internal bool IsLoose => _where == Where.Loose;

        internal bool InHands => _where == Where.Hands;

        internal bool KindOn => _kind.On;

        internal bool OwnedBy(Component owner) => _owner != null && _owner.Pointer == owner.Pointer;

        /// <param name="amount">What the player asked for, as part of a full bottle. The game takes no more than there is.</param>
        internal void Drink(Item item, float amount)
        {
            FoodDrink drink = item.TryCast<FoodDrink>();
            if (_drink == null || drink == null || _drink.MaxResource <= 0f)
            {
                return;
            }
            float useTime = drink.HealthEffectsComponent.UseTime, now = _drink.HpPercent / _drink.MaxResource;
            _level.Plan(now, amount, useTime);
            _startedAt = Time.time;
            QuenchPlugin.Logger.LogInfo(_kind.Name + ", drinking: " + now.ToString("P0") + " full, asked for " + amount.ToString("P0") + ", " + useTime + " s for a full bottle.");
        }

        /// <summary>Seconds since it came into the hands.</summary>
        internal float HeldFor => Time.time - _startedAt;

        internal bool Refillable => !_kind.Motion.OneUse;

        /// <summary>The player has stopped this drink already.</summary>
        internal bool Stopping { get; set; }

        /// <summary>The drink ends here. The game counts it in steps of 0.4 s, so the item is a little behind or ahead of the
        /// water that shows.</summary>
        /// <returns>What the item should be left with: whole units, no more than shows.</returns>
        internal float Stop()
        {
            _level.Stop();
            return Mathf.Floor(Mathf.Min(_drink.HpPercent, _level.Shown * _drink.MaxResource) + 0.01f);
        }

        internal bool Holds(Item item) => InHands && _drink != null && _drink.Item != null && _drink.Item.Pointer == item.Pointer;

        internal bool Owns(MeshRenderer body) => _body != null && _body.Pointer == body.Pointer;

        /// <summary>The hands or loot item that showed this model is finished with it: it is gone, or back in the game's pool.</summary>
        internal bool Gone => _owner == null || _root == null || _body == null
            || (_where == Where.Inspected && (_preview == null || _preview._originalObject == null || _preview._originalObject.Pointer != _root.Pointer));

        /// <summary>Switched off for now (far loot is), and maybe on again later.</summary>
        internal bool Hidden => !_root.activeInHierarchy;

        internal void Update(Looks looks, Vector3 eye, float dt)
        {
            if (_preview != null)
            {
                Camera camera = _preview.WeaponPreviewCamera;     // the inspect window has its own
                eye = camera != null ? camera.transform.position : eye;
            }

            Matrix4x4 place = _place.localToWorldMatrix;
            place.m03 += place.m00 * _offset.x + place.m01 * _offset.y + place.m02 * _offset.z;
            place.m13 += place.m10 * _offset.x + place.m11 * _offset.y + place.m12 * _offset.z;
            place.m23 += place.m20 * _offset.x + place.m21 * _offset.y + place.m22 * _offset.z;

            if (_turned)
            {
                // the shape's Y is the model's -Z, its Z the model's Y
                (place.m01, place.m02) = (-place.m02, place.m01);
                (place.m11, place.m12) = (-place.m12, place.m11);
                (place.m21, place.m22) = (-place.m22, place.m21);
            }

            // even while it isn't clear yet: a drink runs on a clock
            float most = _drink != null ? _drink.MaxResource : 0f;
            _level.Advance(most > 0f ? _drink.HpPercent / most : 1f, Unit(place.m02, place.m12, place.m22).Y, dt);

            bool wanted = _body.enabled && _body.gameObject.activeInHierarchy;
            if (IsLoose)
            {
                float x = place.m03 - eye.x, y = place.m13 - eye.y, z = place.m23 - eye.z;
                wanted &= x * x + y * y + z * z < LooseRange * LooseRange;
            }

            if (!_dressed)
            {
                Looks.Dressing dressing = wanted ? looks.For(_original, _kind) : null;
                if (dressing == null)
                {
                    return;
                }
                Dress(looks, dressing);
            }
            else if (!wanted && !InHands)
            {
                Undress();
                return;
            }

            // a bottle lying about is hidden by its level of detail, which these parts aren't in
            bool show = wanted && (!IsLoose || _body.isVisible);
            if (show != _partsOn)
            {
                Show(show);
            }
            if (!show)
            {
                _sim.Reset();
                return;
            }

            if (_outline != null)
            {
                Outline(place, eye);
            }
            Move(place, dt);
        }

        private void Outline(Matrix4x4 place, Vector3 eye)
        {
            // into the bottle's space by hand: its axes are at right angles, its scale is the same all round
            float x = eye.x - place.m03, y = eye.y - place.m13, z = eye.z - place.m23;
            float square = place.m00 * place.m00 + place.m10 * place.m10 + place.m20 * place.m20;
            if (square < 1e-8f || !_outline.Look(new Numerics.Vector3(
                (x * place.m00 + y * place.m10 + z * place.m20) / square,
                (x * place.m01 + y * place.m11 + z * place.m21) / square,
                (x * place.m02 + y * place.m12 + z * place.m22) / square)))
            {
                return;
            }
            MemoryMarshal.Cast<Numerics.Vector2, Vector2>(_outline.Facing).CopyTo(_edgeFacing.AsSpan());
            _edgeMesh.uv = _edgeFacing;
        }

        private void Move(Matrix4x4 place, float dt)
        {
            Numerics.Vector3 x = Unit(place.m00, place.m10, place.m20);
            Numerics.Vector3 y = Unit(place.m01, place.m11, place.m21);
            Numerics.Vector3 z = Unit(place.m02, place.m12, place.m22);

            // lying still, with the water at rest: nothing to do
            bool still = Same(place, _lastPlace) && _lastShown == _level.Shown && _sim.Unrest < 0.002f;
            _restTime = still ? _restTime + dt : 0f;
            if (!still)
            {
                _lastPlace = place;     // only then, so that slow creeping adds up and wakes it
                _lastShown = _level.Shown;
            }
            if (_restTime > 0.5f)
            {
                return;
            }

            _sim.Advance(new Numerics.Vector3(place.m03, place.m13, place.m23) + z * _kind.Cavity.Middle, z, _level.Shown, dt, QuenchPlugin.Slosh.Value, _level.Pouring);

            Numerics.Vector3 up = new Numerics.Vector3(Numerics.Vector3.Dot(_sim.Up, x), Numerics.Vector3.Dot(_sim.Up, y), Numerics.Vector3.Dot(_sim.Up, z));
            up = Numerics.Vector3.Normalize(up);
            float amount = _level.Shown * FullPart;
            bool water = amount > 0.004f && _shape.Build(up, _kind.Cavity.HeightFor(up, amount * _kind.Cavity.Volume), _sim.Wave);
            if (water != _hasWater)
            {
                _hasWater = water;
                Show(true);
            }
            if (water)
            {
                Upload(_waterMesh, _shape.Wall, _wallPoints, _shape.WallNormals, _wallNormals, _shape.WallTriangles, _wallTriangles);
                Upload(_surfaceMesh, _shape.Surface, _surfacePoints, _shape.SurfaceNormals, _surfaceNormals, _shape.SurfaceTriangles, _surfaceTriangles);
            }
        }

        private void Dress(Looks looks, Looks.Dressing dressing)
        {
            RemoveParts();
            _shape = new WaterMesh(_kind.Cavity);
            _plastic = Part("plastic", _body.GetComponent<MeshFilter>().sharedMesh, dressing.Plastic, default);
            _shine = Part("shine", _body.GetComponent<MeshFilter>().sharedMesh, dressing.Shine, default);
            if (_kind.HasEdge)
            {
                _outline = new EdgeMesh(_kind.Cavity);
                _edgeMesh = NewMesh("Quench edge");
                Il2CppStructArray<Vector3> points = new Il2CppStructArray<Vector3>(_outline.Points.Length), normals = new Il2CppStructArray<Vector3>(_outline.Points.Length);
                MemoryMarshal.Cast<Numerics.Vector3, Vector3>(_outline.Points).CopyTo(points.AsSpan());
                MemoryMarshal.Cast<Numerics.Vector3, Vector3>(_outline.Normals).CopyTo(normals.AsSpan());
                _edgeFacing = new Il2CppStructArray<Vector2>(_outline.Points.Length);
                _edgeMesh.vertices = points;
                _edgeMesh.normals = normals;
                _edgeMesh.uv = _edgeFacing;
                _edgeMesh.triangles = new Il2CppStructArray<int>(_outline.Triangles);
                _edge = Part("edge", _edgeMesh, looks.Edge, _offset);
            }
            _waterMesh = NewMesh("Quench water");
            _surfaceMesh = NewMesh("Quench surface");
            _water = Part("water", _waterMesh, looks.Water, _offset);
            _surface = Part("surface", _surfaceMesh, looks.Surface, _offset);
            if (_kind.HasInside)
            {
                _insideMesh = NewInside();
                _inside = Part("inside", _insideMesh, dressing.Label, _offset);
                _inside.receiveShadows = true;
            }

            _wallPoints = new Il2CppStructArray<Vector3>(_shape.Wall.Length);
            _wallNormals = new Il2CppStructArray<Vector3>(_shape.WallNormals.Length);
            _wallTriangles = new Il2CppStructArray<int>(_shape.WallTriangles.Length);
            _surfacePoints = new Il2CppStructArray<Vector3>(_shape.Surface.Length);
            _surfaceNormals = new Il2CppStructArray<Vector3>(_shape.SurfaceNormals.Length);
            _surfaceTriangles = new Il2CppStructArray<int>(_shape.SurfaceTriangles.Length);

            _body.sharedMaterial = dressing.Label;
            _dressed = true;
            _hasWater = false;
            _restTime = 0f;
            _sim.Reset();
            Show(true);
        }

        /// <summary>The vanilla bottle again: the game reuses its models.</summary>
        internal void Undress()
        {
            if (!_dressed)
            {
                return;
            }

            _dressed = false;
            if (_body != null)
            {
                _body.sharedMaterial = _original;
                RemoveParts();
            }
            if (_waterMesh != null) UnityEngine.Object.Destroy(_waterMesh);
            if (_surfaceMesh != null) UnityEngine.Object.Destroy(_surfaceMesh);
            if (_edgeMesh != null) UnityEngine.Object.Destroy(_edgeMesh);
            if (_insideMesh != null) UnityEngine.Object.Destroy(_insideMesh);
            _waterMesh = _surfaceMesh = _edgeMesh = _insideMesh = null;
            _outline = null;
            _edgeFacing = null;
            _shape = null;
            _wallPoints = _wallNormals = _surfacePoints = _surfaceNormals = null;
            _wallTriangles = _surfaceTriangles = null;
            _plastic = _shine = _edge = _water = _surface = _inside = null;
        }

        private void Show(bool on)
        {
            _partsOn = on;
            _plastic.enabled = on;
            _shine.enabled = on;
            if (_edge != null) _edge.enabled = on;
            _water.enabled = on && _hasWater;
            _surface.enabled = on && _hasWater;
            if (_inside != null) _inside.enabled = on;
        }

        private MeshRenderer Part(string name, Mesh mesh, Material material, Vector3 at)
        {
            GameObject part = new GameObject(PartPrefix + name);
            part.layer = _body.gameObject.layer;
            part.transform.SetParent(_place, false);
            part.transform.localPosition = at;
            if (_turned && mesh != _body.GetComponent<MeshFilter>().sharedMesh)
            {
                part.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            }
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private void RemoveParts()
        {
            for (int i = _place.childCount - 1; i >= 0; i--)
            {
                GameObject child = _place.GetChild(i).gameObject;
                if (child.name.StartsWith(PartPrefix, StringComparison.Ordinal))
                {
                    child.SetActive(false);
                    UnityEngine.Object.Destroy(child);
                }
            }
        }

        private static Mesh NewInside()
        {
            int count = InsideMesh.Points.Length;
            Il2CppStructArray<Vector3> points = new Il2CppStructArray<Vector3>(count), normals = new Il2CppStructArray<Vector3>(count);
            Il2CppStructArray<Vector4> tangents = new Il2CppStructArray<Vector4>(count);
            Il2CppStructArray<Vector2> uv = new Il2CppStructArray<Vector2>(count);
            MemoryMarshal.Cast<Numerics.Vector3, Vector3>(InsideMesh.Points).CopyTo(points.AsSpan());
            MemoryMarshal.Cast<Numerics.Vector3, Vector3>(InsideMesh.Normals).CopyTo(normals.AsSpan());
            MemoryMarshal.Cast<Numerics.Vector4, Vector4>(InsideMesh.Tangents).CopyTo(tangents.AsSpan());
            MemoryMarshal.Cast<Numerics.Vector2, Vector2>(InsideMesh.Uv).CopyTo(uv.AsSpan());
            Mesh mesh = NewMesh("Quench inside");
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uv;
            mesh.triangles = new Il2CppStructArray<int>(InsideMesh.Triangles);
            return mesh;
        }

        private static Mesh NewMesh(string name)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
            mesh.MarkDynamic();
            return mesh;
        }

        private static void Upload(Mesh mesh, Numerics.Vector3[] points, Il2CppStructArray<Vector3> toPoints, Numerics.Vector3[] normals,
            Il2CppStructArray<Vector3> toNormals, int[] triangles, Il2CppStructArray<int> toTriangles)
        {
            MemoryMarshal.Cast<Numerics.Vector3, Vector3>(points).CopyTo(toPoints.AsSpan());
            MemoryMarshal.Cast<Numerics.Vector3, Vector3>(normals).CopyTo(toNormals.AsSpan());
            triangles.AsSpan().CopyTo(toTriangles.AsSpan());
            mesh.vertices = toPoints;
            mesh.normals = toNormals;
            mesh.triangles = toTriangles;       // sets the bounds too
        }

        private static Numerics.Vector3 Unit(float x, float y, float z) => Numerics.Vector3.Normalize(new Numerics.Vector3(x, y, z));

        private static bool Same(Matrix4x4 a, Matrix4x4 b) =>
            Near(a.m03, b.m03) && Near(a.m13, b.m13) && Near(a.m23, b.m23) && Near(a.m02, b.m02) && Near(a.m12, b.m12)
            && Near(a.m22, b.m22) && Near(a.m00, b.m00) && Near(a.m10, b.m10) && Near(a.m20, b.m20);

        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.0001f;
    }
}
