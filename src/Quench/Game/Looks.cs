using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Quench.Game
{
    /// <summary>
    /// The bottles' materials, all with the game's own shaders. The water bottle's texture tells plastic (alpha about 0.8) from
    /// label, print and cap (0); for the others a copy with such an alpha is made (<see cref="Kind.PlasticAt"/>):
    /// - label: the vanilla material with its cut-out on. That reads the green of the gloss map, so the gloss map is copied
    ///   once with the mask in its green;
    /// - plastic: Transparent/DepthZwrite with values like the game's own clear plastics (syringe, MP7 magazine window);
    /// - shine: EFT/BumpedGlass, which only adds light, at the edges. Alone it can't be seen face on;
    /// - edge: Transparent/DepthZwrite on EdgeMesh, dense where the plastic curves away from the eye;
    /// - water: Transparent/DepthZwrite, lit by the scene.
    /// </summary>
    internal sealed class Looks
    {
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int SpecMap = Shader.PropertyToID("_SpecMap");
        private static readonly int BumpMap = Shader.PropertyToID("_BumpMap");
        private static readonly int Cube = Shader.PropertyToID("_Cube");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int ReflectColor = Shader.PropertyToID("_ReflectColor");
        private static readonly int SpecColor = Shader.PropertyToID("_SpecColor");
        private static readonly int DefVals = Shader.PropertyToID("_DefVals");
        private static readonly int SpecVals = Shader.PropertyToID("_SpecVals");
        private static readonly int Specular = Shader.PropertyToID("_Specular");

        private const float MaxWait = 3f;

        /// <summary>What hangs on one vanilla material. The hands' bottle and the loose one each have their own.</summary>
        internal sealed class Dressing
        {
            internal Kind Kind;
            internal Material Original, Label, Plastic, Shine;
            internal Texture2D Diffuse;
        }

        /// <summary>What is made once of a kind's textures. One kind failing leaves the other clear.</summary>
        private sealed class Skin
        {
            internal Kind Kind;
            /// <summary>Colour only when the kind needs its own alpha.</summary>
            internal Texture2D Mask, Colour;
            internal float Asked = -1f;
            internal bool Failed;
        }

        private readonly List<Dressing> _dressings = new List<Dressing>();
        private readonly List<Skin> _skins = new List<Skin>();
        private float _tint = -1f, _shine = -1f, _solid = -1f, _cloudy = -1f, _edge = -1f;
        private float _tryAgainAt;
        private bool _missingLogged;

        internal Material Water { get; private set; }
        internal Material Surface { get; private set; }
        internal Material Edge { get; private set; }

        /// <summary>The look for a bottle with this material, or null while there is none. The textures stream in, so it can
        /// take a moment the first time; until then, and if anything is missing, the bottle stays vanilla.</summary>
        internal Dressing For(Material original, Kind kind)
        {
            if (original == null || Time.realtimeSinceStartup < _tryAgainAt)
            {
                return null;
            }

            Skin skin = _skins.Find(known => known.Kind == kind);
            if (skin == null)
            {
                _skins.Add(skin = new Skin { Kind = kind });
            }
            if (skin.Failed)
            {
                return null;
            }

            for (int i = _dressings.Count - 1; i >= 0; i--)
            {
                Dressing known = _dressings[i];
                if (known.Original == null || known.Diffuse == null)
                {
                    // the game dropped the bottle's files (between raids): made again when it is back
                    _dressings.RemoveAt(i);
                    Destroy(known.Label);
                    Destroy(known.Plastic);
                    Destroy(known.Shine);
                }
                else if (known.Original.Pointer == original.Pointer)
                {
                    return known;
                }
            }

            try
            {
                return Make(original, skin);
            }
            catch (Exception e)
            {
                Fail(skin, e.ToString());
                return null;
            }
        }

        private Dressing Make(Material original, Skin skin)
        {
            Texture2D diffuse = original.GetTexture(MainTex)?.TryCast<Texture2D>();
            Texture2D gloss = original.GetTexture(SpecMap)?.TryCast<Texture2D>();
            if (diffuse == null || gloss == null)
            {
                Fail(skin, "the bottle's material has no colour or gloss texture (another mod's bottle?)");
                return null;
            }

            if (skin.Mask == null)
            {
                if (skin.Asked < 0f)
                {
                    skin.Asked = Time.realtimeSinceStartup;
                }
                diffuse.requestedMipmapLevel = 0;
                gloss.requestedMipmapLevel = 0;
                bool loaded = diffuse.IsRequestedMipmapLevelLoaded() && gloss.IsRequestedMipmapLevelLoaded();
                if (!loaded && Time.realtimeSinceStartup - skin.Asked < MaxWait)
                {
                    return null;
                }

                skin.Mask = MakeMask(diffuse, gloss, skin.Kind.PlasticAt, out skin.Colour, out float kept);
                diffuse.ClearRequestedMipmapLevel();
                gloss.ClearRequestedMipmapLevel();
                if (kept < skin.Kind.LeastKept || kept > skin.Kind.MostKept)
                {
                    Fail(skin, "the label could not be told from the plastic (" + kept.ToString("P0") + " of the texture is label, "
                        + skin.Kind.LeastKept.ToString("P0") + " to " + skin.Kind.MostKept.ToString("P0") + " was expected)");
                    return null;
                }
                QuenchPlugin.Logger.LogInfo(skin.Kind.Name + ": label mask made, " + skin.Mask.width + "x" + skin.Mask.height + ", " + kept.ToString("P0") + " label" + (loaded ? "." : ", from a texture that hadn't fully loaded."));
            }

            Shader clear = Find("Transparent/DepthZwrite"), glass = Find("EFT/BumpedGlass");
            if (clear == null || glass == null)
            {
                return null;
            }

            // the bottle's own reflection: without one, neither shader shows much
            Texture cube = original.GetTexture(Cube);
            Surface ??= MakeClear(clear, 3000);
            Water ??= MakeClear(clear, 3001);
            if (Edge == null)
            {
                Edge = MakeClear(clear, 3002);
                Edge.SetTexture(MainTex, MakeRamp());
            }
            Edge.SetTexture(Cube, cube);
            Surface.SetTexture(Cube, cube);
            Water.SetTexture(Cube, cube);

            Texture2D colour = skin.Colour != null ? skin.Colour : diffuse;
            Material label = Keep(new Material(original));
            label.SetTexture(SpecMap, skin.Mask);
            label.SetFloat("_UseCutoff", 1f);
            label.SetFloat("_Cutoff", 0.21f);       // half way in the texture, as the shader reads it
            label.EnableKeyword("USE_CUTOFF");

            // the texture's alpha makes the label's part of this layer fully clear
            Material plastic = MakeClear(clear, 3004);
            plastic.SetTexture(MainTex, colour);
            plastic.SetTexture(BumpMap, original.GetTexture(BumpMap));
            plastic.SetTexture(Cube, cube);

            Material shine = Keep(new Material(glass));
            shine.SetTexture(MainTex, colour);
            shine.SetTexture(BumpMap, original.GetTexture(BumpMap));
            shine.SetTexture(Cube, cube);
            shine.SetFloat("_Shininess", 0.6f);
            shine.SetFloat("_FresPow", 2.5f);
            shine.SetFloat("_FresAdd", 0.15f);
            shine.SetFloat("_Gloss", 1f);
            shine.SetFloat("_GlobalReflectionStrength", 1f);
            shine.SetColor(SpecColor, Rgb(0.8f, 0.8f, 0.8f, 1f));
            shine.SetColor(ReflectColor, Rgb(0.8f, 0.8f, 0.8f, 0.5f));
            shine.renderQueue = 3003;

            Dressing made = new Dressing { Kind = skin.Kind, Original = original, Label = label, Plastic = plastic, Shine = shine, Diffuse = diffuse };
            _dressings.Add(made);
            _tint = _shine = _solid = _edge = -1f;       // the settings go on everything again
            QuenchPlugin.Logger.LogInfo(skin.Kind.Name + ": clear look made: cut-out " + label.IsKeywordEnabled("USE_CUTOFF") + ", clear shader " + clear.isSupported
                + ", shine shader " + glass.isSupported + ", reflection " + (cube != null ? cube.name : "none") + ".");
            return made;
        }

        /// <summary>The game's clear plastic. _DefVals and _SpecVals are what its items use: the shader's defaults halve the light.</summary>
        private static Material MakeClear(Shader shader, int queue)
        {
            Material clear = Keep(new Material(shader));
            clear.SetFloat("_SpecPower", 1f);
            clear.SetFloat("_Glossness", 1f);
            clear.SetFloat("_GlobalReflectionStrength", 1f);
            clear.SetColor(DefVals, Rgb(1f, 0.4f, 0f, 0f));
            clear.SetColor(SpecVals, Rgb(1.1f, 1f, 0f, 0f));
            clear.SetColor(SpecColor, Rgb(1f, 1f, 1f, 1f));
            clear.SetColor(ReflectColor, Rgb(0.4f, 0.4f, 0.4f, 0.5f));
            clear.SetColor("_Temperature2", Rgb(0.1f, 0.2f, 0.28f, 0f));     // as cool as the bottle in a thermal sight
            clear.renderQueue = queue;
            return clear;
        }

        /// <summary>Puts changed settings on the materials.</summary>
        internal void Refresh()
        {
            float tint = QuenchPlugin.Tint.Value, shine = QuenchPlugin.Shine.Value, solid = QuenchPlugin.Solid.Value, cloudy = QuenchPlugin.Cloudy.Value, edge = QuenchPlugin.Edge.Value;
            if (Water != null && tint != _tint)
            {
                _tint = tint;
                Water.SetColor(ColorId, Rgb(0.16f, 0.47f, 0.9f, tint));
                Surface.SetColor(ColorId, Rgb(0.42f, 0.74f, 1f, Math.Min(1f, tint * 1.35f)));
            }
            if (solid != _solid || cloudy != _cloudy)
            {
                _solid = solid;
                _cloudy = cloudy;
                foreach (Dressing dressing in _dressings)
                {
                    // the texture's own alpha is 0.8 on the plastic
                    dressing.Plastic.SetColor(ColorId, dressing.Kind.Cloudy ? Rgb(1f, 1f, 1f, Math.Min(1.25f, cloudy / 0.8f)) : Rgb(1.1f, 1.2f, 1.28f, Math.Min(1f, solid / 0.8f)));
                }
            }
            if (Edge != null && edge != _edge)
            {
                _edge = edge;
                Edge.SetColor(ColorId, Rgb(0.82f, 0.93f, 1f, edge));
            }
            if (shine != _shine)
            {
                _shine = shine;
                foreach (Dressing dressing in _dressings)
                {
                    dressing.Shine.SetFloat(Specular, (dressing.Kind.Cloudy ? 0.4f : 1.1f) * shine);
                }
            }
        }

        /// <summary>EdgeMesh's brightness, with its density in the alpha.</summary>
        private static Texture2D MakeRamp()
        {
            const int width = 128, height = 4;
            Il2CppStructArray<Color32> pixels = new Il2CppStructArray<Color32>(width * height);
            Span<Color32> to = pixels.AsSpan();
            for (int i = 0; i < to.Length; i++)
            {
                float facing = (i % width + 0.5f) / width;
                byte grey = (byte)(255f * Core.EdgeMesh.Brightness(facing));
                to[i] = new Color32 { r = grey, g = grey, b = grey, a = (byte)(255f * Core.EdgeMesh.Density(facing)) };
            }
            Texture2D ramp = Keep(new Texture2D(width, height, TextureFormat.RGBA32, false));
            ramp.name = "Quench ramp";
            ramp.wrapMode = TextureWrapMode.Clamp;
            ramp.SetPixels32(pixels);
            ramp.Apply(false, true);
            return ramp;
        }

        /// <summary>The gloss map, with the parts to keep in its green: 1 for label, print and cap, 0 for clear plastic.</summary>
        private static Texture2D MakeMask(Texture2D diffuse, Texture2D gloss, Kind.Plastic plasticAt, out Texture2D withAlpha, out float kept)
        {
            int width = diffuse.width, height = diffuse.height;
            Texture2D colour = Read(diffuse, width, height), spec = Read(gloss, width, height);
            Il2CppStructArray<Color32> alphas = colour.GetPixels32(), pixels = spec.GetPixels32();
            Span<Color32> from = alphas.AsSpan(), to = pixels.AsSpan();
            int labels = 0;
            for (int i = 0; i < to.Length; i++)
            {
                int clear;
                if (plasticAt != null)
                {
                    Color32 seen = from[i];
                    clear = plasticAt((i % width + 0.5f) / width, (i / width + 0.5f) / height, seen);
                    seen.a = (byte)(clear * 205 / 255);     // what the water bottle's plastic has
                    from[i] = seen;
                }
                else
                {
                    clear = Math.Min(255, from[i].a * 255 / 205);
                }
                Color32 pixel = to[i];
                pixel.g = (byte)(255 - clear);
                labels += clear < 128 ? 1 : 0;
                to[i] = pixel;
            }

            kept = labels / (float)to.Length;

            Texture2D mask = NewTexture("Quench mask", pixels, width, height);
            withAlpha = plasticAt != null ? NewTexture("Quench colour", alphas, width, height) : null;
            Destroy(colour);
            Destroy(spec);
            return mask;
        }

        private static Texture2D NewTexture(string name, Il2CppStructArray<Color32> pixels, int width, int height)
        {
            Texture2D made = Keep(new Texture2D(width, height, TextureFormat.RGBA32, true));
            made.name = name;
            made.SetPixels32(pixels);
            made.Apply(true, true);
            return made;
        }

        /// <summary>The game's textures can't be read directly: draw them, and read that.</summary>
        private static Texture2D Read(Texture2D source, int width, int height)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                copy.Apply(false, false);
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(target);
            }
            return copy;
        }

        private Shader Find(string name)
        {
            Shader shader = Shader.Find(name);
            if (shader == null)
            {
                // in the menu it may only come later
                _tryAgainAt = Time.realtimeSinceStartup + 3f;
                if (!_missingLogged)
                {
                    _missingLogged = true;
                    QuenchPlugin.Logger.LogWarning("Bottles stay as the game has them until the game's shader " + name + " is loaded.");
                }
            }
            return shader;
        }

        private static void Fail(Skin skin, string why)
        {
            skin.Failed = true;
            QuenchPlugin.Logger.LogError(skin.Kind.Name + " stays as the game has it: " + why);
        }

        /// <summary>Scene changes unload what only a plugin holds on to.</summary>
        private static T Keep<T>(T thing) where T : UnityEngine.Object
        {
            thing.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return thing;
        }

        private static void Destroy(UnityEngine.Object thing)
        {
            if (thing != null)
            {
                UnityEngine.Object.Destroy(thing);
            }
        }

        private static Color Rgb(float r, float g, float b, float a) => new Color { r = r, g = g, b = b, a = a };
    }
}
