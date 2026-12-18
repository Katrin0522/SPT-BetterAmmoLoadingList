using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BetterAmmoLoadingList.Enums;
using BetterAmmoLoadingList.Models;
using BetterAmmoLoadingList.Utils;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using AmmoCounts = Il2CppSystem.Collections.Generic.Dictionary<string, int>;

namespace BetterAmmoLoadingList.Patch
{
    public class CatchMenuLoadAmmoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Constructor(typeof(LoadAmmoContextInteractions), [
                typeof(AmmoCounts),
                typeof(ItemUiContext)
            ]);
        }

        [PatchPostfix]
        public static void Postfix(LoadAmmoContextInteractions __instance, AmmoCounts __0)
        {
            var settings = SettingsModel.Instance;
            if (!settings.GlobalEnable.Value || __instance.TryCast<LoadMagContextInteractions>() == null)
                return;

            var compatibleAmmo = __0;
            var builds = PlayerHelper.GetSession()?.MagBuildsStorage;
            var interactions = __instance._dynamicInteractions;
            if (compatibleAmmo == null || compatibleAmmo.Count == 0)
                return;
            if (builds == null || interactions == null || interactions.Count == 0)
            {
                BetterAmmoLoadingListPlugin.logger.LogWarning(
                    $"Load Ammo menu: template storage available={builds != null}, entries={interactions?.Count ?? 0}, compatible={compatibleAmmo.Count}.");
                return;
            }

            var entries = new List<(string Id, DynamicContextInteraction Interaction, string AmmoId, AmmoTemplate Ammo, int Count)>();
            var enumerator = interactions.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var entry = enumerator.Current;
                string ammoId = entry.Key;
                bool found = compatibleAmmo.TryGetValue(ammoId, out int count);
                if (!found)
                {
                    ammoId = entry.Value.Id;
                    found = ammoId != null && compatibleAmmo.TryGetValue(ammoId, out count);
                }
                var ammo = found
                    ? builds.GetAmmoTemplate(new MongoID(ammoId))
                    : null;
                entries.Add((entry.Key, entry.Value, ammoId, ammo, count));
            }

            var stat = settings.StatAmmo.Value;
            var known = entries.Where(entry => entry.Ammo != null).ToList();
            if (known.Count == 0)
            {
                BetterAmmoLoadingListPlugin.logger.LogWarning(
                    $"Load Ammo menu: no matching ammo templates for {interactions.Count} entries and {compatibleAmmo.Count} compatible types.");
                return;
            }

            float min = known.Min(entry => GetStat(entry.Ammo, stat));
            float max = known.Max(entry => GetStat(entry.Ammo, stat));
            var sorted = settings.SortOrder.Value == SortOrderType.Descending
                ? known.OrderByDescending(entry => GetStat(entry.Ammo, stat))
                : known.OrderBy(entry => GetStat(entry.Ammo, stat));

            // Reuse the game's entries so loading callbacks, icons and availability stay intact.
            var reordered = sorted.Select(entry => (
                entry.Id,
                entry.Interaction,
                Label: FormatLabel(entry.AmmoId, entry.Count, entry.Ammo, settings, stat, min, max)
            )).ToList();

            interactions.Clear();
            foreach (var entry in reordered)
            {
                entry.Interaction.Key = entry.Label;
                interactions.Add(entry.Id, entry.Interaction);
            }

            foreach (var entry in entries.Where(entry => entry.Ammo == null))
                interactions.Add(entry.Id, entry.Interaction);
        }

        private static float GetStat(AmmoTemplate ammo, StatAmmoType stat)
        {
            return stat switch
            {
                StatAmmoType.Damage => ammo.Damage,
                StatAmmoType.VelocitySpeed => ammo.InitialSpeed,
                _ => ammo.PenetrationPower
            };
        }

        private static string FormatLabel(string id, int count, AmmoTemplate ammo, SettingsModel settings,
            StatAmmoType selectedStat, float min, float max)
        {
            string name = new MongoID(id).LocalizedName();
            string label = $"<b><color=#C6C4B2>{name}</color> <color=#ADB8BC>({count})</color>";
            if (!settings.ShowAllStats.Value)
                return label + FormatStat(selectedStat, ammo, settings, selectedStat, min, max) + "</b>";

            if (settings.IsWrapText.Value)
                label += "\n";

            return label
                + FormatStat(StatAmmoType.Damage, ammo, settings, selectedStat, min, max)
                + FormatStat(StatAmmoType.PenetrationPower, ammo, settings, selectedStat, min, max)
                + FormatStat(StatAmmoType.VelocitySpeed, ammo, settings, selectedStat, min, max)
                + "</b>";
        }

        private static string FormatStat(StatAmmoType stat, AmmoTemplate ammo, SettingsModel settings,
            StatAmmoType selectedStat, float min, float max)
        {
            float value = GetStat(ammo, stat);
            string text = stat == StatAmmoType.VelocitySpeed ? $"{value} {"m/s".Localized()}" : $"{value}";
            if (stat != selectedStat)
                return $"<color=#ADB8BC> [{text}]</color>";
            if (!settings.ColorGradient.Value)
                return $" [{text}]";

            float ratio = max == min ? 1f : (value - min) / (max - min);
            Color32 color = Color.Lerp(settings.ColorGradientWorst.Value, settings.ColorGradientBest.Value, ratio);
            return $" <color=#{color.r:X2}{color.g:X2}{color.b:X2}>[{text}]</color>";
        }
    }
}
