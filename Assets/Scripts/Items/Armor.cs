using UnityEngine;

namespace Autonomia
{
    /// <summary>The five places a player can wear something (the character screen, PlayerState.Equip).</summary>
    public enum EquipSlot : byte { Head, Torso, Legs, Pack, Watch }

    /// <summary>
    /// Armor numbers. All of them can be changed here (and nowhere else): the defence of every piece, the cap on the
    /// total, the least damage a hit can ever do. Defence is a percentage: 10 worn defence takes 10 % off every hit.
    /// </summary>
    public static class ArmorSettings
    {
        // One value per tier, in order: Iron, Ruby, Refined, Sapphire, Kelvar, Advanced Kelvar, Titanium-platinum.
        // Whole sets: 14, 20, 27, 35, 44, 53 and 62 (Oliver's balance pass, 26 Dec 2026; before: 12, 16, 21, 28, 36, 45, 57). The enemies of tier 2
        // hit harder since then, so what you wear has to count for more.
        public static int[] HeadDefence  = { 3, 5,  7,  9, 11, 13, 15 };
        public static int[] TorsoDefence = { 6, 9, 11, 15, 19, 23, 27 };
        public static int[] LegsDefence  = { 5, 6,  9, 11, 14, 17, 20 };
        /// <summary>The worn lantern helmet counts as a (weak) helmet.</summary>
        public static int LanternHelmetDefence = 2;
        /// <summary>No matter how much is worn, damage is never reduced by more than this many percent.</summary>
        public static int MaxReductionPercent = 80;
        /// <summary>A hit that did damage always does at least this many half-hearts.</summary>
        public static int MinDamage = 1;
    }

    /// <summary>Armor and back/wrist gear: which item goes where, how much it protects, how a hit is reduced.</summary>
    public static class Armor
    {
        public const int SlotCount = 5;
        public const int Tiers = 7;
        public const int PiecesPerTier = 3;   // helmet, chestplate, greaves (legs and feet)

        public static readonly string[] TierNames =
            { "Iron", "Ruby", "Refined", "Sapphire", "Kelvar", "Advanced Kelvar", "Titanium-platinum" };
        /// <summary>The tier power armor counts as (DeepDark/PowerSuit.cs): it has its own numbers, names and look.</summary>
        public const int PowerTier = Tiers;
        static readonly string[] PieceNames = { "helmet", "chestplate", "greaves" };
        static readonly string[] SlotNames = { "Head", "Torso", "Legs and feet", "Back pack", "Wristwatch" };
        static readonly string[] PieceCodes = { "H", "C", "G" };
        static readonly string[] TierCodes = { "I", "R", "F", "S", "K", "A", "T" };

        public static string SlotName(EquipSlot s) => SlotNames[(int)s];

        static bool IsPlain(ushort id) => id >= (ushort)ItemId.IronHelmet && id < (ushort)ItemId.IronHelmet + Tiers * PiecesPerTier;
        public static bool IsArmorPiece(ushort id) => IsPlain(id) || PowerSuit.IsArmor(id);
        public static int TierOf(ushort id) => PowerSuit.IsArmor(id) ? PowerTier : IsPlain(id) ? (id - (ushort)ItemId.IronHelmet) / PiecesPerTier : -1;
        static int PieceOf(ushort id) => PowerSuit.IsArmor(id) ? id - (ushort)ItemId.PowerHelmet : (id - (ushort)ItemId.IronHelmet) % PiecesPerTier;

        public static ItemId Piece(int tier, EquipSlot slot) => (ItemId)((int)ItemId.IronHelmet + tier * PiecesPerTier + (int)slot);

        /// <summary>The slot an item is worn in, or false if it cannot be worn.</summary>
        public static bool SlotOf(ushort id, out EquipSlot slot)
        {
            slot = EquipSlot.Head;
            if (IsArmorPiece(id)) { slot = (EquipSlot)PieceOf(id); return true; }
            switch ((ItemId)id)
            {
                case ItemId.LanternHelmet: slot = EquipSlot.Head; return true;
                case ItemId.Jetpack: case ItemId.BatteryPack: case ItemId.Hoverpack: slot = EquipSlot.Pack; return true;
                case ItemId.Wristwatch: slot = EquipSlot.Watch; return true;
            }
            return false;
        }

        /// <summary>Every worn item has a stack size of one.</summary>
        public static bool IsEquipment(ushort id) => SlotOf(id, out _);

        /// <summary>Does this equipment slot take this item? (An empty cursor is always fine: it takes the item out.)</summary>
        public static bool Accepts(int slot, ushort id) => id == 0 || (SlotOf(id, out var s) && (int)s == slot);

        /// <summary>The defence one worn item adds (percent).</summary>
        public static int DefenceOf(ushort id)
        {
            if (id == (ushort)ItemId.LanternHelmet) return ArmorSettings.LanternHelmetDefence;
            if (PowerSuit.IsArmor(id)) return PowerSuit.Defence(new ItemStack { id = id, count = 1 });
            if (!IsPlain(id)) return 0;
            int tier = TierOf(id);
            var table = PieceOf(id) == 0 ? ArmorSettings.HeadDefence : PieceOf(id) == 1 ? ArmorSettings.TorsoDefence : ArmorSettings.LegsDefence;
            return tier < table.Length ? table[tier] : 0;
        }

        /// <summary>The same with the upgrades of this very piece.</summary>
        public static int DefenceOf(ItemStack st) => PowerSuit.IsArmor(st.id) ? PowerSuit.Defence(st) : DefenceOf(st.id);

