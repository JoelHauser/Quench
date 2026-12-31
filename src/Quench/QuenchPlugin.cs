using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Quench.Game;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace Quench
{
    /// <summary>The vanilla water bottle, the Aquamari and the water canister, see-through, with water in them. A drink can be stopped
    /// at any point (<see cref="StopPatch"/>); everything else is visual only.</summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class QuenchPlugin : BasePlugin
    {
        public const string PluginGuid = "com.mybutthasarash.quench";
        public const string PluginName = "Quench";

        /// <summary>Must match the csproj's Version. Two places, and they have to agree.</summary>
        public const string PluginVersion = "2.0.0";

        internal static ManualLogSource Logger;
        internal static BottleDriver Driver;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> Loose;
        internal static ConfigEntry<bool> Aquamari;
        internal static ConfigEntry<bool> Canister;
        internal static ConfigEntry<bool> StopAnyTime;
        internal static ConfigEntry<float> Slosh;
        internal static ConfigEntry<float> Tint;
        internal static ConfigEntry<float> Solid;
        internal static ConfigEntry<float> Cloudy;
        internal static ConfigEntry<float> Edge;
        internal static ConfigEntry<float> Shine;

        public override void Load()
        {
            Logger = Log;

            Enabled = Config.Bind("1. General", "Clear water bottles", true,
                "Water bottles are see-through and show the water in them. Off: the game's own bottle.");
            Loose = Config.Bind("1. General", "Bottles lying around", true,
                "Water bottles in the world are clear too, not only the one you drink from.");
            Aquamari = Config.Bind("1. General", "Clear Aquamari bottles", true,
                "The Aquamari filter bottle is see-through too. Off: the game's solid white one.");
            Canister = Config.Bind("1. General", "Clear water canisters", true,
                "You can see the water through the canister with purified water. Off: the game's solid white one.");
            StopAnyTime = Config.Bind("1. General", "Stop drinking at any point", true,
                "Click while drinking from a water bottle or an Aquamari to stop at once. The rest stays in the bottle. Off: the game's own, slower way.");
            Slosh = Config.Bind("2. Look", "Water movement", 1f, new ConfigDescription(
                "How much the water moves. 1 is like real water, 0 keeps the surface level.",
                new AcceptableValueRange<float>(0f, 2f)));
            Tint = Config.Bind("2. Look", "Water colour strength", 0.6f, new ConfigDescription(
                "How blue the water is. Lower is clearer.",
                new AcceptableValueRange<float>(0.05f, 1f)));
            Solid = Config.Bind("2. Look", "Plastic visibility", 0.45f, new ConfigDescription(
                "How easy the plastic is to see. Lower is clearer.",
                new AcceptableValueRange<float>(0.05f, 0.8f)));
            Cloudy = Config.Bind("2. Look", "Canister visibility", 0.75f, new ConfigDescription(
                "How cloudy the canister's plastic is. Lower is clearer.",
                new AcceptableValueRange<float>(0.3f, 0.95f)));
            Edge = Config.Bind("2. Look", "Plastic edges", 0.85f, new ConfigDescription(
                "How strongly the bottle's outline shows.",
                new AcceptableValueRange<float>(0f, 1f)));
            Shine = Config.Bind("2. Look", "Plastic shine", 1f, new ConfigDescription(
                "How strongly the clear plastic reflects light.",
                new AcceptableValueRange<float>(0f, 3f)));

            Il2CppInjection.RegisterAll(typeof(QuenchPlugin).Assembly, Log);

            GameObject host = new GameObject("Quench");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            Driver = host.AddComponent<BottleDriver>();

            // each on its own: without the loose-loot patch the bottle in the hands still works
            bool hands = TryEnable(() => new HandsPatch().Enable(), "the bottle in the hands");
            bool loose = TryEnable(() => new LootPatch().Enable(), "bottles lying around");
            TryEnable(() => new InspectPatch().Enable(), "the inspect window");
            TryEnable(() => new LeftoverPatch().Enable(), "a drink that is broken off");
            TryEnable(() => new StopPatch().Enable(), "stopping a drink");
            if (hands || loose)
            {
                Log.LogInfo(PluginName + " " + PluginVersion + " loaded.");
            }
        }

        private static bool TryEnable(Action enable, string what)
        {
            try
            {
                enable();
                return true;
            }
            catch (Exception e)
            {
                Logger.LogError(PluginName + ": a patch failed, so " + what + " stays as the game has it: " + e);
                return false;
            }
        }
    }
}
