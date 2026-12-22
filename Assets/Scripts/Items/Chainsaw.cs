namespace Autonomia
{
    /// <summary>
    /// The chainsaw: the tier 2 weapon and wood cutter. It runs on a battery like the drill (charge it in a battery box or with a battery pack).
    /// Hold the mouse button to keep cutting. With an empty battery it is a heavy club: no wood, hardly any damage. All its numbers are here.
    /// </summary>
    public static class Chainsaw
    {
        public const int CapacityWh = 120, CutWh = 1, HitWh = 1;
        /// <summary>Half-hearts a hit (the ruby sword does 14), and with an empty battery.</summary>
        public const int Damage = 20, EmptyDamage = 3;
        /// <summary>How many times faster than bare hands it goes through wood (the ruby axe: 8.5).</summary>
        public const float Speed = 20f;
        /// <summary>Felling a tree: seconds more for each log in it, and the longest it can take.</summary>
        public const float SecondsPerLog = 0.05f, LongestTree = 3f;

        /// <summary>What it cuts: everything made of wood, and leaves.</summary>
        public static bool Cuts(BlockType b) => Mining.IsWood(b) || BlockInfo.IsLeaves(b) || b == BlockType.DeadTrunk || b == BlockType.FallenLogX || b == BlockType.FallenLogZ;
    }
}
