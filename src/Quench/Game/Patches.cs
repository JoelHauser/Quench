using System;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Quench.Game
{
    /// <summary>Food, drink or meds come into someone's hands: the model exists, its animation hasn't started.</summary>
    internal sealed class HandsPatch : ModulePatch
    {
        internal HandsPatch() : base(QuenchPlugin.PluginGuid)
        {
        }

        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(Player.MedsController), nameof(Player.MedsController.Spawn));

        [PatchPrefix]
        private static void Prefix(Player.MedsController __instance)
        {
            try
            {
                Item item = __instance.Item;
                if (Bottle.IsWater(item) && __instance._controllerObject != null)
                {
                    QuenchPlugin.Driver.Add(__instance._controllerObject, __instance, item, true);
                    QuenchPlugin.Driver.Drink(__instance, item, __instance._amount);
                }
            }
            catch (Exception e)
            {
                QuenchPlugin.Logger.LogError("Could not make the bottle in the hands clear: " + e);
            }
        }
    }

    /// <summary>An item starts lying in the world. There is a second, empty Init whose body thousands of other methods share:
    /// only the one that takes the item may be patched.</summary>
    internal sealed class LootPatch : ModulePatch
    {
        internal LootPatch() : base(QuenchPlugin.PluginGuid)
        {
        }

        protected override MethodBase GetTargetMethod() =>
            AccessTools.GetDeclaredMethods(typeof(LootItem))
                .Single(m => m.Name == nameof(LootItem.Init) && m.GetParameters().Any(p => p.ParameterType == typeof(Item)));

        [PatchPostfix]
        private static void Postfix(LootItem __instance, Item item)
        {
            try
            {
                if (Bottle.IsWater(item))
                {
                    QuenchPlugin.Driver.Add(__instance.gameObject, __instance, item, false);
                }
            }
            catch (Exception e)
            {
                QuenchPlugin.Logger.LogError("Could not make a bottle in the world clear: " + e);
            }
        }
    }
}
