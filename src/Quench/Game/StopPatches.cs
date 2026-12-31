using System;
using System.Reflection;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace Quench.Game
{
    /// <summary>A click while drinking (the game's own way to cancel) stops at once. The game waits 0.6 s first, and drinks on
    /// meanwhile. In the first 0.6 s its own way is kept: the animation has only just begun. Only for your own bottles that can
    /// hold a rest; the canister is used up whole.</summary>
    internal sealed class StopPatch : ModulePatch
    {
        private const float GameDelay = 0.6f;

        internal StopPatch() : base(QuenchPlugin.PluginGuid)
        {
        }

        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(Player.MedsController), nameof(Player.MedsController.Remove));

        [PatchPrefix]
        private static bool Prefix(Player.MedsController __instance)
        {
            try
            {
                Bottle bottle = QuenchPlugin.StopAnyTime.Value ? QuenchPlugin.Driver.InHands(__instance) : null;
                if (bottle == null || !bottle.Refillable || !__instance._player.IsYourPlayer || bottle.HeldFor < GameDelay)
                {
                    return true;
                }
                if (!bottle.Stopping)
                {
                    Player.MedsController.MedsInHandsOperation operation = __instance.CurrentOperation;
                    if (operation == null)
                    {
                        return true;
                    }
                    bottle.Stopping = true;
                    operation.Remove();
                }
                return false;
            }
            catch (Exception e)
            {
                QuenchPlugin.Logger.LogError("Could not stop the drink at once, the game does it its own way: " + e);
                return true;
            }
        }
    }

    /// <summary>A drink is broken off, by a click or by drawing a weapon. The item keeps what still shows in the bottle, you get
    /// the water for what is gone, and nothing is taken back: the game undoes the hydration of a drink under 2 s, but not the
    /// water it cost. It rounds the item down to whole units right after this and tells everyone.</summary>
    internal sealed class LeftoverPatch : ModulePatch
    {
        internal LeftoverPatch() : base(QuenchPlugin.PluginGuid)
        {
        }

        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(ActiveHealthController.MedEffect), nameof(ActiveHealthController.MedEffect.Residue));

        [PatchPrefix]
        private static void Prefix(ActiveHealthController.MedEffect __instance)
        {
            try
            {
                Item item = __instance.MedItem;
                if (!__instance._interrupted || !QuenchPlugin.StopAnyTime.Value || Kind.Of(item) == null)
                {
                    return;
                }

                Bottle bottle = QuenchPlugin.Driver.InHands(item);
                ActiveHealthController health = __instance.HealthController;
                FoodDrinkComponent drink = __instance._foodDrink;
                if (bottle == null || !bottle.Refillable || health == null || drink == null || !health.Player.IsYourPlayer)
                {
                    return;
                }

                float before = drink.HpPercent, whole = drink.MaxResource * __instance.Amount, left = bottle.Stop();
                // both are 0 until the drinking itself has begun
                bool begun = whole > 0f && (__instance._hydrationPoints != 0f || __instance._energyPoints != 0f);
                if (begun && left < before)
                {
                    IHealthEffect source = __instance.TryCast<IHealthEffect>();
                    float part = (before - left) / whole;
                    drink.HpPercent = left;
                    Give(__instance._hydrationPoints * part, health.Hydration, water => health.ChangeHydration(water, source));
                    Give(__instance._energyPoints * part, health.Energy, energy => health.ChangeEnergy(energy, source));
                }
                __instance._hydrationGainedByEffect = 0f;
                __instance._energyGainedByEffect = 0f;
                QuenchPlugin.Logger.LogInfo("Stopped drinking: " + drink.HpPercent + " of " + drink.MaxResource + " left.");
            }
            catch (Exception e)
            {
                QuenchPlugin.Logger.LogError("Could not work out what is left in the bottle, the game does it its own way: " + e);
            }
        }

        private static void Give(float amount, ValueStruct now, Action<float> change)
        {
            amount = Mathf.Min(amount, now.Maximum - now.Current);
            if (Mathf.Abs(amount) > 0.001f)
            {
                change(amount);
            }
        }
    }
}
