using System.Collections;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The farming part of the two-game check (Net/MultiplayerTest.cs, "-mptest"): a friend tills, plants, picks a wild crop and
    /// uses an automatic farming block in the host's world, all through requests to the host.
    /// </summary>
    public sealed partial class MultiplayerTest
    {
        Vector3Int FarmGround => new Vector3Int(S.x + 5, L - 1, S.z + 5);
        Vector3Int FarmBlock => new Vector3Int(S.x - 5, L, S.z + 5);

        void HostFarm(VoxelWorld world)
        {
            void Put(Vector3Int p, BlockType b) => world.SetBlock(p.x, p.y, p.z, b);
            Put(FarmGround, BlockType.Grass);
            Put(FarmGround + Vector3Int.right, BlockType.Grass);
            Put(FarmGround + Vector3Int.right + Vector3Int.up, BlockType.Onion3);
            Put(FarmBlock + Vector3Int.down, BlockType.AdvancedIndustrialBatteryBox);
            Machines.Instance.Get(FarmBlock + Vector3Int.down).Energy = 2000f;
            Put(FarmBlock, BlockType.AutoFarm);
            Machines.Instance.Get(FarmBlock).Slots[(int)CropKind.Kale] = ItemStack.Of(ItemId.KaleSeeds, 5);
            Put(FarmBlock + new Vector3Int(-1, -1, 0), BlockType.TilledSoil);
            Put(FarmBlock + new Vector3Int(-1, 0, 0), BlockType.Kale3);
        }

        IEnumerator ClientFarm(VoxelWorld world, Inventory inv)
        {
            BlockType At(Vector3Int p) => world.GetBlock(p.x, p.y, p.z);
            var wild = FarmGround + Vector3Int.right + Vector3Int.up;
            gm.Player.Teleport(FarmGround + new Vector3(-0.5f, 1.01f, -1.5f));
            Select(inv, (ushort)ItemId.Hoe);
            yield return new WaitForSeconds(0.6f);
            Check(inv.SelectedId == (ushort)ItemId.Hoe && At(wild) == BlockType.Onion3, "client has a hoe and sees the host's wild onion");
            NetClient.SendAct(ActKind.UseOrPlace, FarmGround, FarmGround + Vector3Int.up, false);
            yield return Until(() => At(FarmGround) == BlockType.TilledSoil, 5f);
            Check(At(FarmGround) == BlockType.TilledSoil, "client tilled the ground");
            yield return new WaitForSeconds(0.4f);
            NetClient.SendAct(ActKind.UseOrPlace, wild, wild + Vector3Int.up, false);
            yield return Until(() => At(wild) == BlockType.Air && inv.CountOf((ushort)ItemId.OnionSeeds) > 0, 5f);
            int seeds = inv.CountOf((ushort)ItemId.OnionSeeds);
            Check(At(wild) == BlockType.Air && seeds > 0 && inv.CountOf((ushort)ItemId.Onion) > 0, $"client picked it and got the onions and {seeds} seeds");
            Select(inv, (ushort)ItemId.OnionSeeds);
            yield return new WaitForSeconds(0.6f);
            NetClient.SendAct(ActKind.UseOrPlace, FarmGround, FarmGround + Vector3Int.up, false);
            yield return Until(() => At(FarmGround + Vector3Int.up) == BlockType.Onion1 && inv.CountOf((ushort)ItemId.OnionSeeds) == seeds - 1, 5f);
            Check(At(FarmGround + Vector3Int.up) == BlockType.Onion1 && inv.CountOf((ushort)ItemId.OnionSeeds) == seeds - 1, "client planted one of them");

            gm.Player.Teleport(FarmBlock + new Vector3(0.5f, 0.01f, -1.5f));
            yield return new WaitForSeconds(0.6f);
            Check(At(FarmBlock + Vector3Int.left) == BlockType.Kale1, "client sees the kale the farming block picked and replanted");
            NetClient.SendAct(ActKind.UseOrPlace, FarmBlock, FarmBlock + Vector3Int.up, false);
            yield return Until(() => gm.Screen == UiScreen.Machine && gm.ScreenEntity?.Type == BlockType.AutoFarm, 5f);
            Check(gm.ScreenEntity?.Type == BlockType.AutoFarm, "the host opened the farming block for the client");
            var farm = Machines.Instance.Get(FarmBlock);
            yield return Until(() => farm.Slots[(int)CropKind.Kale].count >= 5, 5f);
            int store = farm.Slots[(int)CropKind.Kale].count;
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Machine, Index = (int)CropKind.Kale });
            ContainerOps.Run(new UiOp { Kind = UiOpKind.SlotClick, Area = SlotArea.Machine, Index = (int)CropKind.Kale });
            ContainerOps.Run(new UiOp { Kind = UiOpKind.HotbarSwap, Area = SlotArea.Machine, Index = (int)CropKind.Kale, Extra = 7 });
            ContainerOps.Run(new UiOp { Kind = UiOpKind.QuickMove, Area = SlotArea.Machine, Index = Machines.SeedSlots });
            yield return Until(() => !NetClient.Instance.Pending && inv.CountOf((ushort)ItemId.Kale) > 0, 5f);
            yield return new WaitForSeconds(0.6f);
            Check(store >= 5 && farm.Slots[(int)CropKind.Kale].count == store && inv.CountOf((ushort)ItemId.KaleSeeds) == 0 && gm.Local.Held.IsEmpty,
                  $"the client cannot take the {store} locked seeds");
            Check(inv.CountOf((ushort)ItemId.Kale) > 0, "the client takes the kale out");
            gm.SetInventoryOpen(false);
            yield return new WaitForSeconds(0.5f);
        }
    }
}
