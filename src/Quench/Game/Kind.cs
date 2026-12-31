using System;
using EFT.InventoryLogic;
using Quench.Core;
using UnityEngine;

namespace Quench.Game
{
    /// <summary>One of the game's bottles that can be made clear: which it is, its shape, and what in its texture is plastic.</summary>
    internal sealed class Kind
    {
        internal static readonly Kind Water = new Kind
        {
            Name = "Water bottle", Template = "5448fee04bdc2dbc018b4567", Body = "item_water_bottle_LOD0",
            Cavity = Cavity.Water, Motion = WaterLevel.Motion.Water, LeastKept = 0.1f, MostKept = 0.5f, HasEdge = true,
        };

        /// <summary>Solid white in the game. The loose model is the one from the hands, moved.</summary>
        internal static readonly Kind Aquamari = new Kind
        {
            Name = "Aquamari", Template = "5c0fa877d174af02a012e1cf", Body = "item_filterbottle_LOD0",
            Cavity = Cavity.Aquamari, Motion = WaterLevel.Motion.Aquamari, LeastKept = 0.38f, MostKept = 0.58f,
            HasInside = true, HasEdge = true, PlasticAt = AquamariPlastic, LooseOffset = new System.Numerics.Vector3(-0.00993f, -0.00018f, -0.1166f),
        };

        /// <summary>One use, and cloudy: the water is a shadow behind milky plastic. No outline layer, the plastic shows well
        /// enough. The loose model has its cap on and stands along Y.</summary>
        internal static readonly Kind Canister = new Kind
        {
            Name = "Water canister", Template = "5d1b33a686f7742523398398", Body = "item_drink_purewater_LOD0", LooseBody = "item_food_purewater_LOD0",
            Cavity = Cavity.Canister, Motion = WaterLevel.Motion.Canister, LeastKept = 0.08f, MostKept = 0.3f,
            Cloudy = true, PlasticAt = CanisterPlastic, LooseTurned = true, LooseOffset = new System.Numerics.Vector3(0f, 0.1778f, 0f),
        };

        private static readonly Kind[] All = { Water, Aquamari, Canister };

        internal string Name { get; private set; }

        /// <summary>The model's renderer in the hands, and lying around if that is another.</summary>
        internal string Body { get; private set; }
        internal string LooseBody { get; private set; }
        internal Cavity Cavity { get; private set; }
        internal WaterLevel.Motion Motion { get; private set; }

        /// <summary>From the shape's origin to the loose model's.</summary>
        internal System.Numerics.Vector3 LooseOffset { get; private set; }

        /// <summary>The loose model's up is Y: the shape's Z, turned a quarter back around X.</summary>
        internal bool LooseTurned { get; private set; }

        internal bool HasEdge { get; private set; }

        /// <summary>Has its own, denser plastic setting.</summary>
        internal bool Cloudy { get; private set; }

        /// <summary>Open under the cap: <see cref="InsideMesh"/> closes it.</summary>
        internal bool HasInside { get; private set; }

        internal delegate int Plastic(float u, float v, Color32 colour);

        /// <summary>For a texture whose alpha doesn't tell plastic from the rest: 255 clear plastic, 0 to keep. The place is in
        /// texture coordinates, 0 to 1, from the bottom left. Null: go by the alpha.</summary>
        internal Plastic PlasticAt { get; private set; }

        /// <summary>How much of the texture may be label, print and cap. Anything else is another mod's texture.</summary>
        internal float LeastKept { get; private set; }
        internal float MostKept { get; private set; }

        internal bool On => this == Aquamari ? QuenchPlugin.Aquamari.Value : this != Canister || QuenchPlugin.Canister.Value;

        private string Template { get; set; }

        /// <summary>The bottle this item is, or null.</summary>
        internal static Kind Of(Item item)
        {
            if (item == null)
            {
                return null;
            }
            string template = item.TemplateId.ToString();
            foreach (Kind kind in All)
            {
                if (kind.Template == template)
                {
                    return kind;
                }
            }
            return null;
        }

        /// <summary>The Aquamari's texture. The body is one upright rectangle, its rounded
        /// foot a strip at the left and its base a disc; everything else is cap, collar and strap. On the body the two prints are kept, by how dark they are.</summary>
        private static int AquamariPlastic(float u, float v, Color32 colour)
        {
            float x = u - 0.9047f, y = v - 0.2841f;
            if (x * x + y * y < 0.0951f * 0.0951f)
            {
                return 255;
            }
            if (u > 0.0122f && u < 0.0469f && v > 0.2545f)
            {
                return 255;
            }
            if (u < 0.2056f || u > 0.9785f || v < 0.379f)
            {
                return 0;
            }
            bool print = v > 0.507f && v < 0.819f && ((u > 0.3467f && u < 0.4443f) || (u > 0.747f && u < 0.8447f));
            // the print is about 55, the plastic 134
            return print ? Math.Clamp(((colour.r + colour.g + colour.b) / 3 - 73) * 255 / 44, 0, 255) : 255;
        }

        /// <summary>The canister's: all of it, but the blue cap and the black around the neck.</summary>
        private static int CanisterPlastic(float u, float v, Color32 colour)
        {
            int light = Math.Clamp(((colour.r + colour.g + colour.b) / 3 - 60) * 255 / 50, 0, 255);
            return light * Math.Clamp((60 - (colour.b - colour.r)) * 255 / 25, 0, 255) / 255;
        }
    }
}
