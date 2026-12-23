using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    // Writes what the quarries, the gears, the windmill and the charging tables take in, down to raw materials, as
    // Logs/CraftReport.md: -batchmode -quit -executeMethod Autonomia.EditorTools.CraftReport.Run
    // Assumes the best normal route: ore smelted straight to its ingot; dusts from the macerator (1 ore = 2 dust).
    public static class CraftReport
    {
        // Found or dug as they are.
        static readonly HashSet<ushort> Raw = new HashSet<ushort>
        {
            (ushort)ItemId.Stick, (ushort)ItemId.Flint, (ushort)ItemId.Coal, (ushort)ItemId.IronOreChunk, (ushort)ItemId.CopperOreChunk,
            (ushort)ItemId.TinOreChunk, (ushort)ItemId.Cobaltine, (ushort)ItemId.Sapphire, (ushort)ItemId.Ruby, (ushort)ItemId.Voltite,
            (ushort)ItemId.RawRubber, (ushort)BlockType.Log, (ushort)BlockType.SoftStone, (ushort)BlockType.Sand,
        };

        [MenuItem("Autonomia/Checks/Craft report")]
        public static void Run()
        {
            var text = new StringBuilder();
            void Section(string title, params ushort[] outputs)
            {
                text.AppendLine().AppendLine("## " + title);
                foreach (var id in outputs)
                {
                    var r = Recipes.All.First(x => x.Output == id);
                    var direct = Direct(r);
                    text.AppendLine().AppendLine($"**{ItemInfo.Name(id)}**" + (r.Count > 1 ? $" (makes {r.Count})" : ""));
                    text.AppendLine("- In the grid: " + string.Join(", ", direct.Select(kv => $"{kv.Value} x {ItemInfo.Name(kv.Key)}")));
                    var total = new Dictionary<ushort, double>();
                    Walk(id, r.Count, total, new HashSet<ushort>());
                    text.AppendLine("- From scratch: " + string.Join(", ", total.OrderByDescending(kv => kv.Value).Select(kv => $"{Math.Ceiling(kv.Value - 1e-6):0} {ItemInfo.Name(kv.Key).ToLowerInvariant()}")));
                }
            }
            text.AppendLine("# What the new things (and the quarries) take");
            Section("Gears", (ushort)ItemId.WoodenGear, (ushort)ItemId.IronGear, (ushort)ItemId.BronzeGear, (ushort)ItemId.GoldGear, (ushort)ItemId.SapphireGear);
            Section("Quarries", (ushort)BlockType.Quarry, (ushort)BlockType.AdvancedQuarry);
            Section("Windmill", (ushort)BlockType.Windmill, (ushort)ItemId.WindTurbine);
            Section("Charging tables", (ushort)BlockType.ChargingTable, (ushort)BlockType.IndustrialChargingTable, (ushort)BlockType.AdvancedChargingTable);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/CraftReport.md", text.ToString());
            Debug.Log("[CraftReport] written\n" + text);
        }

        static Dictionary<ushort, int> Direct(Recipe r)
        {
            var list = new Dictionary<ushort, int>();
            void Add(ushort id) { if (ItemInfo.IsCraftingTool(id)) return; list.TryGetValue(id, out var n); list[id] = n + 1; }   // a flint saw stays
            if (r.Pattern != null)
                foreach (var row in r.Pattern) foreach (var c in row) { if (c != '.' && c != ' ') Add(r.Key[c]); }
            else foreach (var i in r.Ingredients) Add(i);
            return list;
        }

        static void Add(Dictionary<ushort, double> total, ushort id, double n) { total.TryGetValue(id, out var have); total[id] = have + n; }

        static void Walk(ushort id, double amount, Dictionary<ushort, double> total, HashSet<ushort> busy)
        {
            if (Raw.Contains(id) || !busy.Add(id)) { Add(total, id, amount); return; }
            // Dust from the macerator.
            foreach (var ore in new[] { ItemId.IronOreChunk, ItemId.CopperOreChunk, ItemId.TinOreChunk, ItemId.Coal })
                if ((ushort)Machines.MacerateResult((ushort)ore) == id)
                {
                    Walk((ushort)ore, amount / PowerSettings.MaceratorDust, total, busy);
                    busy.Remove(id);
                    return;
                }
            var recipe = Recipes.All.FirstOrDefault(r => r.Output == id);
            // An ore chunk or the block's own dust, whichever the game smelts first: ore before dust or pebble.
            var smelts = Recipes.Smelting.Where(s => s.Output == id).ToList();
            var smelt = smelts.FirstOrDefault(s => Raw.Contains(s.Input)) ?? smelts.FirstOrDefault();
            var ingot = Anvil.Ingot(id);
            if (recipe != null)
                foreach (var kv in Direct(recipe)) Walk(kv.Key, amount * kv.Value / recipe.Count, total, busy);
            else if (ingot != ItemId.None) Walk((ushort)ingot, amount, total, busy);
            else if (smelt != null) Walk(smelt.Input, amount / smelt.Count, total, busy);
            else Add(total, id, amount);
            busy.Remove(id);
        }
    }
}
