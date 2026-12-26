using UnityEngine;

namespace Autonomia
{
    /// <summary>What a block feels like under a tool. Only rock (with the ore in it) and wood have hits, crack steps, chips and drops that come to you.</summary>
    public enum MineKind { None, Stone, Wood }

    /// <summary>
    /// Every number of how mining stone and wood feels, and the rhythm of the blows. Who does what: BlockInteraction decides when a block breaks (that time
    /// never changes here) and what a blow does, the views in Models/ say when the tool lands, BreakEffects draws the cracks and chips, Audio/ makes the sound,
    /// DroppedItems lets the drops come to you. Checks: -minetest, -mptest minehost and mineclient; speed: -minespeedtest.
    /// </summary>
    public static class MineFeel
    {
        public const int Steps = 7;                  // the cracks grow in this many steps
        public const int HitChips = 3, BreakChips = 13, ExtraChips = 4;   // a blow, the last blow, and every further block of a wide cut
        public const float GrindCycle = .34f;        // drill, chainsaw and claw: a bite this often
        public const float ScrapeCycle = .55f;       // the same on something too hard for them
        public const float HitLevel = .56f, ClinkLevel = .42f, KnockLevel = .40f;
        public const float ChipRange = 24f;          // chips of somebody else's work further off are not made

        // The drops of what you broke: they pop out, hang for a moment and come to you. Only to you, only near, and only what fits in your bag.
        public const float PopOut = 1.5f, PopUp = 4.2f, PopStray = .8f;   // blocks a second: towards you, up, and any way
        public const float FlyAfter = .30f, FlyReach = 7.5f, FlyTouch = .5f, FlyStart = 3f, FlyGain = 42f, FlySpeed = 11f;

        /// <summary>Tests: when a tool last landed on a block, broken by it or not.</summary>
        internal static float Landed;

        public static MineKind KindOf(BlockType like)
        {
            if (like == BlockType.Air || BlockInfo.IsLiquid(like) || BlockInfo.IsPebble(like) || BlockInfo.IsLight(like) || like == BlockType.Fire || like == BlockType.TreeTapBlock) return MineKind.None;
            switch (Sfx.MaterialOf(like))
            {
                case SfxMat.Stone: case SfxMat.SoftStone: case SfxMat.Ore: return MineKind.Stone;
                case SfxMat.Wood: return MineKind.Wood;
                default: return MineKind.None;
            }
        }

        /// <summary>Trees and trunks: they keep the chopping sounds they have always had.</summary>
        public static bool IsTrunk(BlockType like) => BlockInfo.IsLog(like) || like == BlockType.DeadTrunk || like == BlockType.FallenLogX || like == BlockType.FallenLogZ;

        /// <summary>Tools that grind instead of swinging.</summary>
        public static bool Grinds(ushort held) => DrillModes.IsDrill(held) || PowerSuit.IsClaw(held) || held == (ushort)ItemId.Chainsaw;
    }

    /// <summary>
    /// Swings land in time: a tool goes a little faster or slower so that one blow comes down exactly when the block gives way. A block that breaks
    /// faster than an arm can swing is simply hit in the arm's own time.
    /// </summary>
    public struct Beat
    {
        const float Fastest = 2.1f, Slowest = .55f;
        Vector3Int cell;
        int left;   // blows until this block breaks, the next one included

        /// <summary>A new swing begins: count again.</summary>
        public void Again() => left = 0;

        /// <summary>How fast to swing now. toHit and cycle: seconds until the next blow and between two blows at the usual speed.</summary>
        public float Rate(BlockInteraction blocks, float toHit, float cycle)
        {
            float time = blocks.BreakLeft;
            if (blocks.BreakingKind == MineKind.None || float.IsInfinity(time) || time <= .0001f) { left = 0; return 1f; }
            if (left == 0 || cell != blocks.BreakingCell)
            {
                cell = blocks.BreakingCell;
                int few = Mathf.Max(1, Mathf.FloorToInt((time - toHit) / cycle) + 1);
                float slow = (toHit + (few - 1) * cycle) / time, fast = (toHit + few * cycle) / time;
                left = Mathf.Abs(Mathf.Log(slow)) <= Mathf.Abs(Mathf.Log(fast)) ? few : few + 1;
            }
            float rate = (toHit + (left - 1) * cycle) / time;
            return rate > Fastest ? 1.35f : Mathf.Max(rate, Slowest);
        }
    }
}
