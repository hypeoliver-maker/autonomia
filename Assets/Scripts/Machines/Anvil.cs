namespace Autonomia
{
    // One saved stack and the existing machine progress field are the entire forging state.
    public static class Anvil
    {
        public const int Blows = 3;

        public static ItemId Plate(ushort id) => (ItemId)id switch
        {
            ItemId.GoldIngot => ItemId.GoldPlate,
            ItemId.IronIngot => ItemId.IronPlate,
            ItemId.CopperIngot => ItemId.CopperPlate,
            ItemId.TinIngot => ItemId.TinPlate,
            ItemId.BronzeIngot => ItemId.BronzePlate,
            ItemId.RefinedIronIngot => ItemId.RefinedIronPlate,
            ItemId.BauxiteIngot => ItemId.BauxitePlate,
            ItemId.TitaniumIngot => ItemId.TitaniumPlate,
            ItemId.SilverIngot => ItemId.SilverPlate,
            ItemId.TungstenIngot => ItemId.TungstenPlate,
            ItemId.PlatinumIngot => ItemId.PlatinumPlate,
            ItemId.IridiumIngot => ItemId.IridiumPlate,
            ItemId.SteelIngot => ItemId.SteelPlate,
            _ => ItemId.None
        };

        public static ItemId Ingot(ushort id) => (ItemId)id switch
        {
            ItemId.GoldPlate => ItemId.GoldIngot,
            ItemId.IronPlate => ItemId.IronIngot,
            ItemId.CopperPlate => ItemId.CopperIngot,
            ItemId.TinPlate => ItemId.TinIngot,
            ItemId.BronzePlate => ItemId.BronzeIngot,
            ItemId.RefinedIronPlate => ItemId.RefinedIronIngot,
            ItemId.BauxitePlate => ItemId.BauxiteIngot,
            ItemId.TitaniumPlate => ItemId.TitaniumIngot,
            ItemId.SilverPlate => ItemId.SilverIngot,
            ItemId.TungstenPlate => ItemId.TungstenIngot,
            ItemId.PlatinumPlate => ItemId.PlatinumIngot,
            ItemId.IridiumPlate => ItemId.IridiumIngot,
            ItemId.SteelPlate => ItemId.SteelIngot,
            _ => ItemId.None
        };

        public static bool Load(BlockEntity bench, Inventory bag)
        {
            if (bench.Type != BlockType.Anvil || !bench.Slots[0].IsEmpty ||
                Plate(bag.SelectedId) == ItemId.None || bag.Selected == Inventory.BookSlot) return false;
            bench.Slots[0] = ItemStack.Of(bag.SelectedId);
            bag.TakeSelected();
            bench.Progress = 0;
            return true;
        }

        public static bool Take(BlockEntity bench, Inventory bag)
        {
            if (bench.Type != BlockType.Anvil || bench.Slots[0].IsEmpty) return false;
            var item = bench.Slots[0];
            int left = bag.Add(item);
            if (left > 0) { bench.Slots[0].count = left; return false; }
            bench.Slots[0] = default;
            bench.Progress = 0;
            return true;
        }

        // Called only on contact. One point of durability per finished plate keeps
        // worn hammers useful and preserves the existing 90-plate lifetime.
        public static bool Strike(BlockEntity bench, Inventory bag, bool dev, out bool broke)
        {
            broke = false;
            if (bench.Type != BlockType.Anvil || bag.SelectedId != (ushort)ItemId.Hammer ||
                bench.Slots[0].count != 1 || bag.Slots[bag.Selected].wear >= ItemInfo.Durability(bag.SelectedId)) return false;
            var plate = Plate(bench.Slots[0].id);
            if (plate == ItemId.None) return false;
            if (++bench.Progress >= Blows)
            {
                bench.Slots[0] = ItemStack.Of(plate);
                bench.Progress = 0;
                broke = !dev && bag.WearSelected(1);
                Sfx.MachineComplete(bench.Pos);
            }
            return true;
        }
    }
}
