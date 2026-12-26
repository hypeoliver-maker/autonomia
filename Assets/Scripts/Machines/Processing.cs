using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The processing machines (numbers in Machines/PowerSettings.cs). Each has an input slot (0) and an output slot (1):
    /// <list type="bullet">
    /// <item>Grinder: no power. The crank on top of it turns it: CrankClicksPerTurn right clicks are one full turn, and
    /// one full turn with an ingot (or a coal) inside grinds it into dust. Before that the ingot just sits there.</item>
    /// <item>Macerator: powered, slow. 1 ore into 2 dust. The industrial macerator does the same at twice the power and twice the speed.</item>
    /// <item>Ingot smasher: powered. 1 ingot into 1 plate (the same plates the anvil makes).</item>
    /// </list>
    /// </summary>
    public sealed partial class Machines
    {
        /// <summary>What a machine makes from one of this item: false if it does not take it.</summary>
        public static bool ProcessResult(BlockType machine, ushort input, out ushort output, out int count)
        {
            output = 0; count = 0;
            ItemId made = ItemId.None;
            switch (machine)
            {
                case BlockType.Grinder:
                    made = GrindResult(input);
                    count = PowerSettings.GrinderDust;
                    break;
                case BlockType.Macerator:
                    made = MacerateResult(input);
                    count = PowerSettings.MaceratorDust;
                    break;
                case BlockType.IndustrialMacerator:
                    made = MacerateResult(input);
                    count = IndustrialSettings.IndustrialMaceratorDust;
                    break;
                case BlockType.TitaniumMacerator:
                    made = MacerateResult(input);
                    count = TitaniumSettings.MaceratorDust;
                    break;
                case BlockType.TitaniumSmasher:
                case BlockType.IngotSmasher:
                    made = Anvil.Plate(input);
                    count = PowerSettings.SmasherPlates;
                    break;
            }
            if (made == ItemId.None || count <= 0) { count = 0; return false; }
            output = (ushort)made;
            return true;
        }

        /// <summary>Grinder: an ingot into its dust. Coal too, so coal dust can be made before the macerator (which needs it).</summary>
        public static ItemId GrindResult(ushort id) => (ItemId)id switch
        {
            ItemId.IronIngot => ItemId.IronDust,
            ItemId.CopperIngot => ItemId.CopperDust,
            ItemId.TinIngot => ItemId.TinDust,
            ItemId.BronzeIngot => ItemId.BronzeDust,
            ItemId.RefinedIronIngot => ItemId.RefinedIronDust,
            ItemId.TitaniumIngot => ItemId.TitaniumDust,
            ItemId.UraniumIngot => ItemId.UraniumDust,
            ItemId.LithiumIngot => ItemId.LithiumDust,
            ItemId.SilverIngot => ItemId.SilverDust,
            ItemId.TungstenIngot => ItemId.TungstenDust,
            ItemId.PlatinumIngot => ItemId.PlatinumDust,
            ItemId.IridiumIngot => ItemId.IridiumDust,
            ItemId.SteelIngot => ItemId.SteelDust,
            ItemId.Coal => ItemId.CoalDust,
            _ => ItemId.None
        };

        /// <summary>Macerator: an ore into its dust (two of them, PowerSettings.MaceratorDust). Coal counts as coal's ore.</summary>
        public static ItemId MacerateResult(ushort id) => (ItemId)id switch
        {
            ItemId.IronOreChunk => ItemId.IronDust,
            ItemId.IronPebble => ItemId.IronDust,
            ItemId.CopperOreChunk => ItemId.CopperDust,
            ItemId.TinOreChunk => ItemId.TinDust,
            ItemId.TitaniumOreChunk => ItemId.TitaniumDust,
            ItemId.UraniumOreChunk => ItemId.UraniumDust,
            ItemId.LithiumOreChunk => ItemId.LithiumDust,
            ItemId.SilverOreChunk => ItemId.SilverDust,
            ItemId.TungstenOreChunk => ItemId.TungstenDust,
            ItemId.PlatinumOreChunk => ItemId.PlatinumDust,
            ItemId.IridiumOreChunk => ItemId.IridiumDust,
            ItemId.Coal => ItemId.CoalDust,
            _ => ItemId.None
        };

        public static bool IsProcessor(BlockType t) => t == BlockType.Grinder || t == BlockType.Macerator || t == BlockType.IngotSmasher ||
                                                       t == BlockType.IndustrialMacerator || t == BlockType.TitaniumMacerator || t == BlockType.TitaniumSmasher;

        /// <summary>Watts a powered processing machine draws at full speed (0 for the grinder).</summary>
        public static float ProcessW(BlockType t) =>
            t == BlockType.TitaniumMacerator ? TitaniumSettings.MaceratorW : t == BlockType.TitaniumSmasher ? TitaniumSettings.SmasherW :
            t == BlockType.IndustrialMacerator ? IndustrialSettings.IndustrialMaceratorW :
            t == BlockType.Macerator ? PowerSettings.MaceratorW : t == BlockType.IngotSmasher ? PowerSettings.SmasherW : 0f;

        /// <summary>Seconds of full power for one item.</summary>
        public static float ProcessSeconds(BlockType t) =>
            t == BlockType.TitaniumMacerator ? TitaniumSettings.MaceratorSeconds : t == BlockType.TitaniumSmasher ? TitaniumSettings.SmasherSeconds :
            t == BlockType.IndustrialMacerator ? IndustrialSettings.IndustrialMaceratorSeconds :
            t == BlockType.Macerator ? PowerSettings.MaceratorSeconds : t == BlockType.IngotSmasher ? PowerSettings.SmasherSeconds : 1f;

        /// <summary>Crank clicks the grinder needs for one item.</summary>
        public static int GrindClicks => Mathf.Max(1, PowerSettings.CrankClicksPerTurn * PowerSettings.GrinderTurnsPerItem);

        /// <summary>It would work if it had the power: for the panels, which say "No power" only then (UI/MachineFace.cs).</summary>
        public static bool HasWork(BlockEntity e)
        {
            if (e?.Slots == null) return false;
            var t = e.Type;
            if (t == BlockType.ClayKiln) return CanSmelt(e.Slots[0], e.Slots[2], false);
            return IsElectricFurnace(t) ? CanSmelt(e.Slots[0], e.Slots[1], true, t == BlockType.BlastFurnace) : IsProcessor(t) ? CanProcess(e) :
                IsRefinery(t) ? CanRefine(e) : IsExtractor(t) ? CanExtract(e) : DeepItems.AutoSize(t) > 0 && CanAutoCraft(e);
        }

        /// <summary>True if the machine has an input it takes and room for the whole result.</summary>
        public static bool CanProcess(BlockEntity e)
        {
            if (e?.Slots == null || e.Slots.Length < 2 || e.Slots[0].IsEmpty) return false;
            if (!ProcessResult(e.Type, e.Slots[0].id, out ushort output, out int count)) return false;
            var o = e.Slots[1];
            return o.IsEmpty || (o.id == output && o.wear == 0 && o.count + count <= ItemInfo.MaxStackOf(output));
        }

        static void FinishProcess(BlockEntity e)
        {
            ProcessResult(e.Type, e.Slots[0].id, out ushort output, out int count);
            if (--e.Slots[0].count <= 0) e.Slots[0] = default;
            if (e.Slots[1].IsEmpty) e.Slots[1] = ItemStack.Of(output, count);
            else e.Slots[1].count += count;
            AddBounty(e, ref e.Slots[1], count);
            Sfx.MachineComplete(e.Pos);
        }

        /// <summary>Runs a macerator or ingot smasher for this many seconds of full power (less when the network is short).</summary>
        void RunProcessor(BlockEntity e, float work)
        {
            e.Running = work > 0f;
            if (work <= 0f) return;
            e.Progress += work;
            if (e.Progress < ProcessSeconds(e.Type)) return;
            e.Progress = 0f;
            FinishProcess(e);
        }

        public enum CrankTurn { NoGrinder, Empty, Full, Turned, Ground }

        /// <summary>The grinder a crank sits on, or null.</summary>
        public BlockEntity GrinderUnder(Vector3Int crank)
        {
            var below = crank + Vector3Int.down;
            var world = VoxelWorld.Instance;
            return world != null && world.GetBlock(below.x, below.y, below.z) == BlockType.Grinder ? Get(below) : null;
        }

        /// <summary>
        /// One right click on a crank: turns it one step (360 / CrankClicksPerTurn degrees). With a grindable item in
        /// the grinder below, the step counts; a full turn (GrindClicks steps) grinds one item.
        /// </summary>
        public CrankTurn TurnCrank(Vector3Int pos)
        {
            var crank = Get(pos);
            if (crank == null || crank.Type != BlockType.Crank) return CrankTurn.NoGrinder;
            var grinder = GrinderUnder(pos);
            if (grinder == null) return CrankTurn.NoGrinder;   // a crank only turns on a grinder
            // The crank's own step count (it only drives the drawing): kept small so it never loses precision.
            crank.Progress = (Mathf.RoundToInt(crank.Progress) + 1) % (PowerSettings.CrankClicksPerTurn * 1000);
            if (!CanProcess(grinder))
            {
                grinder.Progress = 0f;
                return grinder.Slots[0].IsEmpty || !ProcessResult(BlockType.Grinder, grinder.Slots[0].id, out _, out _) ? CrankTurn.Empty : CrankTurn.Full;
            }
            grinder.Progress = Mathf.RoundToInt(grinder.Progress) + 1;
            if (grinder.Progress < GrindClicks) return CrankTurn.Turned;
            grinder.Progress = 0f;
            FinishProcess(grinder);
            return CrankTurn.Ground;
        }
    }
}
