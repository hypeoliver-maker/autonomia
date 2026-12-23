using UnityEngine;

namespace Autonomia
{
    /// <summary>Every number of the windmill (Oliver, 22 Dec 2026: "the more powerful brother of the solar panel, but you have to
    /// maintain it"). Change them here.</summary>
    public static class WindmillSettings
    {
        /// <summary>Watts in a full wind, high up. (A solar panel makes 150 W, only by day.)</summary>
        public const float PeakW = 600f;
        /// <summary>The share of PeakW made in a dead calm, and the wind strength (Look/Wind.cs, 0..1) that gives all of it.</summary>
        public const float CalmShare = 0.15f, FullWind = 0.75f;
        /// <summary>Blocks above the natural ground where the windmill is at its best, and the share it makes standing on the ground.</summary>
        public const int FullHeight = 16;
        public const float GroundShare = 0.35f;
        /// <summary>Seconds a turbine lasts spinning at full output. In weaker wind or lower down it wears slower.</summary>
        public const int TurbineSeconds = 3600;
        /// <summary>Seconds between two looks at what is around a windmill.</summary>
        public const float SiteCheckSeconds = 2f;
    }

    /// <summary>
    /// The windmill. It makes power from the wind (Look/Wind.cs: the same for every player) and more the higher it stands.
    /// Its one slot holds a wind turbine, which wears out while the windmill feeds its wire. It wants open sky above it and
    /// nothing solid in front of its rotor. BlockEntity fields it uses (all saved): FuelMax = the height share of where it
    /// stands (0 = blocked), kept while its chunk is away; Progress = wear not yet taken off the turbine, in seconds.
    /// </summary>
    public sealed partial class Machines
    {
        public const int TurbineSlot = 0;

        /// <summary>How much of its peak a windmill this many blocks above the ground makes.</summary>
        public static float WindmillHeightShare(int blocksUp) =>
            Mathf.Lerp(WindmillSettings.GroundShare, 1f, blocksUp / (float)WindmillSettings.FullHeight);

        /// <summary>How much of its peak a windmill makes in a wind of this strength (0..1).</summary>
        public static float WindShare(float strength) =>
            Mathf.Lerp(WindmillSettings.CalmShare, 1f, strength / WindmillSettings.FullWind);

        /// <summary>What a windmill makes, from the site it stands on (e.FuelMax), the wind now and whether it has a turbine.</summary>
        public static float WindmillOutputW(BlockEntity e) =>
            e.Slots[TurbineSlot].id == (ushort)ItemId.WindTurbine ? WindmillSettings.PeakW * e.FuelMax * WindShare(Wind.Strength) : 0f;

        /// <summary>Blocks between the natural ground and this windmill (0 = standing on the ground).</summary>
        public static int WindmillHeight(VoxelWorld world, Vector3Int p)
        {
            var c = world.GetChunk(p.x / Chunk.S, p.z / Chunk.S);
            return Mathf.Max(0, p.y - 1 - c.GroundAt(p.x % Chunk.S, p.z % Chunk.S));
        }

        /// <summary>What stops a windmill here, or null when it can turn. (Needs the chunk.)</summary>
        public static string WindmillBlocked(VoxelWorld world, Vector3Int p, Vector3Int facing)
        {
            if (Moon.Contains(p.x, p.z)) return "There is no wind on the moon";
            var c = world.GetChunk(p.x / Chunk.S, p.z / Chunk.S);
            for (int y = p.y + 1; y <= Mathf.Min(c.MaxY, Chunk.H - 1); y++)
                if (BlockInfo.IsSolid((BlockType)c.Blocks[Chunk.Index(p.x % Chunk.S, y, p.z % Chunk.S)])) return "Needs open sky above";
            var front = p + (facing == Vector3Int.zero ? Vector3Int.forward : facing);
            if (world.TryGetBlock(front.x, front.y, front.z, out var b) && BlockInfo.IsSolid(b)) return "The rotor is blocked: clear the block in front";
            return null;
        }

        /// <summary>Looks at the site now and then (only with its chunk there; otherwise it keeps what it knew).</summary>
        void RefreshWindmill(BlockEntity e, float dt)
        {
            e.Retry -= dt;
            var world = VoxelWorld.Instance;
            if (world != null && (e.Retry <= 0f || e.FuelMax <= 0f) && world.IsLoaded(e.Pos.x / Chunk.S, e.Pos.z / Chunk.S))
            {
                e.Retry = WindmillSettings.SiteCheckSeconds;
                e.FuelMax = WindmillBlocked(world, e.Pos, e.Facing) != null ? 0f : WindmillHeightShare(WindmillHeight(world, e.Pos));
            }
            WindmillView.Refresh(e);
        }

        /// <summary>Wears the turbine by what it made this tick. It breaks and is gone when used up.</summary>
        void WearTurbine(BlockEntity e, float dt)
        {
            if (e.PowerW <= 0f) return;
            e.Progress += dt * e.PowerW / WindmillSettings.PeakW;
            if (e.Progress < 1f) return;
            int whole = Mathf.FloorToInt(e.Progress);
            e.Progress -= whole;
            ref var turbine = ref e.Slots[TurbineSlot];
            turbine.wear += whole;
            if (turbine.wear < WindmillSettings.TurbineSeconds) return;
            turbine = default;
            Sfx.Break(BlockType.Windmill, e.Pos + new Vector3(0.5f, 0.5f, 0.5f));
        }
    }
}
