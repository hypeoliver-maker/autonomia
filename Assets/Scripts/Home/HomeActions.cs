using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Putting down building pieces and furniture, and what a right click on them does. The host runs this for joined friends too
    /// (RunRemote), so everything about the player comes from Yaw, LookDir and gm.Inventory.
    /// </summary>
    public sealed partial class BlockInteraction
    {
        /// <summary>Something in hand that can be put down: a block, a building piece or a piece of furniture.</summary>
        bool HoldsPlaceable => gm.Inventory.SelectedBlock != BlockType.Air || HomeBlocks.OfItem(gm.Inventory.SelectedId) is HomeDef d && d.Shape != HomeShape.Item;

        static bool Solid(VoxelWorld w, Vector3Int p) => BlockInfo.IsSolid(w.GetBlock(p.x, p.y, p.z));

        /// <summary>Where on the block 'hit' the player points.</summary>
        Vector3 AimPoint(VoxelWorld world, Vector3Int hit, Vector3Int at)
        {
            Vector3 eye = gm.ActingRemote ? gm.Acting.Eye : player.CameraPivot.position, dir = LookDir;
            if (HomeBlocks.IsHome(world.GetBlock(hit.x, hit.y, hit.z))) { if (Home.RayHits(hit, eye, dir, Reach + 2f, out float d, out _)) return eye + dir * d; }
            else if (new Bounds(hit + Vector3.one * 0.5f, Vector3.one).IntersectRay(new Ray(eye, dir), out float far)) return eye + dir * far;
            return hit + Vector3.one * 0.5f + (Vector3)(at - hit) * 0.5f;
        }

        // ---- putting down ---------------------------------------------------------------------------------------------------

        /// <summary>Pieces you can drag along while holding the button; furniture goes down one click at a time.</summary>
        static bool Draggable(HomeShape s) => s == HomeShape.Cube || s == HomeShape.Timber || s == HomeShape.Beam || s == HomeShape.Post || s == HomeShape.Stairs || s == HomeShape.Slab ||
            s == HomeShape.Roof || s == HomeShape.Ridge || s == HomeShape.Wall || s == HomeShape.Fence || s == HomeShape.Pillar || s == HomeShape.Ladder || s == HomeShape.Window ||
            s == HomeShape.Rug || s == HomeShape.Ivy || s == HomeShape.Screen;

        /// <summary>True if the item in hand is a building piece (whether or not it could be put down here).</summary>
        bool PlaceHome(VoxelWorld world, Vector3Int hit, Vector3Int at, bool firstClick)
        {
            var d = HomeBlocks.OfItem(gm.Inventory.SelectedId);
            if (d == null) return false;
            if (d.Shape == HomeShape.Item || !firstClick && !Draggable(d.Shape)) return true;
            if (BlockInfo.IsPebble(world.GetBlock(hit.x, hit.y, hit.z)) || MeadowPlants.Is(world.GetBlock(hit.x, hit.y, hit.z))) at = hit;
            else if (at == hit) return true;
            var side = hit - at;                       // towards the block you clicked
            var point = AimPoint(world, hit, at);
            int look = Home.RotTo(Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward), rot = look, flag = 0;
            var first = at;

            ushort there = Home.Get(hit);
            var standing = HomeBlocks.Def(there);
            switch (d.Shape)
            {
                case HomeShape.Slab:
                    // a second slab on the open side of the first makes a whole block
                    if (firstClick && standing == d && (HomeBlocks.FlagOf(there) == 0 && side.y < 0 || HomeBlocks.FlagOf(there) == 1 && side.y > 0)) return Double(world, hit, d);
                    flag = side.y > 0 || side.y == 0 && point.y - Mathf.Floor(point.y) > 0.5f ? 1 : 0;
                    ushort other = Home.Get(at);
                    if (HomeBlocks.Def(other) == d && HomeBlocks.FlagOf(other) < 2 && HomeBlocks.FlagOf(other) != flag) return Double(world, at, d);
                    rot = 0;
                    break;
                case HomeShape.Stairs: flag = side.y > 0 || side.y == 0 && point.y - Mathf.Floor(point.y) > 0.5f ? 1 : 0; break;
                case HomeShape.Beam: case HomeShape.Post: flag = side.x != 0 ? 1 : side.z != 0 ? 2 : 0; rot = 0; break;
                case HomeShape.Cube: case HomeShape.Timber: case HomeShape.Pillar: case HomeShape.Wall: case HomeShape.Fence: rot = 0; break;
                case HomeShape.Ridge: rot = RidgeRot(at, rot); break;
                case HomeShape.Painting: flag = Random.Range(0, 8); break;
                case HomeShape.Shelf: flag = Random.Range(0, HomeShapes.ShelfLooks); break;
                case HomeShape.Door:
                {
                    // the hinge goes on the side with the wall, and beside another door on the far side of it
                    Vector3Int right = Home.Forward(rot + 1 & 3);
                    var l = Home.DefAt(at - right);
                    bool wallRight = Solid(world, at + right), wallLeft = Solid(world, at - right);
                    if (l != null && l.Shape == HomeShape.Door || wallRight && !wallLeft) flag = 4;
                    break;
                }
            }

            // ladders and ivy go on up (or down) from the piece you click
            bool climbs = d.Shape == HomeShape.Ladder || d.Shape == HomeShape.Ivy, follows = false;
            if (climbs && standing != null && standing.Shape == d.Shape)
            {
                for (int way = 1; way >= -1 && !follows; way -= 2)
                {
                    var q = hit;
                    while (Home.DefAt(q)?.Shape == d.Shape) q += Vector3Int.up * way;
                    if (Mathf.Abs(q.y - hit.y) > 7 || !Open(world, q)) continue;
                    first = at = q; rot = HomeBlocks.RotOf(there); follows = true;
                }
                if (!follows) return true;
            }

            if (d.Shape == HomeShape.WallLantern)
            {
                if (side.y == 0) rot = Home.RotTo(side);
                else if (Solid(world, at + Vector3Int.up)) flag = 1;
                else if (!WallNear(world, at, look, out rot)) { if (firstClick) Message("Hang it on a wall or from the ceiling"); return true; }
            }
            else if (d.Place == HomePlace.Wall && !follows)
            {
                if (side.y == 0) rot = Home.RotTo(side);
                if (side.y != 0 && !WallNear(world, at, look, out rot) || !Solid(world, at + Home.Forward(rot))) { if (firstClick) Message("This goes on a wall"); return true; }
            }
            else if (d.Place == HomePlace.Ceiling && !Solid(world, at + Vector3Int.up)) { if (firstClick) Message("This hangs from a ceiling"); return true; }
            else if (d.Place == HomePlace.Floor && !Solid(world, at + Vector3Int.down)) { if (firstClick) Message("This has to stand on something"); return true; }
            else if (d.Place == HomePlace.Floor && OnHalf(world, at)) { if (firstClick) Message("It needs a whole block under it"); return true; }

            if (d.Shape == HomeShape.ZipAnchor) { PlaceAnchor(world, at, d, look); return true; }

            var cells = new List<(Vector3Int at, ushort state)> { (first, HomeBlocks.State(d.Id, rot, flag)) };
            if (d.Shape == HomeShape.Door) cells.Add((at + Vector3Int.up, HomeBlocks.State(d.Id, rot, flag | 1)));
            if (d.Shape == HomeShape.Bed)
            {
                var head = at + Home.Forward(rot);
                if (!Open(world, head) || !Solid(world, head + Vector3Int.down)) { Message("A bed is two blocks long"); return true; }
                if (OnHalf(world, head)) { Message("It needs a whole block under it"); return true; }
                cells.Add((head, HomeBlocks.State(d.Id, rot, 1)));
            }
            foreach (var c in cells) if (!Open(world, c.at) || InsidePlayer(c.at, c.state)) return true;
            world.BeginBatch();
            try { foreach (var c in cells) if (!world.SetHome(c.at, c.state)) return true; }
            finally { world.EndBatch(); }
            Placed(at);
            return true;
        }

        /// <summary>Whoever is placing or using: a friend the host is acting for, or you.</summary>
        PlayerState Who => gm.Acting ?? gm.Local;

        /// <summary>
        /// A zip line anchor. The first one waits; the next one you put down is joined to it with a cable, if there is room to ride
        /// between them (ZipLine/ZipLines.cs).
        /// </summary>
        void PlaceAnchor(VoxelWorld world, Vector3Int at, HomeDef d, int look)
        {
            if (!Open(world, at)) return;
            if (!Open(world, at + Vector3Int.up) || !Open(world, at + Vector3Int.up * 2)) { Message("An anchor needs 3 blocks of room"); return; }
            var p = Who;
            Vector3Int? start = p.ZipStart is Vector3Int s && ZipLines.IsAnchor(s) && s != at ? s : (Vector3Int?)null;
            if (start is Vector3Int far && Vector3.Distance(far, at) > ZipSettings.MaxLength) { Message("Too far from the first anchor: this one starts a new cable"); start = null; }
            int rot = look;
            if (start is Vector3Int from)
            {
                var no = ZipLines.Check(world, from, at);
                if (no != null) { messageCooldown = 0f; Message(no); return; }   // nothing is placed
                rot = Home.RotTo(at - from);
            }
            if (!world.SetHome(at, HomeBlocks.State(d.Id, rot))) return;
            if (start is Vector3Int a)
            {
                ZipLines.Add(a, at);
                // the first gantry turns to face along its cable, unless it holds another already
                if (ZipLines.CountAt(a) == 1) world.SetHome(a, HomeBlocks.State(d.Id, rot));
                p.ZipStart = null;
                messageCooldown = 0f; Message("Zip line strung: " + Mathf.RoundToInt(Vector3.Distance(a, at)) + " blocks. Right click an anchor to ride");
            }
            else
            {
                p.ZipStart = at;
                messageCooldown = 0f; Message("First anchor set. Place a second one to string the cable");
            }
            Placed(at);
        }

        /// <summary>A ridge goes on from the ridge beside it, or lies along the top of the roof under it, whichever way you look.</summary>
        static int RidgeRot(Vector3Int at, int look)
        {
            for (int i = 0; i < 4; i++)
            {
                var n = at + Home.Forward(i);
                if (Home.DefAt(n)?.Shape == HomeShape.Ridge && (HomeBlocks.RotOf(Home.Get(n)) + 1 & 1) == (i & 1)) return HomeBlocks.RotOf(Home.Get(n));
            }
            for (int i = 0; i < 4; i++)
            {
                var n = at + Home.Forward(i) + Vector3Int.down;
                if (Home.DefAt(n)?.Shape == HomeShape.Roof && (HomeBlocks.RotOf(Home.Get(n)) & 1) == (i & 1)) return HomeBlocks.RotOf(Home.Get(n));
            }
            return look;
        }

        bool Double(VoxelWorld world, Vector3Int p, HomeDef d)
        {
            ushort s = HomeBlocks.State(d.Id, 0, 2);
            if (InsidePlayer(p, s) || !world.SetHome(p, s)) return true;
            Placed(p);
            return true;
        }

        void Placed(Vector3Int at)
        {
            Sfx.Place(VoxelWorld.Instance.GetBlock(at.x, at.y, at.z), at + Vector3.one * 0.5f);
            if (!Dev) gm.Inventory.TakeSelected();
            cooldown = PlaceRepeat; SwingTimer = 0.25f;
        }

        bool Open(VoxelWorld world, Vector3Int p)
        {
            if (p.y < 0 || p.y >= Chunk.H) return false;
            var t = world.GetBlock(p.x, p.y, p.z);
            return t == BlockType.Air || t == BlockType.Water || MeadowPlants.Is(t) || Dev && BlockInfo.IsPebble(t);
        }

        /// <summary>Over a half block (World/HalfBlocks.cs) furniture would hang in the air.</summary>
        static bool OnHalf(VoxelWorld world, Vector3Int at) => HalfBlocks.IsHalf(world.GetBlock(at.x, at.y - 1, at.z));

        static bool WallNear(VoxelWorld world, Vector3Int at, int look, out int rot)
        {
            foreach (int r in new[] { look, look + 1 & 3, look + 3 & 3, look + 2 & 3 })
                if (Solid(world, at + Home.Forward(r))) { rot = r; return true; }
            rot = look;
            return false;
        }

        static readonly List<Bounds> pieceBoxes = new List<Bounds>();
        /// <summary>Would this piece stand inside somebody?</summary>
        bool InsidePlayer(Vector3Int cell, ushort state)
        {
            var type = HomeBlocks.TypeOf(state);
            if (!BlockInfo.IsSolid(type)) return false;
            pieceBoxes.Clear();
            if (type == BlockType.HomeShape) HomeShapes.Boxes(state, cell.x, cell.y, cell.z, pieceBoxes, true);
            else pieceBoxes.Add(new Bounds(cell + Vector3.one * 0.5f, Vector3.one));
            bool In(Vector3 p)
            {
                foreach (var b in pieceBoxes)
                    if (b.min.x < p.x + 0.3f && b.max.x > p.x - 0.3f && b.min.z < p.z + 0.3f && b.max.z > p.z - 0.3f && b.min.y < p.y + 1.8f && b.max.y > p.y) return true;
                return false;
            }
            if (In(transform.position)) return true;
            if (NetServer.Instance != null) foreach (var p in NetServer.Instance.Players) if (In(p.Position)) return true;
            return false;
        }

        /// <summary>Right click with an anchor in hand on an anchor: join it to your first one, or start a cable here.</summary>
        bool UseAnchor(VoxelWorld world, Vector3Int cell, ushort held)
        {
            if (!ZipLines.IsAnchorItem(held)) return false;   // riding is ZipRide's, on your own game
            var p = Who;
            messageCooldown = 0f;
            if (p.ZipStart is Vector3Int from && from != cell && ZipLines.IsAnchor(from))
            {
                var no = ZipLines.Check(world, from, cell);
                if (no != null) Message(no);
                else
                {
                    ZipLines.Add(from, cell);
                    p.ZipStart = null;
                    Sfx.Place(world.GetBlock(cell.x, cell.y, cell.z), cell + Vector3.one * 0.5f);
                    Message("Zip line strung: " + Mathf.RoundToInt(Vector3.Distance(from, cell)) + " blocks");
                }
            }
            else
            {
                p.ZipStart = cell;
                Message("The next cable starts here. Place or click the other anchor");
            }
            pebbleClick = true; cooldown = PlaceRepeat;
            return true;
        }

        // ---- right click on a piece -----------------------------------------------------------------------------------------

        /// <summary>True if this right click was for the piece (it is used up then).</summary>
        bool UseHome(VoxelWorld world, Vector3Int cell, Vector3Int before, ushort held)
        {
            ushort s = Home.Get(cell);
            var d = HomeBlocks.Def(s);
            if (s == 0 || d == null) return false;
            int flag = HomeBlocks.FlagOf(s);
            if (d.Shape == HomeShape.ZipAnchor) return UseAnchor(world, cell, held);
            bool Turn(int to) { world.SetHome(cell, HomeBlocks.WithFlag(s, to)); return Used(); }

            if (HomeBlocks.IsSaw(held) && d.Shape == HomeShape.Timber)
            {
                int next = (flag + 1) % HomeShapes.Patterns;
                Turn(next);
                gm.ShowToast("Timber: " + HomeShapes.PatternNames[next]);
                return Worked(cell, before, held);
            }
            if (held == (ushort)ItemId.Chisel && NextStone(d.Id) is int carved)
            {
                world.SetHome(cell, HomeBlocks.State(carved, HomeBlocks.RotOf(s), flag));
                Used();
                return Worked(cell, before, held);
            }
            switch (d.Shape)
            {
                case HomeShape.Door:
                {
                    world.BeginBatch();
                    try
                    {
                        SwingDoor(world, cell, s);
                        // the other wing of a double door comes along
                        var right = Home.Forward(HomeBlocks.RotOf(s) + 1 & 3);
                        foreach (var q in new[] { cell + right, cell - right })
                        {
                            ushort o = Home.Get(q);
                            if (o != 0 && HomeBlocks.Def(o).Shape == HomeShape.Door && HomeBlocks.RotOf(o) == HomeBlocks.RotOf(s) && ((HomeBlocks.FlagOf(o) ^ flag) & 7) == 4) SwingDoor(world, q, o);
                        }
                    }
                    finally { world.EndBatch(); }
                    return Used();
                }
                case HomeShape.Gate: case HomeShape.Shutter: case HomeShape.Curtain: case HomeShape.Chandelier: case HomeShape.Candles: case HomeShape.Hearth: case HomeShape.BearRug:
                    return Turn(flag ^ 1);
                case HomeShape.Roof: if (HomeBlocks.Def(s).Kind != 2) return false; return Turn(flag == 0 ? 2 : flag == 2 ? 3 : 0);   // a hide: slanted, or the lower or upper half of a steep side
                case HomeShape.Fish: case HomeShape.GoblinHead: case HomeShape.Duck: return Turn(flag ^ 1);   // the change itself sets them off (HomeLive)
                case HomeShape.Painting: return Turn((flag + 1) % 8);
                case HomeShape.Shelf: return Turn((flag + 1) % HomeShapes.ShelfLooks);
                case HomeShape.Mat: case HomeShape.Planter: case HomeShape.GoblinStatue: case HomeShape.Bones: case HomeShape.Junk: case HomeShape.SkullPole: return Turn((flag + 1) % 4);
                case HomeShape.Dartboard:
                {
                    int dart = Random.Range(1, 15);
                    if (dart >= flag) dart++;   // never the same spot twice
                    Turn(dart);
                    gm.ShowToast(HomeShapes.DartScore(dart));
                    return true;
                }
                case HomeShape.Clock:
                {
                    int minutes = Mathf.FloorToInt(Sleep.TimeOfDay * 1440f);
                    gm.ShowToast($"It is {minutes / 60:00}:{minutes % 60:00}");
                    return Used();
                }
                case HomeShape.Skep: gm.ShowToast(Sleep.Night ? "Zzz" : "Bzzz"); return Used();
                case HomeShape.Pot:
                {
                    if (flag == 0)
                    {
                        int plant = System.Array.IndexOf(HomeShapes.PotBlocks, held < 256 ? (BlockType)held : BlockType.Air);
                        if (plant <= 0) return false;
                        if (!Dev) gm.Inventory.TakeSelected();
                        return Turn(plant);
                    }
                    Turn(0);
                    Give(new List<ItemStack> { ItemStack.Of(HomeShapes.PotBlocks[flag % HomeShapes.PotBlocks.Length]) });
                    return true;
                }
                case HomeShape.Bed: Used(); Sleep.Use(gm, cell); return true;
                case HomeShape.Chair: case HomeShape.Armchair: return Used();   // sitting down is up to your own game (Update)
                default: return false;
            }
        }

        bool Used() { pebbleClick = true; SwingTimer = 0.25f; return true; }

        bool Worked(Vector3Int cell, Vector3Int before, ushort tool)
        {
            var fx = GetComponent<BreakEffects>();
            Vector3 face = cell + Vector3.one * 0.5f + (Vector3)(before - cell) * 0.52f;
            var like = Home.Like(BlockType.HomeCube, cell);
            if (fx != null) for (int i = 0; i < 5; i++) fx.SpawnChip(face + Random.insideUnitSphere * 0.2f, (Vector3)(before - cell) * 1.5f + Random.insideUnitSphere * 1.2f + Vector3.up, like);
            if (!Dev && gm.Inventory.WearSelected(1)) ToolBroke(tool);
            return true;
        }

        static void SwingDoor(VoxelWorld world, Vector3Int p, ushort s)
        {
            var other = Home.OtherHalf(p, s);
            world.SetHome(p, HomeBlocks.WithFlag(s, HomeBlocks.FlagOf(s) ^ 2));
            if (other is Vector3Int o && Home.DefAt(o) == HomeBlocks.Def(s)) world.SetHome(o, HomeBlocks.WithFlag(Home.Get(o), HomeBlocks.FlagOf(Home.Get(o)) ^ 2));
        }

        /// <summary>What the chisel makes of a stone piece where it stands: only between stones that cost the same.</summary>
        static int? NextStone(int id)
        {
            if (id == HomeBlocks.Carved) return HomeBlocks.StoneOf(4, 0);
            int stone = (id - HomeBlocks.StoneStart) / HomeBlocks.StoneStep, part = (id - HomeBlocks.StoneStart) % HomeBlocks.StoneStep;
            if (id < HomeBlocks.StoneStart || stone >= HomeBlocks.StoneNames.Length) return null;
            switch (stone)
            {
                case 4: return HomeBlocks.StoneOf(2, part);
                case 2: return part == 0 ? HomeBlocks.Carved : HomeBlocks.StoneOf(4, part);
                case 7: return HomeBlocks.StoneOf(5, part);
                case 5: return HomeBlocks.StoneOf(7, part);
                default: return null;
            }
        }
    }
}
