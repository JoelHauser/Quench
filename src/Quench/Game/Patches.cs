using System;
using System.Linq;
using System.Reflection;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using EFT.UI.WeaponModding;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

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
                Kind kind = Kind.Of(item);
                if (kind != null && __instance._controllerObject != null)
                {
                    QuenchPlugin.Driver.Add(kind, __instance._controllerObject, __instance, item, Where.Hands);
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
                Kind kind = Kind.Of(item);
                if (kind != null)
                {
                    QuenchPlugin.Driver.Add(kind, __instance.gameObject, __instance, item, Where.Loose);
                }
            }
            catch (Exception e)
            {
                QuenchPlugin.Logger.LogError("Could not make a bottle in the world clear: " + e);
            }
        }
    }

    /// <summary>The inspect window has put an item's model in front of its camera.</summary>
    internal sealed class InspectPatch : ModulePatch
    {
        internal InspectPatch() : base(QuenchPlugin.PluginGuid)
        {
        }

        protected override MethodBase GetTargetMethod() =>
            AccessTools.DeclaredMethod(typeof(WeaponPreview), nameof(WeaponPreview.PositionGameObject));

        [PatchPostfix]
        private static void Postfix(WeaponPreview __instance, GameObject itemGameObject)
        {
            try
            {
                Item item = __instance._currentItem;
                Kind kind = Kind.Of(item);
                if (kind != null && itemGameObject != null)
                {
                    QuenchPlugin.Driver.Add(kind, itemGameObject, __instance, item, Where.Inspected);
                }
            }
            catch (Exception e)
            {
                QuenchPlugin.Logger.LogError("Could not make the inspected bottle clear: " + e);
            }
        }
    }
}
