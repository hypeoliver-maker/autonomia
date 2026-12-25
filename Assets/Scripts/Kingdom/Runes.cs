using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Runes: what the last dwarf cuts for gold (Oliver, 25 Dec 2026). Three fit in a machine and change how it works: faster, thriftier,
    /// more out of it, or, for a battery box, more room. All numbers are in KingdomSettings.cs; the machines ask here.
    /// </summary>
    public static class Runes
    {
        public static bool Is(ushort id) => id >= (ushort)ItemId.SpeedRune1 && id <= (ushort)ItemId.StorageRune;

        /// <summary>Machines that take runes at all.</summary>
        public static bool Fits(BlockType machine) => Machines.IsBattery(machine) || Works(machine);

        // Machines that make something with power.
        static bool Works(BlockType t) => DeepItems.AutoSize(t) > 0 || Machines.IsElectricFurnace(t) || Machines.IsProcessor(t) && t != BlockType.Grinder || Machines.IsRefinery(t) || Machines.IsExtractor(t) || Machines.IsAutoFarm(t);

        /// <summary>Does this rune do anything in this machine? A farm only grows what grows, so a bounty rune is no use there.</summary>
        public static bool Fits(BlockType machine, ushort id)
        {
            if (!Is(id)) return false;
            if (id == (ushort)ItemId.StorageRune) return Machines.IsBattery(machine);
            return Works(machine) && !(Machines.IsAutoFarm(machine) && id >= (ushort)ItemId.BountyRune1 && id <= (ushort)ItemId.BountyRune3);
        }

        static float Sum(ItemStack[] runes, ItemId first, float[] each)
        {
            float sum = 0f;
            if (runes != null) foreach (var r in runes) { int i = r.id - (int)first; if (r.count > 0 && i >= 0 && i < each.Length) sum += each[i]; }
            return sum;
        }

        /// <summary>How many times as fast as without runes.</summary>
        public static float Speed(BlockEntity e) => e.Runes == null ? 1f :
            Mathf.Max(0.2f, 1f + Sum(e.Runes, ItemId.SpeedRune1, KingdomSettings.SpeedMore) - Sum(e.Runes, ItemId.BountyRune1, KingdomSettings.BountySlow));

        /// <summary>How many times the power it draws without runes.</summary>
        public static float Power(BlockEntity e) => e.Runes == null ? 1f :
            Mathf.Max(KingdomSettings.LeastPower, 1f + Sum(e.Runes, ItemId.SpeedRune1, KingdomSettings.SpeedPower) + Sum(e.Runes, ItemId.BountyRune1, KingdomSettings.BountyPower) - Sum(e.Runes, ItemId.ThriftRune1, KingdomSettings.ThriftLess));

        /// <summary>The share that comes out on top.</summary>
        public static float Bounty(BlockEntity e) => e.Runes == null ? 0f : Sum(e.Runes, ItemId.BountyRune1, KingdomSettings.BountyMore);

        /// <summary>How many times as much a battery box holds.</summary>
        public static float Storage(BlockEntity e)
        {
            if (e.Runes == null) return 1f;
            int n = 0;
            foreach (var r in e.Runes) if (r.count > 0 && r.id == (ushort)ItemId.StorageRune) n++;
            return 1f + n * KingdomSettings.StorageMore;
        }

        /// <summary>
        /// This many pieces were just made: how many more the bounty runes give now. What is left over is kept for the next time, so
        /// 8% really is 8 in a hundred.
        /// </summary>
        public static int Extra(BlockEntity e, int made)
        {
            float share = Bounty(e);
            if (share <= 0f) return 0;
            e.Bonus += made * share;
            int more = Mathf.FloorToInt(e.Bonus + 0.0001f);
            e.Bonus = Mathf.Max(0f, e.Bonus - more);
            return more;
        }

        /// <summary>Dust into ingots gives nothing extra: a grinder makes the ingot dust again, and metal would come out of nothing.</summary>
        public static bool Bountiful(SmeltRecipe r) => r != null && r.Output != 0 && !ItemInfo.Name(r.Input).ToLowerInvariant().Contains("dust");

        // ---- names, looks, tooltips (asked from Items/Items.cs) -----------------------------------------------------------

        static readonly string[] Roman = { " I", " II", " III" };

        public static string Name(ItemId id)
        {
            if (id == ItemId.GoldCoin) return "Dwarf gold coin";
            if (id >= ItemId.SpeedRune1 && id <= ItemId.SpeedRune3) return "Speed rune" + Roman[id - ItemId.SpeedRune1];
            if (id >= ItemId.ThriftRune1 && id <= ItemId.ThriftRune3) return "Thrift rune" + Roman[id - ItemId.ThriftRune1];
            if (id >= ItemId.BountyRune1 && id <= ItemId.BountyRune3) return "Bounty rune" + Roman[id - ItemId.BountyRune1];
            return id == ItemId.StorageRune ? "Storage rune" : null;
        }

        public static string Name(BlockType b)
        {
            switch (b)
            {
                case BlockType.FortStone: return "Fortress stone";
                case BlockType.FortPlate: return "Fortress plate";
                case BlockType.FortBanner: return "Goblin banner";
                case BlockType.FortHalf: return "Fortress step";
                case BlockType.FortPennant: return "Goblin pennant";
                case BlockType.FortBone: return "Great tooth";
                case BlockType.FortSpike: return "Fortress spike";
                case BlockType.FortIvory: return "Fortress bone";
                case BlockType.DwarfStone: return "Dwarf stone";
                case BlockType.DwarfRune: return "Dwarf rune stone";
                case BlockType.DwarfCracked: return "Cracked dwarf stone";
                case BlockType.DwarfLamp: return "Dwarf lamp";
                case BlockType.DwarfHalf: return "Dwarf step";
                case BlockType.GoblinTotem: return "Goblin totem";
                default: return null;
            }
        }

        public static Color? Colour(ItemId id)
        {
            if (id == ItemId.GoldCoin) return new Color(0.95f, 0.76f, 0.25f);
            if (id >= ItemId.SpeedRune1 && id <= ItemId.SpeedRune3) return new Color(0.35f, 0.75f, 0.95f);
            if (id >= ItemId.ThriftRune1 && id <= ItemId.ThriftRune3) return new Color(0.45f, 0.82f, 0.38f);
            if (id >= ItemId.BountyRune1 && id <= ItemId.BountyRune3) return new Color(0.95f, 0.45f, 0.30f);
            return id == ItemId.StorageRune ? new Color(0.95f, 0.80f, 0.35f) : (Color?)null;
        }

        public static Color? Colour(BlockType b)
        {
            switch (b)
            {
                case BlockType.FortStone: case BlockType.FortHalf: return new Color(0.33f, 0.33f, 0.34f);
                case BlockType.FortPlate: return new Color(0.36f, 0.26f, 0.19f);
                case BlockType.FortBone: case BlockType.FortIvory: return new Color(0.85f, 0.80f, 0.66f);
                case BlockType.FortSpike: return new Color(0.34f, 0.16f, 0.13f);
                case BlockType.FortBanner: case BlockType.FortPennant: return new Color(0.55f, 0.14f, 0.12f);
                case BlockType.DwarfStone: case BlockType.DwarfHalf: return new Color(0.36f, 0.44f, 0.40f);
                case BlockType.DwarfCracked: return new Color(0.32f, 0.42f, 0.33f);
                case BlockType.DwarfRune: return new Color(0.55f, 0.52f, 0.32f);
                case BlockType.DwarfLamp: return new Color(1f, 0.78f, 0.36f);
                case BlockType.GoblinTotem: return new Color(0.48f, 0.32f, 0.20f);
                default: return null;
            }
        }

        public static string Code(ItemId id)
        {
            if (id == ItemId.GoldCoin) return "Go";
            if (id >= ItemId.SpeedRune1 && id <= ItemId.SpeedRune3) return "S" + (id - ItemId.SpeedRune1 + 1);
            if (id >= ItemId.ThriftRune1 && id <= ItemId.ThriftRune3) return "T" + (id - ItemId.ThriftRune1 + 1);
            if (id >= ItemId.BountyRune1 && id <= ItemId.BountyRune3) return "B" + (id - ItemId.BountyRune1 + 1);
            return id == ItemId.StorageRune ? "St" : null;
        }

        static string Percent(float share) => Mathf.RoundToInt(share * 100f) + "%";

        /// <summary>Tooltip lines, or null.</summary>
        public static string Info(ushort id)
        {
            switch ((ItemId)id)
            {
                case ItemId.GoldCoin: return "From goblin dungeons\nThe last dwarf takes it for his runes";
                case ItemId.SpeedRune1: case ItemId.SpeedRune2: case ItemId.SpeedRune3:
                { int i = id - (int)ItemId.SpeedRune1; return "Fits in a powered machine\n" + Percent(KingdomSettings.SpeedMore[i]) + " faster, uses " + Percent(KingdomSettings.SpeedPower[i]) + " more power"; }
                case ItemId.ThriftRune1: case ItemId.ThriftRune2: case ItemId.ThriftRune3:
                    return "Fits in a powered machine\nUses " + Percent(KingdomSettings.ThriftLess[id - (int)ItemId.ThriftRune1]) + " less power";
                case ItemId.BountyRune1: case ItemId.BountyRune2: case ItemId.BountyRune3:
                { int i = id - (int)ItemId.BountyRune1; return "Fits in a powered machine\n" + Percent(KingdomSettings.BountyMore[i]) + " more comes out\n" + Percent(KingdomSettings.BountySlow[i]) + " slower, uses " + Percent(KingdomSettings.BountyPower[i]) + " more power"; }
                case ItemId.StorageRune: return "Fits in a battery box\nHolds " + Percent(KingdomSettings.StorageMore) + " more";
            }
            if (id == (ushort)BlockType.GoblinTotem) return "Crafts into the chunk totem";
            return Mining.Unbreakable((BlockType)Mathf.Min(id, 255)) ? "Nothing breaks it" : null;
        }
    }
}