        /// <summary>Total defence of what is worn (before the cap).</summary>
        public static int TotalDefence(ItemStack[] equip)
        {
            int total = 0;
            if (equip == null) return 0;
            for (int i = 0; i < equip.Length && i < SlotCount; i++) if (!equip[i].IsEmpty) total += DefenceOf(equip[i]);
            return total;
        }

        /// <summary>The share of every hit that is taken off (percent), after the cap.</summary>
        public static int ReductionPercent(ItemStack[] equip) =>
            Mathf.Clamp(TotalDefence(equip), 0, Mathf.Max(0, ArmorSettings.MaxReductionPercent));

        /// <summary>The same against claws that go through armor (EnemyStrike.Pierce): this share of what plain armor does is lost.
        /// Power armor is not pierced (Oliver, 26 Dec 2026: only in power armor do you slaughter a bear).</summary>
        public static float ReductionPercent(ItemStack[] equip, float pierce)
        {
            if (pierce <= 0f || equip == null) return ReductionPercent(equip);
            float total = 0f;
            for (int i = 0; i < equip.Length && i < SlotCount; i++)
                if (!equip[i].IsEmpty) total += DefenceOf(equip[i]) * (PowerSuit.IsArmor(equip[i].id) ? 1f : 1f - Mathf.Clamp01(pierce));
            return Mathf.Clamp(total, 0f, Mathf.Max(0, ArmorSettings.MaxReductionPercent));
        }

        /// <summary>A hit of this many half-hearts, after the worn armor. Never below MinDamage while the hit did damage.</summary>
        public static int Reduce(int points, ItemStack[] equip)
        {
            if (points <= 0) return points;
            int percent = ReductionPercent(equip);
            if (percent <= 0) return points;
            int left = Mathf.RoundToInt(points * (100 - percent) / 100f);
            return Mathf.Max(Mathf.Max(0, ArmorSettings.MinDamage), left);
        }

        /// <summary>
        /// The same for a player who keeps being hit: the fraction that rounding would lose is carried to the next hit, so 14 %
        /// iron armor also helps against small hits. A carry of 0.5 (a new player) rounds the first hit as above.
        /// </summary>
        public static int Reduce(int points, ItemStack[] equip, ref float carry, float pierce = 0f)
        {
            if (points <= 0) return points;
            float exact = points * (100f - ReductionPercent(equip, pierce)) / 100f + carry;
            int left = Mathf.Max(Mathf.Max(0, ArmorSettings.MinDamage), Mathf.FloorToInt(exact + 0.0001f));
            carry = Mathf.Clamp(exact - left, 0f, 0.9999f);
            return left;
        }

        public static ushort[] Ids(ItemStack[] equip)
        {
            var ids = new ushort[SlotCount];
            if (equip != null) for (int i = 0; i < SlotCount && i < equip.Length; i++) ids[i] = equip[i].IsEmpty ? (ushort)0 : equip[i].id;
            return ids;
        }

        // ---- item names, colours and codes (ItemInfo asks here for ids it does not know) ------------------

        public static string NameOf(ushort id)
        {
            if (IsPlain(id)) return TierNames[TierOf(id)] + " " + PieceNames[PieceOf(id)];
            switch ((ItemId)id)
            {
                case ItemId.HeavyCompressedCarbon: return "Heavy compressed carbon";
                case ItemId.TitaniumPlatinumPlate: return "Titanium-infused platinum plate";
                case ItemId.Jetpack: return "Jetpack";
                case ItemId.BatteryPack: return "Battery pack";
                case ItemId.Hoverpack: return "Hoverpack";
                case ItemId.Wristwatch: return "Wristwatch";
            }
            return null;
        }

        static readonly Color[] TierColours =
        {
            new Color(0.62f, 0.65f, 0.72f), new Color(0.74f, 0.10f, 0.22f), new Color(0.41f, 0.50f, 0.63f), new Color(0.16f, 0.35f, 0.73f),
            new Color(0.18f, 0.20f, 0.25f), new Color(0.34f, 0.40f, 0.52f), new Color(0.82f, 0.88f, 0.95f),
        };

        public static Color? ColourOf(ushort id)
        {
            if (IsPlain(id)) return TierColours[TierOf(id)];
            switch ((ItemId)id)
            {
                case ItemId.HeavyCompressedCarbon: return new Color(0.12f, 0.13f, 0.16f);
                case ItemId.TitaniumPlatinumPlate: return new Color(0.82f, 0.88f, 0.95f);
                case ItemId.Jetpack: return new Color(0.70f, 0.30f, 0.20f);
                case ItemId.BatteryPack: return new Color(0.25f, 0.60f, 0.30f);
                case ItemId.Hoverpack: return new Color(0.30f, 0.55f, 0.80f);
                case ItemId.Wristwatch: return new Color(0.80f, 0.70f, 0.30f);
            }
            return null;
        }

        public static string CodeOf(ushort id)
        {
            if (IsPlain(id)) return TierCodes[TierOf(id)] + PieceCodes[PieceOf(id)];
            switch ((ItemId)id)
            {
                case ItemId.HeavyCompressedCarbon: return "HC";
                case ItemId.TitaniumPlatinumPlate: return "TP";
                case ItemId.Jetpack: return "Jp";
                case ItemId.BatteryPack: return "Bp";
                case ItemId.Hoverpack: return "Hp";
                case ItemId.Wristwatch: return "Wr";
            }
            return null;
        }
    }
}
