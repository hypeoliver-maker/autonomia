using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public sealed partial class Quarry
    {
        public BlockType TargetType;
        public float Stroke;
        public int Index => ((StartY-Layer)&1)==0 ? Cursor : Count-1-Cursor;
        public Vector3Int Target => Cell(Index);
        public float Fraction => Complete ? 1f : Mathf.Clamp01(((StartY-Layer)*Count+Cursor) /
            (float)Mathf.Max(1,(StartY-Floor+1)*Count));

        // An upper bound from the cached survey for the open panel. Caves and
        // protected deposits can reduce this without another volume scan.
        public int RemainingEstimate
        {
            get
            {
                if (Complete) return 0;
                int remaining = 0;
                bool reverse = ((StartY-Layer)&1) != 0;
                for (int i=0; i<Count; i++)
                {
                    if (Bottom[i] < 0) continue;
                    bool visited = (reverse ? Count-1-i : i) < Cursor;
                    remaining += Mathf.Max(0,Layer-Bottom[i]+(visited ? 0 : 1));
                }
                return remaining;
            }
        }

        [NonSerialized] public string Status = "Idle";
        [NonSerialized] public float AvailableW, InputW;
        [NonSerialized] public bool Moving;
        [NonSerialized] internal QuarryRig Rig;
        [NonSerialized] internal int NextOutput;
        [NonSerialized] internal float ExportDelay;

        internal void RemoveRig()
        {
            if (Rig == null) return;
            Rig.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(Rig.gameObject);
            Rig = null;
        }

        internal void RefreshRig(bool loaded)
        {
            var gm = GameManager.Instance;
            bool visible = loaded && gm != null && gm.InGame && (gm.Player.transform.position-Origin).sqrMagnitude < 96*96;
            if (Rig == null && visible)
            {
                Rig = new GameObject("Quarry • "+Origin).AddComponent<QuarryRig>();
                Rig.transform.SetParent(Machines.Instance.transform,false);
                Rig.Build(this);
            }
            if (Rig != null && Rig.gameObject.activeSelf != visible) Rig.gameObject.SetActive(visible);
        }
        [NonSerialized] readonly List<ItemStack> drops = new List<ItemStack>(4);
        [NonSerialized] readonly ItemStack[] delivery = new ItemStack[27];

        void Advance()
        {
            Stroke = 0;
            TargetType = BlockType.Air;
            if (++Cursor == Count) { Cursor = 0; Layer--; }
            if (RemainingColumns == 0 || Layer < Floor) { Complete = true; Status = "Complete"; }
        }

        bool CanStore(BlockEntity e, BlockType type)
        {
            drops.Clear();
            var pos = Target;
            Mining.Drops(type,pos.x,pos.y,pos.z,drops);
            Array.Copy(e.Slots,delivery,delivery.Length);
            foreach (var stack in drops)
            {
                var rest = stack;
                for (int pass=0; pass<2 && !rest.IsEmpty; pass++)
                for (int i=0; i<delivery.Length && !rest.IsEmpty; i++)
                    if (delivery[i].IsEmpty == (pass==1))
                        Inventory.Move(ref rest,ref delivery[i],rest.count);
                if (!rest.IsEmpty) return false;
            }
            return drops.Count > 0;
        }

        // Re-evaluate the live floor on every target. A cavern, a material
        // change or even an old saved survey cannot grant access to tier 2.
        int Boundary(VoxelWorld world, Vector3Int p)
        {
            var c = world.GetChunk(p.x/Chunk.S, p.z/Chunk.S);
            int column = p.x%Chunk.S + p.z%Chunk.S*Chunk.S;
            return Titanium ? 1 : Advanced ? c.HardTop[column] : c.SoftBottom[column];
        }

        // What the advanced quarry steps over instead of stopping at: plants, leaves, trunks and other things nobody built.
        static bool Passes(BlockType type) => !BlockInfo.IsSolid(type) || BlockInfo.IsLeaves(type) || BlockInfo.IsLog(type) ||
            type == BlockType.Cactus || type == BlockType.MossyRock || type == BlockType.DeadTrunk ||
            type == BlockType.FallenLogX || type == BlockType.FallenLogZ || type == BlockType.HardStoneHalf;

        void DropColumn(int i)
        {
            Bottom[i] = -1;
            RemainingColumns--;
            Advance();
        }

        public bool Prepare(BlockEntity e, VoxelWorld world)
        {
            Moving = false;
            InputW = AvailableW = 0f;
            if (Complete || !Started || Paused)
            {
                Status = Complete ? "Complete" : Paused ? "Paused" : "Idle";
                return false;
            }
            if (!Loaded(world,Origin,Forward,Span)) { Status = "Chunks unloaded"; return false; }
            // Bound empty-space traversal to one layer per tick.
            for (int budget=Count; budget>0 && !Complete; budget--)
            {
                int i = Index;
                if (Bottom[i] < 0) { Advance(); continue; }
                var pos = Target;
                if (Layer < Mathf.Max(Bottom[i],Boundary(world,pos)))
                {
                    Bottom[i] = -1;
                    RemainingColumns--;
                    Advance();
                    continue;
                }
                if (!world.TryGetBlock(pos.x,pos.y,pos.z,out var type)) { Status = "Chunks unloaded"; return false; }
                if (type == BlockType.Air) { Advance(); continue; }
                if (type != TargetType) { Stroke = 0; TargetType = type; }
                if (Advanced)
                {
                    // It never stops at one bad spot: a whole column with water, lava, something built in it or something too
                    // hard is left alone, so nothing below a player's build or a lake is taken.
                    if (!BlockInfo.IsLiquid(type) && !world.HasEdit(pos) && !Allowed(type,Technology) && (Passes(type) || Titanium && type == BlockType.Voltite)) { Advance(); continue; }
                    if (BlockInfo.IsLiquid(type) || world.HasEdit(pos) || !Allowed(type,Technology)) { Skipped++; DropColumn(i); continue; }
                }
                if (world.HasEdit(pos) || BlockInfo.IsLiquid(type))
                {
                    Status = BlockInfo.IsLiquid(type) ? "Obstructed / liquid" : "Obstructed / edited block";
                    return false;
                }
                if (!Allowed(type,Technology))
                {
                    var whole = HalfBlocks.FullOf(type);
                    if (whole == BlockType.Stone || whole == BlockType.HardStone || type == BlockType.OilStone || BlockInfo.IsOre(type) ||
                        type == BlockType.RegularStonePebble || type == BlockType.HardStonePebble || type == BlockType.RoofSpike)   // what lies on or hangs over the deeper stone
                    {
                        Bottom[i] = -1;
                        RemainingColumns--;
                        Advance();
                        continue;
                    }
                    Status = "Obstructed";
                    return false;
                }
                if (!CanStore(e,type))
                {
                    if (drops.Count == 0) { Advance(); continue; }   // nothing comes out of this one: step over it
                    Status = "Storage full"; return false;
                }
                Status = "No power";
                return true;
            }
            if (!Complete) Status = "Surveying";
            return false;
        }

        // The entity owns all drops until manual collection or pipe dispatch.
        // Recheck the target and output immediately before committing the edit.
        internal bool Extract(BlockEntity e, VoxelWorld world)
        {
            if (!Started || Paused || Complete || !Loaded(world,Origin,Forward,Span)) return false;
            var p = Target;
            if (p.y < Mathf.Max(Bottom[Index],Boundary(world,p)) || Bottom[Index]<0 ||
                !world.TryGetBlock(p.x,p.y,p.z,out var type) || type != TargetType ||
                !Allowed(type,Technology) || world.HasEdit(p) || !CanStore(e,type)) return false;
            if (!world.SetBlock(p.x,p.y,p.z,BlockType.Air)) return false;
            Array.Copy(delivery,e.Slots,delivery.Length);
            Mined++;
            Sfx.MachineComplete(e.Pos);
            if (Rig != null) Rig.Cut(p,type);
            Advance();
            return true;
        }
    }
}
