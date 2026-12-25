using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>What the last dwarf sells, and his side of the inventory screen: a shelf of runes, each with its price in gold coins.</summary>
    public static class TradePanel
    {
        public const float Height = 652;

        public static readonly ItemId[] Goods =
        {
            ItemId.SpeedRune1, ItemId.SpeedRune2, ItemId.SpeedRune3, ItemId.ThriftRune1, ItemId.ThriftRune2, ItemId.ThriftRune3,
            ItemId.BountyRune1, ItemId.BountyRune2, ItemId.BountyRune3, ItemId.StorageRune,
        };
        public static int Price(int i) => i == 9 ? KingdomSettings.StoragePrice : KingdomSettings.RunePrice[i % 3];

        /// <summary>One of these for its price, out of and into this bag. False: not enough coins, or no room.</summary>
        public static bool Buy(Inventory bag, int i)
        {
            if (i < 0 || i >= Goods.Length) return false;
            int price = Price(i);
            const ushort coin = (ushort)ItemId.GoldCoin;
            if (bag.CountOf(coin) < price || bag.Add(ItemStack.Of(Goods[i], 1)) > 0) return false;
            for (int k = bag.Slots.Length - 1; k >= 0 && price > 0; k--)
            {
                if (bag.Slots[k].id != coin || bag.Slots[k].IsEmpty) continue;
                int n = Mathf.Min(price, bag.Slots[k].count);
                price -= n;
                if ((bag.Slots[k].count -= n) <= 0) bag.Slots[k] = default;
            }
            return true;
        }

        static readonly string[] Shelf = { "Speed", "Thrift", "Bounty" }, About = { "faster machines", "less power", "more comes out" };

        public static void Draw(GameManager gm, Rect top, float s)
        {
            int coins = gm.Inventory.CountOf((ushort)ItemId.GoldCoin);
            Text(At(top, 0, 0, 300, 24), "\"Gold first. Then the good runes.\"", 15, Muted, -1);
            Icon(At(top, 372, -2, 28, 28), (ushort)ItemId.GoldCoin);
            Text(At(top, 402, 0, 66, 24), coins.ToString(), 18, Gold, -1, true);
            for (int row = 0; row < 3; row++)
            {
                float y = 34 + row * 66;
                Text(At(top, 0, y + 6, 92, 24), Shelf[row], 16, Ink, -1, true);
                Text(At(top, 0, y + 28, 100, 20), About[row], 12, Muted, -1);
                for (int k = 0; k < 3; k++) Card(At(top, 104 + k * 122, y, 116, 58), row * 3 + k, coins, s);
            }
            Text(At(top, 0, 238, 92, 24), "Storage", 16, Ink, -1, true); Text(At(top, 0, 260, 100, 20), "battery boxes", 12, Muted, -1);
            Card(At(top, 104, 232, 116, 58), 9, coins, s);
            Text(At(top, 236, 238, 232, 20), "For the rune slots of machines.", 13, Muted, -1);
            Text(At(top, 236, 258, 232, 20), "Coins lie in goblin dungeons.", 13, Muted, -1);
        }

        static void Card(Rect r, int i, int coins, float s)
        {
            var e = Event.current; bool can = coins >= Price(i), hover = r.Contains(e.mousePosition);
            Glass.Box(r, hover && can ? Glass.A(Glass.Gold, .24f) : new Color(.52f, .80f, 1f, .10f), 9 * s);
            Glass.Ring(r, can ? hover ? Glass.Gold : Glass.A(Glass.Gold, .5f) : new Color(.62f, .86f, 1f, .2f), Mathf.Max(1f, 1.3f * s), 9 * s);
            var keep = GUI.color;
            if (!can) GUI.color = new Color(1f, 1f, 1f, .45f);
            Icon(At(r, 7, 8, 42, 42), (ushort)Goods[i]);
            Icon(At(r, 56, 17, 24, 24), (ushort)ItemId.GoldCoin);
            GUI.color = keep;
            Text(At(r, 82, 17, 32, 24), Price(i).ToString(), 17, can ? Gold : Red, -1, true);
            if (!hover) return;
            ContainerUI.Hint(ItemInfo.Name((ushort)Goods[i]) + "\n" + Runes.Info((ushort)Goods[i]) + (can ? "\nClick to buy" : "\nNot enough gold coins"));
            if (e.type != EventType.MouseDown || e.button != 0) return;
            if (can) ContainerOps.Run(new UiOp { Kind = UiOpKind.Trade, Index = i });
            e.Use();
        }
    }
}
