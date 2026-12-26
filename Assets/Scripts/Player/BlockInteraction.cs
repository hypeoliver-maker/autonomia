using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// What the player does with the mouse. Reach is 6 blocks.
    ///
    /// Left mouse (hold): breaks the block you look at. How long it takes depends on the block and the
    /// tool in your hand (see Mining): wood by hand takes forever, an axe is quick; stone needs an iron
    /// pickaxe. With an axe (or the quantum drill) on the bottom log of a tree, the whole tree comes
    /// down. Left click on a chicken hits it (two hits for raw chicken).
    ///
    /// Right mouse: picks up pebbles, opens what you look at (crafting table, crate, clay kiln, machines; wires show their
    /// network), places a tree tap on a rubber tree or collects its raw rubber, eats food, opens the
    /// recipe book (slot 0), or places the block in your hand.
    ///
    /// Dev mode: everything breaks at once and nothing is used up or picked up.
    /// </summary>
    public sealed partial class BlockInteraction : MonoBehaviour
    {
        public const float Reach = 6f;
        const float PlaceRepeat = 0.22f;

        public float SwingTimer { get; private set; }   // > 0 while the arm swings (used by the character model)
        /// <summary>0..1 while a block is being broken (the HUD draws it).</summary>
        public float BreakProgress { get; private set; }
        /// <summary>The block being broken (valid while BreakProgress > 0; BreakEffects draws cracks on it).</summary>
        public Vector3Int BreakingCell => breakingCell;

        // How it feels (Player/MineFeel.cs): stone and wood only.
        /// <summary>Is the block being worked on rock or wood?</summary>
        public MineKind BreakingKind { get; private set; }
        /// <summary>You are beating on rock or wood that this tool cannot break.</summary>
        public bool WrongTool { get; private set; }
        /// <summary>The arms keep working: on a block, against one that is too hard, or while a friend's game waits for the host to take the block away.</summary>
        public bool Working => BreakProgress > 0f || WrongTool || Waiting || Time.time - brokeAt < .12f;   // and on to the next block without letting the arm sink
        /// <summary>Seconds until the block gives way (infinite when there is nothing to break).</summary>
        public float BreakLeft => BreakProgress > 0f && !breakingInDev ? breakNeeded - breakTime : float.PositiveInfinity;
        /// <summary>How often the tool has landed on this block.</summary>
        public int Blows { get; private set; }
        /// <summary>The side of the block you are working on.</summary>
        public Vector3Int BreakNormal => breakNormal;
        internal Vector3Int SentCell => sentCell;
        internal bool Waiting => Net.IsClient && Time.time < sentUntil && VoxelWorld.Instance != null && VoxelWorld.Instance.GetBlock(sentCell.x, sentCell.y, sentCell.z) == sentType;
        Vector3Int sentCell;
        BlockType sentType;
        float sentUntil, brokeAt = -1f, sinceBlow, bite;
        Beat grind;

        /// <summary>The tool in your hand lands (Models/ToolView, HandView; drills bite in HoldBreak). Makes the sound, the chips and the next step of the cracks.</summary>
        public void Blow()
        {
            sinceBlow = 0f;
            MineFeel.Landed = Time.time;
            var world = VoxelWorld.Instance;
            if (world == null || Dev) return;
            if (WrongTool) { Sfx.WrongTool(breakingCell, ItemInfo.Tool(breakingTool) != ToolKind.None || CombatSettings.CanBlock(breakingTool)); return; }
            if (BreakProgress <= 0f || Time.time - brokeAt < .08f) return;
            var type = world.GetBlock(breakingCell.x, breakingCell.y, breakingCell.z);
            if (type == BlockType.Air) return;
            if (BreakingKind == MineKind.None) { Sfx.Mining(type, breakingCell, BreakProgress); return; }
            Blows++;
            if (BreakLeft < .07f) return;   // the last blow: the block itself is heard
            var like = Home.Like(type, breakingCell);
            if (!MineFeel.IsTrunk(like)) Sfx.MineHit(like, breakingCell, BreakProgress);
            else if (ToolView.Showing) Sfx.Mining(type, breakingCell, BreakProgress);
            BreakEffects.Hit(breakingCell, breakNormal, like);
        }

        /// <summary>A friend's game: was this block broken by our own last blow? Then it has been heard and seen already.</summary>
        internal static bool AlreadyHeard(Vector3Int cell)
        {
            var b = GameManager.Instance != null && GameManager.Instance.Player != null ? GameManager.Instance.Player.GetComponent<BlockInteraction>() : null;
            if (b == null || b.sentCell != cell || Time.time > b.sentUntil) return false;
            b.sentUntil = 0f;
            return true;
        }

        GameManager gm;
        PlayerController player;
        GameObject highlight;
        float cooldown, hitCooldown, messageCooldown;
        bool pebbleClick;

        Vector3Int breakingCell = new Vector3Int(int.MinValue, 0, 0);
        float breakTime, breakNeeded;
        ushort breakingTool;
        bool breakingInDev;
        List<Vector3Int> fellLogs;

        // Drill modes (Models/DrillModes.cs): the face you aim at, the mode being dug, and outlines for the extra blocks.
        Vector3Int breakNormal;
        DrillMode breakingMode;
        readonly List<Vector3Int> modeCells = new List<Vector3Int>(12);
        readonly List<GameObject> extraHighlights = new List<GameObject>();
        Mesh highlightMesh;

        void Awake()
        {
            gm = GameManager.Instance;
            player = GetComponent<PlayerController>();

            var box = new BoxMesh();
            const float t = 0.02f, lo = -0.004f, hi = 1.004f;
            for (int a = 0; a < 3; a++)                 // 12 thin edges: 4 along each axis
                for (int i = 0; i < 4; i++)
                {
                    float p = (i & 1) == 0 ? lo : hi - t, q = (i & 2) == 0 ? lo : hi - t;
                    Vector3 min = a == 0 ? new Vector3(lo, p, q) : a == 1 ? new Vector3(p, lo, q) : new Vector3(p, q, lo);
                    Vector3 max = a == 0 ? new Vector3(hi, p + t, q + t) : a == 1 ? new Vector3(p + t, hi, q + t) : new Vector3(p + t, q + t, hi);
                    box.Add(min, max, new Color(0.05f, 0.05f, 0.05f), false);
                }
            highlight = new GameObject("BlockHighlight");
            highlightMesh = box.ToMesh("Highlight");
            highlight.AddComponent<MeshFilter>().sharedMesh = highlightMesh;
            highlight.AddComponent<MeshRenderer>().sharedMaterial = BoxMesh.WhiteMaterial();
            highlight.SetActive(false);
        }

        /// <summary>Walks a ray through the block grid. Returns the first block you can aim at; 'before' is the cell the ray was in just before it.</summary>
        public static bool Raycast(VoxelWorld world, Vector3 origin, Vector3 dir, float maxDist, out Vector3Int cell, out Vector3Int before)
        {
            cell = Vector3Int.FloorToInt(origin);
            before = cell;
            if (Aimed(world, cell, origin, dir, 0f, maxDist, ref before)) return true;

            var step = new Vector3Int(dir.x > 0 ? 1 : -1, dir.y > 0 ? 1 : -1, dir.z > 0 ? 1 : -1);
            var delta = new Vector3(
                dir.x == 0 ? float.MaxValue : Mathf.Abs(1f / dir.x),
                dir.y == 0 ? float.MaxValue : Mathf.Abs(1f / dir.y),
                dir.z == 0 ? float.MaxValue : Mathf.Abs(1f / dir.z));
            var max = new Vector3(
                dir.x == 0 ? float.MaxValue : (step.x > 0 ? cell.x + 1 - origin.x : origin.x - cell.x) * delta.x,
                dir.y == 0 ? float.MaxValue : (step.y > 0 ? cell.y + 1 - origin.y : origin.y - cell.y) * delta.y,
                dir.z == 0 ? float.MaxValue : (step.z > 0 ? cell.z + 1 - origin.z : origin.z - cell.z) * delta.z);

            for (int i = 0; i < 64; i++)
            {
                int axis = max.x < max.y ? (max.x < max.z ? 0 : 2) : (max.y < max.z ? 1 : 2);
                if (max[axis] > maxDist) return false;
                float enter = max[axis];
                before = cell;
                cell[axis] += step[axis];
                max[axis] += delta[axis];
                if (Aimed(world, cell, origin, dir, enter, maxDist, ref before)) return true;
            }
            return false;
        }

        // A thin block (wire, pipe, cable) is only aimed at where it really is (its core and arms, Machines/ThinShape.cs), so the ray goes on past it to the block behind.
        // Building pieces too, and then 'before' is the cell in front of the side you see (Home/Home.cs).
        // Does the look, which comes into this cell 'enter' blocks from the eye, meet the block in it? You can look over a half block and past a spike.
        static bool Aimed(VoxelWorld world, Vector3Int cell, Vector3 origin, Vector3 dir, float enter, float maxDist, ref Vector3Int before)
        {
            var type = world.GetBlock(cell.x, cell.y, cell.z);
            if (!BlockInfo.IsTargetable(type)) return false;
            if (ThinShape.IsThin(type)) return ThinShape.Hit(world, cell, type, origin, dir.normalized, maxDist, out _);
            if (MeadowPlants.Box(type, cell.x, cell.z, out var low, out var high))   // a small plant: you look past it at what stands behind
            {
                float at = Combat.RayBox(origin - cell, dir, low, high);
                return at >= 0f && at <= maxDist;
            }
            if (type == BlockType.HomeShape || type == BlockType.HomeDecor)
            {
                if (!Home.RayHits(cell, origin, dir, maxDist, out _, out var face)) return false;
                before = cell + face;
                return true;
            }
            if (type == BlockType.RoofSpike)
            {
                float r = RoofSpikes.Reach(world, cell);
                float at = Combat.RayBox(origin - cell, dir, new Vector3(.5f - r, 0f, .5f - r), new Vector3(.5f + r, 1f, .5f + r));
                return at >= 0f && at <= maxDist;
            }
            if (!HalfBlocks.IsHalf(type) || origin.y + dir.y * enter < cell.y + HalfBlocks.Height) return true;
            if (dir.y >= 0f) return false;
            float t = (cell.y + HalfBlocks.Height - origin.y) / dir.y;
            var top = origin + dir * t;
            if (t > maxDist || Mathf.FloorToInt(top.x) != cell.x || Mathf.FloorToInt(top.z) != cell.z) return false;
            before = cell + Vector3Int.up;   // onto its top
            return true;
        }

        /// <summary>Puts a block outline round the shape that is really there.</summary>
        static void Fit(GameObject outline, VoxelWorld world, Vector3Int cell)
        {
            var type = world.GetBlock(cell.x, cell.y, cell.z);
            if (ThinShape.IsThin(type))
            {
                // The outline hugs the pipe or wire (its core and arms), not the whole block.
                var box = ThinShape.BoundsOf(world, cell, type);
                outline.transform.position = box.min - Vector3.one * 0.004f;
                outline.transform.localScale = box.size + Vector3.one * 0.008f;
                return;
            }
            if (HomeBlocks.IsHome(type))
            {
                var box = Home.Outline(cell);
                outline.transform.position = box.min;
                outline.transform.localScale = box.size;
                return;
            }
            Vector3 size = Vector3.one, at = cell;
            if (HalfBlocks.IsHalf(type)) size.y = HalfBlocks.Height;
            else if (MeadowPlants.Box(type, cell.x, cell.z, out var low, out var high)) { size = high - low; at += low; }
            else if (type == BlockType.RoofSpike)
            {
                float r = RoofSpikes.Reach(world, cell);
                size.x = size.z = 2f * r;
                at += new Vector3(.5f - r, 0f, .5f - r);
            }
            outline.transform.localScale = size;
            outline.transform.position = at;
        }

        void ToolBroke(ushort held)
        {
            Sfx.ToolBreak();
        }

        // ---- multiplayer (Assets/Scripts/Net/) ------------------------------------------------
        // On a joined friend's game this component only aims, times the breaking and sends requests (NetClient.SendAct).
        // The host runs the request here "as" that friend (RunRemote): same rules, their inventory, their position.

        bool Dev => gm.ActingRemote ? gm.Acting.DevMode : player.DevMode;
        float Yaw => gm.ActingRemote ? gm.Acting.Yaw : player.Yaw;
        Vector3 LookDir => gm.ActingRemote ? gm.Acting.Look : player.CameraPivot.forward;

        /// <summary>Host: does what a friend asked for, as that friend. Checks that the block is in their reach.</summary>
        internal void RunRemote(PlayerState p, ActKind kind, Vector3Int cell, Vector3Int before, bool crouchPlace)
        {
            var world = VoxelWorld.Instance;
            if (world == null || p.Dead) return;
            if (kind != ActKind.UseAir && kind != ActKind.HitMob && kind != ActKind.FeedMob && kind != ActKind.Punch && kind != ActKind.Grave && Vector3.Distance(p.Eye, cell + Vector3.one * 0.5f) > Reach + 1.5f) return;   // too far away
            // This component's own state belongs to the host's player: keep it and put it back afterwards.
            bool savedPebble = pebbleClick;
            float savedCooldown = cooldown, savedMessage = messageCooldown, savedSwing = SwingTimer;
            var savedNormal = breakNormal;
            try
            {
                using (gm.ActAs(p))
                {
                    messageCooldown = 0f;
                    pebbleClick = false;
                    switch (kind)
                    {
                        case ActKind.Break:
                        {
                            var type = world.GetBlock(cell.x, cell.y, cell.z);
                            if (cell.y <= 0 || type == BlockType.Air || !BlockInfo.IsTargetable(type)) break;
                            if (type == BlockType.Reeds) { CutReeds(world, cell); break; }
                            ushort held = gm.Inventory.SelectedId;
                            var like = Home.Like(type, cell);
                            if (!Dev && !Mining.BreakTime(like, held, out _, out _)) break;   // this tool cannot break it
                            if (!Dev && gm.Inventory.SelectedStack.ChargeWh < Mining.PowerCost(like, gm.Inventory.SelectedStack)) break;
                            breakNormal = before - cell;
                            var tool = ItemInfo.Tool(held);
                            var logs = (tool == ToolKind.Axe || tool == ToolKind.Drill || PowerSuit.IsClaw(held)) && BlockInfo.IsLog(type) ? FindTree(world, cell) : null;
                            if (logs != null && PowerSuit.IsClaw(held) && !Dev && gm.Inventory.SelectedStack.ChargeWh < Mining.PowerCost(like, gm.Inventory.SelectedStack) * logs.Count) logs = null;
                            if (logs != null) FellTree(world, logs, held);
                            else BreakBlock(world, cell, type, held);
                            break;
                        }
                        case ActKind.UseOrPlace:
                            p.PebbleClick = false;
                            if (!crouchPlace && Use(world, cell, before)) { p.PebbleClick = true; break; }
                            Place(world, cell, before, true);
                            break;
                        case ActKind.Place:
                            if (!p.PebbleClick) Place(world, cell, before, false);
                            break;
                        case ActKind.HitMob:
                            if (cell.x > 0) RemoteHitMob(p, cell.x, cell.y, cell.z);
                            break;
                        case ActKind.Punch:
                            Punch(p, p.Eye, p.Look);
                            break;
                        case ActKind.Grave:
                            GraveSystem.Instance?.TakeRemote(p, cell.x);
                            break;
                        case ActKind.FeedMob:
                            var eater = AnimalFarm.Living().Find(x => x.NetId == cell.x);
                            if (cell.x > 0 && eater != null && Vector3.Distance(p.Eye, eater.Body.position) <= FeedReach + 2.5f) FeedAnimal(eater);
                            break;
                        case ActKind.RocketLaunch:
                            if (Rockets.Launch(world, cell, before, out var why)) p.FlightTo = Rockets.Beside(world, before);
                            else gm.ShowToast(why);
                            break;
                        case ActKind.RocketLanded:
                            p.FlightTo = null;
                            break;
                        case ActKind.WakeUp:
                            p.Sleeping = false;
                            break;
                        case ActKind.UseAir:
                            UseItemInAir();
                            break;
                        case ActKind.AnvilStrike:
                        case ActKind.AnvilUse:
                            if (world.GetBlock(cell.x, cell.y, cell.z) == BlockType.Anvil && Machines.Instance != null)
                                UseAnvil(cell, kind == ActKind.AnvilStrike);
                            break;
                    }
                }
            }
            finally
            {
                pebbleClick = savedPebble; cooldown = savedCooldown; messageCooldown = savedMessage; SwingTimer = savedSwing;
                breakNormal = savedNormal;
            }
        }

        /// <summary>Host: one hammer blow on the anvil for a friend (their own game shows no hammer swing yet).</summary>
        void RemoteStrike(BlockEntity bench)
        {
            if (!Anvil.Strike(bench, gm.Inventory, Dev, out bool broke)) return;
            bool finished = Anvil.Ingot(bench.Slots[0].id) != ItemId.None;
            AnvilView.Refresh(bench);
            if (bench.Workpiece != null) bench.Workpiece.Hit(finished);
            Sfx.Forge(bench.Pos + Vector3.up, finished);
            if (finished) gm.ShowToast(ItemInfo.Name(bench.Slots[0].id) + " ready. Right-click to collect");
            if (broke) ToolBroke((ushort)ItemId.Hammer);
        }

        void Message(string text)
        {
            if (messageCooldown > 0f) return;
            messageCooldown = 1.2f;
            gm.ShowToast(text);
        }

        void Update()
        {
            if (surveyLine != null) surveyLine.enabled = false;
            if (SwingTimer > 0f) SwingTimer -= Time.deltaTime;
            cooldown -= Time.deltaTime;
            if (!Input.GetMouseButton(1)) pebbleClick = false;
            hitCooldown -= Time.deltaTime;
            messageCooldown -= Time.deltaTime;

            bool active = gm.InGame && !gm.Paused && !gm.InventoryOpen && !gm.Dead && !player.Frozen && !RocketRide.Riding && !ZipRide.Riding && !Sleep.Lying;
            var world = VoxelWorld.Instance;
            if (!active || world == null || player.CameraPivot == null) { highlight.SetActive(false); HideModeHighlights(); ResetBreak(); return; }

            if (Input.GetKeyDown(Keys.Of(KeyCode.R)) && DrillModes.IsDrill(gm.Inventory.SelectedId))
            {
                DrillModes.Cycle(gm.Inventory.SelectedStack);
                Sfx.Click();
                bool claw = PowerSuit.IsClaw(gm.Inventory.SelectedId);
                gm.ShowToast((claw ? "Claw mode " : "Drill mode ") + DrillModes.Name(DrillModes.Current) + ": " + DrillModes.Describe(DrillModes.Current));
            }

            Vector3 origin = player.CameraPivot.position, dir = LookDir;
            bool hitBlock = Raycast(world, origin, dir, Reach, out var cell, out var before);
            float blockDist = hitBlock ? Vector3.Distance(origin, cell + Vector3.one * 0.5f) : Reach;

            if ((Input.GetMouseButtonDown(0) || Input.GetMouseButton(0) && gm.Inventory.SelectedId == (ushort)ItemId.Chainsaw) && hitCooldown <= 0f && (TryHitCreature(origin, dir, blockDist) || TryHitChicken(origin, dir, blockDist) || TryHitNest(origin, dir, blockDist))) { ResetBreak(); return; }
            if (Input.GetMouseButtonDown(1) && TryGrave(origin, dir, blockDist)) { pebbleClick = true; ResetBreak(); return; }   // your things (Player/Graves.cs)
            if (Input.GetMouseButtonDown(1) && TryPunch(origin, dir, hitBlock)) { pebbleClick = true; ResetBreak(); return; }   // DeepDark/ClawActions.cs
            if (Input.GetMouseButtonDown(1) && TryTrade(origin, dir, blockDist)) { pebbleClick = true; ResetBreak(); return; }
            if (Input.GetMouseButtonDown(1) && TryFeed(origin, dir, blockDist)) { pebbleClick = true; ResetBreak(); return; }   // before eating them yourself

            // A zip line: take hold (ZipLine/ZipRide.cs). Your own game does that.
            if (Input.GetMouseButtonDown(1) && ZipRide.Instance.TryGrab(world, origin, dir, hitBlock, cell, blockDist)) { pebbleClick = true; ResetBreak(); return; }

            if (!hitBlock)
            {
                highlight.SetActive(false);
                HideModeHighlights();
                ResetBreak();
                if (Input.GetMouseButtonDown(1))
                {
                    if (Net.IsClient) NetClient.SendAct(ActKind.UseAir, Vector3Int.zero, Vector3Int.zero, false);   // eat or read: the host decides
                    else UseItemInAir();
                }
                return;
            }
            highlight.SetActive(true);
            Fit(highlight, world, cell);
            breakNormal = before - cell;
            UpdateModeHighlights(world, cell);
            if (Quarry.IsController(gm.Inventory.SelectedBlock))
                PreviewQuarry(world, BlockInfo.IsPebble(world.GetBlock(cell.x,cell.y,cell.z)) ? cell : before);

            if (gm.Inventory.SelectedId == (ushort)ItemId.Hammer && world.GetBlock(cell.x,cell.y,cell.z) == BlockType.Anvil)
            {
                ResetBreak();
                if (Net.IsClient)
                {
                    if (Input.GetMouseButtonDown(0)) { NetClient.SendAct(ActKind.AnvilStrike, cell, before, false); SwingTimer = 0.25f; }
                    else if (Input.GetMouseButtonDown(1)) NetClient.SendAct(ActKind.AnvilUse, cell, before, false);
                }
                else if (Input.GetMouseButtonDown(0)) UseAnvil(cell,true);
                else if (Input.GetMouseButtonDown(1)) UseAnvil(cell,false);
                return;
            }
            if (Input.GetMouseButton(0) || TestDig) HoldBreak(world, cell);
            else ResetBreak();

            // A rocket: get in. Your own game does that, the host only hears about the launch (Rocket/RocketRide.cs).
            if (Input.GetMouseButtonDown(1) && !player.Crouching && Rockets.IsRocket(world.GetBlock(cell.x, cell.y, cell.z))) { pebbleClick = true; RocketRide.Instance.Board(world, cell); return; }

            // Crouched (Left Ctrl) with a block in hand: no using, no screen, just place it (e.g. against a kiln).
            bool crouchPlace = player.Crouching && HoldsPlaceable;
            if (Input.GetMouseButtonDown(1) && !crouchPlace && Home.DefAt(cell) is HomeDef chair && (chair.Shape == HomeShape.Chair || chair.Shape == HomeShape.Armchair)) { pebbleClick = true; player.SitOn(cell); return; }
            if (Net.IsClient)
            {
                // A joined friend asks the host, which opens, uses or places exactly as below (RunRemote).
                if (Input.GetMouseButtonDown(1)) { cooldown = PlaceRepeat; if (!CombatSettings.CanBlock(gm.Inventory.SelectedId)) SwingTimer = 0.25f; NetClient.SendAct(ActKind.UseOrPlace, cell, before, crouchPlace); }
                else if (Input.GetMouseButton(1) && !pebbleClick && cooldown <= 0f && HoldsPlaceable)
                {
                    cooldown = PlaceRepeat;
                    NetClient.SendAct(ActKind.Place, cell, before, crouchPlace);
                }
                return;
            }
            if (Input.GetMouseButtonDown(1)) { cooldown = 0f; if (!crouchPlace && Use(world, cell, before)) return; }
            if (!pebbleClick && Input.GetMouseButton(1) && cooldown <= 0f) Place(world, cell, before, Input.GetMouseButtonDown(1));
        }

        void ResetBreak()
        {
            breakingCell = new Vector3Int(int.MinValue, 0, 0);
            breakTime = 0f;
            BreakProgress = 0f;
            fellLogs = null;
            WrongTool = false;
            Blows = 0;
            BreakingKind = MineKind.None;
            grind.Again();
            sinceBlow = bite = 0f;
        }

        // ---- breaking -------------------------------------------------------------------------

        void CutReeds(VoxelWorld world, Vector3Int cell)
        {
            if (world.SetBlock(cell.x, cell.y, cell.z, BlockType.Air))
                Sfx.Break(BlockType.TallGrass, cell + Vector3.one * .5f);
        }

        void HoldBreak(VoxelWorld world, Vector3Int cell)
        {
            if (cell.y <= 0) return;                              // the bottom layer of the world cannot be dug
            var type = world.GetBlock(cell.x, cell.y, cell.z);
            if (type == BlockType.Reeds)
            {
                if (Net.IsClient) NetClient.SendAct(ActKind.Break, cell, cell + breakNormal, false);
                else CutReeds(world, cell);
                ResetBreak();
                return;
            }
            ushort held = gm.Inventory.SelectedId;
            var like = Home.Like(type, cell);   // a building piece breaks like the wood or stone it is made of
            if (Waiting && cell == sentCell && type == sentType) { if (SwingTimer <= 0f) SwingTimer = 0.25f; return; }   // the host is taking it away

            bool drill = DrillModes.IsDrill(held);
            var mode = DrillModes.For(gm.Inventory.SelectedStack);
            float need = Mining.PowerCost(like, gm.Inventory.SelectedStack);
            if (!Dev && gm.Inventory.SelectedStack.ChargeWh < need)
            {
                if (held == (ushort)ItemId.Chainsaw && need > 0f) Message("The chainsaw's battery is empty");
                if (PowerSuit.IsClaw(held)) Message("The power claw's battery is empty: charge it on a charging table");
                ResetBreak();
                return;
            }
            if (cell != breakingCell || held != breakingTool || Dev != breakingInDev || (drill && mode != breakingMode))
            {
                ResetBreak();
                breakingCell = cell;
                breakingTool = held;
                breakingInDev = Dev;
                breakingMode = mode;
                BreakingKind = MineFeel.KindOf(like);
                if (Dev) breakNeeded = 0.05f;
                else if (!Mining.BreakTime(like, held, out breakNeeded, out string why))
                {
                    if (!string.IsNullOrEmpty(why)) Message(why);
                    breakNeeded = float.PositiveInfinity;
                }
                // Felling: an axe on the bottom log of a tree takes the whole tree.
                var tool = ItemInfo.Tool(held);
                if ((tool == ToolKind.Axe || tool == ToolKind.Drill || PowerSuit.IsClaw(held)) && BlockInfo.IsLog(type))
                {
                    fellLogs = FindTree(world, cell);
                    if (fellLogs != null && PowerSuit.IsClaw(held) && !Dev && gm.Inventory.SelectedStack.ChargeWh < need * fellLogs.Count) fellLogs = null;   // not enough power for the whole tree
                    if (fellLogs != null && !Dev && (tool == ToolKind.Axe || PowerSuit.IsClaw(held)))
                        breakNeeded = held == (ushort)ItemId.Chainsaw ? Mathf.Min(breakNeeded + Chainsaw.SecondsPerLog * (fellLogs.Count - 1), Chainsaw.LongestTree)
                                                                               : Mathf.Min(breakNeeded + 0.3f * (fellLogs.Count - 1), 15f);
                }
                // The wide modes take longer: there is more rock to chew through.
                if (drill && fellLogs == null && !Dev)
                {
                    int blocks = 1;
                    if (mode == DrillMode.Vein) { Cells(world, cell, modeCells); blocks = modeCells.Count; }
                    breakNeeded *= DrillModes.TimeFactor(mode, blocks);
                }
                if (!Dev) breakNeeded /= PowerSuit.DigSpeed(gm.Inventory.SelectedStack);
                if (!Dev) breakNeeded /= Classes.DigSpeed(type);
            }
            bool grinds = MineFeel.Grinds(held);
            sinceBlow += Time.deltaTime;
            if (float.IsInfinity(breakNeeded))
            {
                BreakProgress = 0f;
                WrongTool = BreakingKind != MineKind.None;   // the arm goes on, the block does not care
                if (WrongTool && SwingTimer <= 0f && !CombatSettings.CanBlock(held)) SwingTimer = 0.25f;
                if (WrongTool && grinds && sinceBlow >= MineFeel.ScrapeCycle) Blow();
                return;
            }

            breakTime += Time.deltaTime;
            BreakProgress = Mathf.Clamp01(breakTime / Mathf.Max(breakNeeded, 0.0001f));
            if (SwingTimer <= 0f) SwingTimer = 0.25f;
            if (breakTime < breakNeeded)
            {
                if (Dev) return;
                bool trunk = MineFeel.IsTrunk(like);
                if ((BreakingKind == MineKind.None || trunk) && !ToolView.Showing) Sfx.Mining(type, cell, BreakProgress);   // a held pickaxe or axe plays it on impact
                if (BreakingKind == MineKind.None) return;
                if (grinds)
                {
                    float next = Blows == 0 ? .1f : MineFeel.GrindCycle;
                    bite += Time.deltaTime * grind.Rate(this, Mathf.Max(0f, next - bite), MineFeel.GrindCycle);
                    if (bite >= next) { bite = 0f; grind.Again(); Blow(); }
                }
                else if (sinceBlow > 1.3f) Blow();   // no arm to be seen (on a ladder): it still goes on
                return;
            }

            brokeAt = Time.time;
            if (Net.IsClient)
            {
                NetClient.SendAct(ActKind.Break, cell, cell + breakNormal, false);   // the host breaks it and sends the result
                if (BreakingKind != MineKind.None && !Dev && !MineFeel.IsTrunk(like))
                {
                    // Do not wait for the answer to hear and see your own last blow.
                    sentCell = cell; sentType = type; sentUntil = Time.time + .8f;
                    Sfx.Break(type, cell + Vector3.one * .5f);
                    BreakEffects.Burst(cell, like);
                }
            }
            else if (fellLogs != null) FellTree(world, fellLogs, held);
            else BreakBlock(world, cell, type, held);
            ResetBreak();
        }

        /// <summary>
        /// Drops items on the ground where something broke or died (Drops/DroppedItems.cs): they fall,
        /// lie still, and are picked up by walking over them. Dev mode gets nothing, as before.
        /// </summary>
        void DropAt(List<ItemStack> drops, Vector3 at, bool toYou = false)
        {
            if (Dev) return;
            DroppedItems.SpawnAll(drops, at, false, toYou ? gm.Acting ?? gm.Local : null);   // rock and wood: they come to whoever broke it
        }

        void Give(List<ItemStack> drops)
        {
            if (Dev) return;
            foreach (var d in drops)
                if (gm.Inventory.Add(d) > 0) Message("Inventory full");
        }

        void BreakBlock(VoxelWorld world, Vector3Int cell, BlockType type, ushort held)
        {
            var drops = new List<ItemStack>();
            var like = Home.Like(type, cell);
            // Only release machine cargo once removal succeeds, even in developer mode.
            var controller = (Quarry.IsController(type) || type == BlockType.Anvil) ? Machines.Instance.Get(cell) : null;
            // Crates spill from OnBlockChanged only after the world has actually removed them.
            if (controller == null && !Crates.IsCrate(type) && Machines.IsEntityBlock(type) && Machines.Instance != null)
                drops.AddRange(Machines.Instance.TakeContents(cell));
            bool natural = !world.HasEdit(cell);   // nobody placed it
            if (!world.SetBlock(cell.x, cell.y, cell.z, BlockType.Air)) return;
            // A crank comes off with the grinder it sits on.
            if (type == BlockType.Grinder && world.GetBlock(cell.x, cell.y + 1, cell.z) == BlockType.Crank &&
                world.SetBlock(cell.x, cell.y + 1, cell.z, BlockType.Air)) drops.Add(ItemStack.Of(BlockType.Crank));
            if (BlockInfo.IsDoor(type))
            {
                // The other half of the door goes with it (one door drops).
                int oy = BlockInfo.IsDoorTop(type) ? cell.y - 1 : cell.y + 1;
                if (BlockInfo.IsDoor(world.GetBlock(cell.x, oy, cell.z))) world.SetBlock(cell.x, oy, cell.z, BlockType.Air);
            }
            if (controller != null)
            {
                foreach (var stack in controller.Slots)
                    if (!stack.IsEmpty) drops.Add(stack);
                if (Dev) DroppedItems.SpawnAll(drops,cell + Vector3.one * .5f);
            }
            Sfx.Break(type, cell + new Vector3(0.5f, 0.5f, 0.5f));
            var kind = MineFeel.KindOf(like);
            if (kind != MineKind.None) BreakEffects.Burst(cell, like);
            int first = drops.Count;
            Mining.Drops(type, cell.x, cell.y, cell.z, drops);
            Skills.Mined(type, natural, drops, first);
            Skills.Harvested(type, drops, first);
            if (BlockInfo.IsRichOre(type) && !Dev) Message(ItemInfo.Name((ushort)type) + "!");
            DropAt(drops, cell + new Vector3(0.5f, 0.5f, 0.5f), kind != MineKind.None);
            if (!Dev && ItemInfo.IsPoweredTool(held)) gm.Inventory.Slots[gm.Inventory.Selected].ChargeWh -= Mining.PowerCost(like, gm.Inventory.SelectedStack);
            else if (!Dev && gm.Inventory.WearSelected(Mining.Wear(like, held))) ToolBroke(held);
            if (DrillModes.For(gm.Inventory.SelectedStack) == DrillMode.Vein) BreakVein(world, cell, type, held);
            else if (DrillModes.For(gm.Inventory.SelectedStack) != DrillMode.Single) BreakExtra(world, cell, held);
            SwingTimer = 0.25f;
        }

        // ---- drill modes ----------------------------------------------------------------------

        /// <summary>Can the drill take this block along with the one aimed at? (Machines and lights are left alone.)</summary>
        bool DrillCanTake(BlockType t, ushort held) =>
            t != BlockType.Air && BlockInfo.IsTargetable(t) && !BlockInfo.IsLight(t) && !Machines.IsEntityBlock(t)
            && Mining.BreakTime(t, held, out _, out _);

        /// <summary>The rest of the 3 x 3 square or the 3 x 4 tunnel, as far as the battery lasts.</summary>
        void BreakExtra(VoxelWorld world, Vector3Int target, ushort held)
        {
            DrillModes.Cells(target, breakNormal, LookDir, DrillModes.For(gm.Inventory.SelectedStack), modeCells);
            TakeCells(world, target, held);
        }

        void TakeCells(VoxelWorld world, Vector3Int target, ushort held)
        {
            var drops = new List<ItemStack>();
            float perBlock = Mining.DrillCost(gm.Inventory.SelectedStack, DrillModes.For(gm.Inventory.SelectedStack));
            int sel = gm.Inventory.Selected, mined = 0;
            bool toYou = false;
            world.BeginBatch();
            try
            {
                for (int i = 1; i < modeCells.Count; i++)
                {
                    var c = modeCells[i];
                    if (c.y <= 0 || c.y >= Chunk.H) continue;
                    var t = world.GetBlock(c.x, c.y, c.z);
                    if (!DrillCanTake(Home.Like(t, c), held)) continue;
                    if (!Dev && perBlock > 0f && gm.Inventory.Slots[sel].ChargeWh < perBlock) break;   // out of power
                    bool natural = !world.HasEdit(c);
                    if (!world.SetBlock(c.x, c.y, c.z, BlockType.Air)) continue;
                    int first = drops.Count;
                    Mining.Drops(t, c.x, c.y, c.z, drops);
                    Skills.Mined(t, natural, drops, first, true);
                    if (!Dev && perBlock > 0f) gm.Inventory.Slots[sel].ChargeWh -= perBlock;
                    if (mined < 2) Sfx.Break(t, c + new Vector3(0.5f, 0.5f, 0.5f));
                    if (MineFeel.KindOf(t) != MineKind.None) { toYou = true; if (mined < 8) BreakEffects.Burst(c, t, MineFeel.ExtraChips); }
                    mined++;
                }
            }
            finally { world.EndBatch(); }
            DropAt(drops, target + new Vector3(0.5f, 0.5f, 0.5f), toYou);
        }

        /// <summary>Outlines every extra block the drill will take, so you can see what the mode does before you dig.</summary>
        void UpdateModeHighlights(VoxelWorld world, Vector3Int cell)
        {
            ushort held = gm.Inventory.SelectedId;
            if (DrillModes.For(gm.Inventory.SelectedStack) == DrillMode.Single) { HideModeHighlights(); return; }
            Cells(world, cell, modeCells);
            int shown = 0;
            for (int i = 1; i < modeCells.Count; i++)
            {
                var c = modeCells[i];
                if (c.y <= 0 || c.y >= Chunk.H || !DrillCanTake(world.GetBlock(c.x, c.y, c.z), held)) continue;
                GameObject go;
                if (shown < extraHighlights.Count) go = extraHighlights[shown];
                else
                {
                    go = new GameObject("ModeHighlight");
                    go.AddComponent<MeshFilter>().sharedMesh = highlightMesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = highlight.GetComponent<MeshRenderer>().sharedMaterial;
                    extraHighlights.Add(go);
                }
                go.SetActive(true);
                Fit(go, world, c);
                shown++;
            }
            for (int i = shown; i < extraHighlights.Count; i++) extraHighlights[i].SetActive(false);
        }

        void HideModeHighlights()
        {
            foreach (var go in extraHighlights) if (go != null && go.activeSelf) go.SetActive(false);
        }

        static readonly List<Vector3Int> Around = BuildAround();

        static List<Vector3Int> BuildAround()
        {
            var l = new List<Vector3Int>();
            for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (dx != 0 || dy != 0 || dz != 0) l.Add(new Vector3Int(dx, dy, dz));
            return l;
        }

        /// <summary>
        /// The logs of the tree whose bottom log is at 'start', or null if this isn't the bottom of a tree
        /// (a log with another log under it, or a pile of logs without leaves).
        /// </summary>
        static List<Vector3Int> FindTree(VoxelWorld world, Vector3Int start)
        {
            if (BlockInfo.IsLog(world.GetBlock(start.x, start.y - 1, start.z))) return null; // not the bottom
            var logs = new List<Vector3Int> { start };
            var seen = new HashSet<Vector3Int> { start };
            bool leaves = false;
            for (int i = 0; i < logs.Count && logs.Count < 250; i++)
            {
                foreach (var d in Around)
                {
                    var q = logs[i] + d;
                    if (q.y < start.y || seen.Contains(q)) continue;   // a tree grows up from its foot
                    seen.Add(q);
                    var b = world.GetBlock(q.x, q.y, q.z);
                    if (BlockInfo.IsLog(b)) logs.Add(q);
                    else if (BlockInfo.IsLeaves(b)) leaves = true;
                }
            }
            return leaves ? logs : null;
        }

        void FellTree(VoxelWorld world, List<Vector3Int> logs, ushort held)
        {
            // One use of the axe per log. A worn axe that breaks partway cuts the trunk from the bottom up, one log per
            // use it had left, and the rest of the tree stays standing (Player/TreeCut.cs).
            int uses = Dev ? int.MaxValue : TreeCut.UsesLeft(gm.Inventory.SelectedStack);
            if (uses < logs.Count)
            {
                CutPartOfTree(world, TreeCut.Plan(logs, uses), held);
                return;
            }
            var drops = new List<ItemStack>();
            BlockType logType;
            world.BeginBatch();
            try
            {
                // Leaves near the trunk and branches fall with it.
                var leaves = new HashSet<Vector3Int>();
                foreach (var l in logs)
                    for (int dy = -1; dy <= 4; dy++)
                        for (int dz = -4; dz <= 4; dz++)
                            for (int dx = -4; dx <= 4; dx++)
                            {
                                var q = new Vector3Int(l.x + dx, l.y + dy, l.z + dz);
                                if (BlockInfo.IsLeaves(world.GetBlock(q.x, q.y, q.z))) leaves.Add(q);
                            }
                // What kind of tree is it? (decides which sapling it drops: oak, pine or rubber)
                logType = world.GetBlock(logs[0].x, logs[0].y, logs[0].z);
                bool pine = false;
                foreach (var q in leaves) if (world.GetBlock(q.x, q.y, q.z) == BlockType.PineNeedles) { pine = true; break; }
                SaplingGrowth.AddDrops(logType, pine, logs[0], drops);

                foreach (var l in logs)
                {
                    var t = world.GetBlock(l.x, l.y, l.z);
                    if (world.SetBlock(l.x, l.y, l.z, BlockType.Air)) drops.Add(ItemStack.Of(t));
                }
                foreach (var q in leaves)
                {
                    world.SetBlock(q.x, q.y, q.z, BlockType.Air);
                    Mining.LeafStick(q.x, q.y, q.z, BalanceSettings.FelledTreeStickChance, drops);   // sticks from a felled tree
                }
            }
            finally { world.EndBatch(); }
            Sfx.Break(BlockType.Log, logs[0] + new Vector3(0.5f, 0.5f, 0.5f));
            Sfx.TreeFall(logs[logs.Count - 1] + new Vector3(0.5f, 0.5f, 0.5f));
            BreakEffects.Burst(logs[0], logType);
            DropAt(drops, logs[0] + new Vector3(0.5f, 0.5f, 0.5f), true);
            if (!Dev && held == (ushort)ItemId.Chainsaw) gm.Inventory.Slots[gm.Inventory.Selected].ChargeWh -= Chainsaw.CutWh * logs.Count;
            else if (PowerSuit.IsClaw(held)) { if (!Dev) gm.Inventory.Slots[gm.Inventory.Selected].ChargeWh -= Mining.DrillCost(gm.Inventory.SelectedStack, DrillMode.Single) * logs.Count; }
            else if (!Dev && gm.Inventory.WearSelected(logs.Count)) ToolBroke(held);
            SwingTimer = 0.25f;
        }

        /// <summary>The axe breaks partway: only these logs (the bottom of the trunk) come off; leaves and the rest stay.</summary>
        void CutPartOfTree(VoxelWorld world, List<Vector3Int> cut, ushort held)
        {
            var drops = new List<ItemStack>();
            world.BeginBatch();
            try
            {
                foreach (var l in cut)
                {
                    var t = world.GetBlock(l.x, l.y, l.z);
                    if (world.SetBlock(l.x, l.y, l.z, BlockType.Air)) drops.Add(ItemStack.Of(t));
                }
            }
            finally { world.EndBatch(); }
            if (cut.Count > 0)
            {
                Sfx.Break(BlockType.Log, cut[0] + new Vector3(0.5f, 0.5f, 0.5f));
                BreakEffects.Burst(cut[0], BlockType.Log);
                DropAt(drops, cut[0] + new Vector3(0.5f, 0.5f, 0.5f), true);
            }
            if (held == (ushort)ItemId.Chainsaw) gm.Inventory.Slots[gm.Inventory.Selected].ChargeWh -= Chainsaw.CutWh * cut.Count;
            else if (gm.Inventory.WearSelected(Mathf.Max(1, cut.Count))) ToolBroke(held);
            SwingTimer = 0.25f;
        }

        /// <summary>Tests: a left click aimed at this point. True if there was something to hit there and the arm was ready.</summary>
        internal bool StrikeForTest(Vector3 at)
        {
            if (hitCooldown > 0f) return false;
            Vector3 eye = player.CameraPivot.position;
            return TryHitCreature(eye, (at - eye).normalized, Reach);
        }

        /// <summary>Tests: a right click into the air.</summary>
        internal bool UseItemForTest() => UseItemInAir();

        /// <summary>Tests: the same for a web or egg sac.</summary>
        internal bool StrikeNestForTest(Vector3 at)
        {
            if (hitCooldown > 0f) return false;
            Vector3 eye = player.CameraPivot.position;
            return TryHitNest(eye, (at - eye).normalized, Reach);
        }

        /// <summary>Every hit on a creature costs stamina, more with a heavy weapon (Combat/CombatSettings.cs). Too tired: no hit.</summary>
        bool CanStrike()
        {
            if (player.Stamina.TrySpend(CombatSettings.AttackStamina(gm.Inventory.SelectedId))) return true;
            hitCooldown = 0.15f;
            return false;
        }

        /// <summary>Resolve the nearest goblin or wild animal in melee range.</summary>
        bool TryHitCreature(Vector3 origin, Vector3 dir, float maxDist)
        {
            Goblin best = null;
            float bestT = Mathf.Min(maxDist, Combat.AttackReach);
            foreach (var g in Goblin.All)
            {
                if (g == null) continue;
                Vector3 p = g.transform.position;
                float t = Combat.RayBox(origin, dir, new Vector3(p.x - Goblin.HalfWidth, p.y, p.z - Goblin.HalfWidth),
                                                     new Vector3(p.x + Goblin.HalfWidth, p.y + g.BodyHeight, p.z + Goblin.HalfWidth));
                if (t < 0f || t > bestT) continue;
                best = g; bestT = t;
            }
            WildAnimal animal = null;
            foreach (var a in WildAnimal.All)
            {
                if (a == null || a.Health <= 0) continue;
                float t = a.RayHit(origin, dir);
                if (t < 0f || t > bestT || !a.CanSee(gm.World, origin)) continue;
                animal = a; bestT = t;
            }
            Animal beast = null;   // goats, pigs, deer, foxes
            foreach (var a in Animal.All)
            {
                if (a == null || a.Health <= 0) continue;
                float t = a.RayHit(origin, dir);
                if (t < 0f || t > bestT) continue;
                beast = a; bestT = t;
            }
            Golem golem = null;   // cannot be hurt: a swing at one only frightens it
            foreach (var g in Golem.All)
            {
                float t = g.RayHit(origin, dir);
                if (t < 0f || t > bestT) continue;
                golem = g; bestT = t;
            }
            if (golem != null)
            {
                hitCooldown = Combat.AttackCooldown;
                SwingTimer = 0.25f;
                if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(golem.NetId, 5, 0), Vector3Int.zero, false);
                else golem.Scare();
                return true;
            }
            LavaFrog frog = null;
            foreach (var f in LavaFrog.All)
            {
                float t = f.RayHit(origin, dir);
                if (t < 0f || t > bestT) continue;
                frog = f; bestT = t;
            }
            Blindhorn horn = null;
            foreach (var h in Blindhorn.All)
            {
                float t = h.RayHit(origin, dir);
                if (t < 0f || t > bestT) continue;
                horn = h; bestT = t;
            }
            DeepMob deep = null;   // the glowback, the Stalker and what lives in the jungle (DeepDark/DeepMob.cs)
            foreach (var d in DeepMob.All)
            {
                float t = d.RayHit(origin, dir);
                if (t < 0f || t > bestT) continue;
                deep = d; bestT = t;
            }
            if (best == null && animal == null && beast == null && frog == null && horn == null && deep == null) return false;
            if (!CanStrike()) return true;
            HitSound.Swing(gm.Inventory.SelectedId, 0.8f);
            HitSound.Land(gm.Inventory.SelectedId, origin + dir * bestT);
            hitCooldown = Combat.AttackCooldown;
            SwingTimer = 0.25f;
            if (deep != null)
            {
                if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(deep.NetId, 8, 0), Vector3Int.zero, false);
                else StrikeDeep(deep, origin);
            }
            else if (horn != null)
            {
                if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(horn.NetId, 7, 0), Vector3Int.zero, false);
                else StrikeHorn(horn, origin);
            }
            else if (frog != null)
            {
                if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(frog.NetId, 6, 0), Vector3Int.zero, false);
                else StrikeFrog(frog);
            }
            else if (beast != null)
            {
                if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(beast.NetId, 3, 0), Vector3Int.zero, false);
                else StrikeBeast(beast);
            }
            else if (animal != null)
            {
                if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(animal.NetId, 2, 0), Vector3Int.zero, false);
                else StrikeAnimal(animal);
            }
            else if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(best.NetId, 0, 0), Vector3Int.zero, false);
            else StrikeGoblin(best, dir);
            return true;
        }

        void StrikeGoblin(Goblin g, Vector3 dir)
        {
            ushort held = gm.Inventory.SelectedId;
            Vector3 knock = new Vector3(dir.x, 0f, dir.z).normalized * 7f + Vector3.up * 4f;
            g.Hurt(Skills.Strike(Combat.DamageOf(gm.Inventory.SelectedStack, Dev), true), knock);
            WearWeapon(held);
        }

        void StrikeAnimal(WildAnimal animal)
        {
            ushort held = gm.Inventory.SelectedId;
            animal.Hurt(Skills.Strike(Combat.DamageOf(gm.Inventory.SelectedStack, Dev), animal.Fish == null));
            WearWeapon(held);
        }

        void StrikeFrog(LavaFrog frog)
        {
            ushort held = gm.Inventory.SelectedId;
            frog.Hurt(Skills.Strike(Combat.DamageOf(gm.Inventory.SelectedStack, Dev), true));
            WearWeapon(held);
        }

        void StrikeHorn(Blindhorn horn, Vector3 from)
        {
            ushort held = gm.Inventory.SelectedId;
            horn.Hurt(Skills.Strike(Combat.DamageOf(gm.Inventory.SelectedStack, Dev), true), from);
            WearWeapon(held);
        }

        void StrikeBeast(Animal a)
        {
            ushort held = gm.Inventory.SelectedId;
            if (a.Hurt(Skills.Strike(Combat.DamageOf(gm.Inventory.SelectedStack, Dev), false)) && !Dev)
                DropAt(new List<ItemStack> { a.Drop() }, a.transform.position + Vector3.up * 0.4f);
            WearWeapon(held);
        }

        void WearWeapon(ushort held)
        {
            if (PowerSuit.IsClaw(held))
            {
                int s = gm.Inventory.Selected;
                if (!Dev) gm.Inventory.Slots[s].ChargeWh = Mathf.Max(0f, gm.Inventory.Slots[s].ChargeWh - PowerSuit.ClawHitWh * PowerSuit.Thrift(gm.Inventory.Slots[s]));
                return;
            }
            if (held == (ushort)ItemId.Chainsaw)
            {
                int s = gm.Inventory.Selected;
                if (!Dev && gm.Inventory.Slots[s].ChargeWh >= Chainsaw.HitWh) gm.Inventory.Slots[s].ChargeWh -= Chainsaw.HitWh;
                return;
            }
            if (!Dev && (held == (ushort)ItemId.IronSword || held == (ushort)ItemId.RubySword || held == (ushort)ItemId.DiamondSword || held == (ushort)ItemId.FlintKnife || ItemInfo.Tool(held) == ToolKind.Axe) && gm.Inventory.WearSelected(1))
                ToolBroke(held);
        }

        bool TryHitChicken(Vector3 origin, Vector3 dir, float maxDist)
        {
            Chicken best = null;
            float bestT = maxDist;
            foreach (var c in Chicken.All)
            {
                if (c == null) continue;
                Vector3 centre = c.transform.position + Vector3.up * 0.35f;
                float t = Vector3.Dot(centre - origin, dir);
                if (t < 0f || t > bestT) continue;
                if ((origin + dir * t - centre).sqrMagnitude > 0.45f * 0.45f) continue;
                best = c; bestT = t;
            }
            if (best == null) return false;
            if (!CanStrike()) return true;
            HitSound.Swing(gm.Inventory.SelectedId, 0.8f);
            hitCooldown = 0.35f;
            SwingTimer = 0.25f;
            if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(best.NetId, 1, 0), Vector3Int.zero, false);
            else StrikeChicken(best);
            return true;
        }

        /// <summary>A web, an egg sac or a thread of a spider nest (Wildlife/SpiderNestView.cs). Any item breaks it.</summary>
        bool TryHitNest(Vector3 origin, Vector3 dir, float maxDist)
        {
            var nest = SpiderNestView.Aim(origin, dir, Mathf.Min(maxDist, Reach), out int key);
            if (nest == null) return false;
            hitCooldown = 0.25f;
            SwingTimer = 0.25f;
            if (Net.IsClient) NetClient.SendAct(ActKind.HitMob, new Vector3Int(nest.NetId, 4, key), Vector3Int.zero, false);
            nest.Break(key);      // at once, also on a joined game
            return true;
        }

        /// <summary>Right-click on your own grave: everything in it comes back.</summary>
        public bool TryGrave(Vector3 origin, Vector3 dir, float blockDist)
        {
            var graves = GraveSystem.Instance;
            if (graves == null || !graves.Aimed(origin, dir, Mathf.Min(Reach, blockDist + 0.7f), out int id)) return false;
            SwingTimer = 0.25f;
            if (Net.IsClient) NetClient.SendAct(ActKind.Grave, new Vector3Int(id, 0, 0), Vector3Int.zero, false);
            else graves.Take(id, gm.Local, "");
            return true;
        }

        const float FeedReach = 4.5f;

        /// <summary>Right click on the last dwarf, whatever you hold (Kingdom/Craftsman.cs).</summary>
        bool TryTrade(Vector3 origin, Vector3 dir, float maxDist)
        {
            var dwarf = KingdomLife.Instance != null ? KingdomLife.Instance.Dwarf : null;
            if (dwarf == null) return false;
            float t = dwarf.RayHit(origin, dir);
            if (t < 0f || t > Mathf.Min(maxDist, KingdomSettings.TradeReach)) return false;
            gm.OpenScreen(UiScreen.Trade, null);
            return true;
        }

        /// <summary>Right click on a goat, pig or chicken with berries in hand (Animals/AnimalFarm.cs).</summary>
        bool TryFeed(Vector3 origin, Vector3 dir, float maxDist)
        {
            if (gm.Inventory.SelectedId != (ushort)ItemId.Berries) return false;
            IFarmAnimal best = null;
            float bestT = Mathf.Min(maxDist, FeedReach);
            foreach (var a in AnimalFarm.Living())
            {
                float t = a.RayHit(origin, dir);
                if (t < 0f || t > bestT) continue;
                best = a; bestT = t;
            }
            if (best == null) return false;
            SwingTimer = 0.25f;
            if (Net.IsClient) NetClient.SendAct(ActKind.FeedMob, new Vector3Int(best.NetId, 0, 0), Vector3Int.zero, false);
            else FeedAnimal(best);
            return true;
        }

        void FeedAnimal(IFarmAnimal a)
        {
            if (gm.Inventory.SelectedId != (ushort)ItemId.Berries) return;
            if (AnimalFarm.Feed(a, out string message))
            {
                Sfx.Eat();
                if (!Dev) gm.Inventory.TakeSelected();
            }
            gm.ShowToast(message);
        }

        void StrikeChicken(Chicken c)
        {
            if (c.Hit() && !Dev)
                DropAt(new List<ItemStack> { ItemStack.Of(ItemId.RawChicken, Random.value < 0.4f ? 2 : 1) }, c.transform.position + Vector3.up * 0.3f);
        }

        /// <summary>Host checks reach for goblins (0), chickens (1), wildlife (2), goats, pigs, deer and foxes (3), the
        /// pieces of a spider nest (4, with which piece), golems (5), lava frogs (6), blindhorns (7) and the creatures of the deep dark (8).</summary>
        void RemoteHitMob(PlayerState p, int id, int kind, int piece)
        {
            // Their game draws enemies a moment in the past, so allow a couple of blocks more than the reach.
            const float Slack = 2.5f;
            if (kind == 4)
            {
                var nest = SpiderNestView.All.Find(x => x != null && x.NetId == id);
                if (nest != null && nest.TryPiece(piece, out var at) && Vector3.Distance(p.Eye, at) <= Reach + Slack) nest.Break(piece);
            }
            else if (kind == 0)
            {
                var g = Goblin.All.Find(x => x != null && x.NetId == id);
                if (g != null && Vector3.Distance(p.Eye, g.transform.position + Vector3.up * 0.9f) <= Combat.AttackReach + Slack) StrikeGoblin(g, p.Look);
            }
            else if (kind == 2)
            {
                var a = WildAnimal.All.Find(x => x != null && x.NetId == id && x.Health > 0);
                if (a != null && Vector3.Distance(p.Eye, a.transform.position + Vector3.up) <= Combat.AttackReach + Slack &&
                    a.CanSee(gm.World, p.Eye)) StrikeAnimal(a);
            }
            else if (kind == 3)
            {
                var a = Animal.All.Find(x => x != null && x.NetId == id && x.Health > 0);
                if (a != null && Vector3.Distance(p.Eye, a.transform.position + Vector3.up * 0.6f) <= Combat.AttackReach + Slack) StrikeBeast(a);
            }
            else if (kind == 5)
            {
                var g = Golem.All.Find(x => x != null && x.NetId == id);
                if (g != null && Vector3.Distance(p.Eye, g.transform.position + Vector3.up * 0.5f) <= Combat.AttackReach + Slack) g.Scare();
            }
            else if (kind == 6)
            {
                var f = LavaFrog.All.Find(x => x != null && x.NetId == id);
                if (f != null && Vector3.Distance(p.Eye, f.transform.position + Vector3.up * 0.3f) <= Combat.AttackReach + Slack) StrikeFrog(f);
            }
            else if (kind == 8)
            {
                var d = DeepMob.All.Find(x => x != null && x.NetId == id);
                if (d != null && Vector3.Distance(p.Eye, d.transform.position + Vector3.up * .9f) <= Combat.AttackReach + Slack + .8f) StrikeDeep(d, p.Eye);
            }
            else if (kind == 7)
            {
                var h = Blindhorn.All.Find(x => x != null && x.NetId == id);
                if (h != null && Vector3.Distance(p.Eye, h.transform.position + Vector3.up * .8f) <= Combat.AttackReach + Slack + .8f) StrikeHorn(h, p.Eye);
            }
            else if (kind == 1)
            {
                var c = Chicken.All.Find(x => x != null && x.NetId == id);
                if (c != null && Vector3.Distance(p.Eye, c.transform.position + Vector3.up * 0.35f) <= Reach + Slack) StrikeChicken(c);
            }
        }

        // ---- right mouse --------------------------------------------------------------------

        /// <summary>Right click on a block: open it, tap it, or use the item in hand. True if something happened.</summary>
        void UseAnvil(Vector3Int cell, bool strike)
        {
            pebbleClick = true;
            var bench = Machines.Instance.Get(cell);
            var bag = gm.Inventory;
            var work = bench.Slots[0];
            if (work.IsEmpty)
            {
                if (!Anvil.Load(bench,bag)) { Message("Place an ingot with right-click"); return; }
                Sfx.Place(BlockType.Anvil,cell + Vector3.up);
                gm.ShowToast("Equip a hammer and strike three times");
            }
            else if (bag.SelectedId == (ushort)ItemId.Hammer && Anvil.Plate(work.id) != ItemId.None)
            {
                if (gm.ActingRemote) RemoteStrike(bench);   // a friend's blow (no swing animation on the host)
                else GetComponent<ToolView>().HammerAt(bench);
                return;
            }
            else if (strike) { Message("Right-click to collect the plate"); return; }
            else if (!Anvil.Take(bench,bag)) { Message("Inventory full"); return; }
            else Sfx.Pickup();
            AnvilView.Refresh(bench);
        }

        internal bool ForgeImpact(BlockEntity bench)
        {
            var eye = player.CameraPivot;
            var world = VoxelWorld.Instance;
            if (!gm.InGame || gm.Paused || gm.InventoryOpen || gm.Dead || player.Frozen ||
                !Raycast(world,eye.position,eye.forward,Reach,out var pos,out _) ||
                pos != bench.Pos || Machines.Instance.Get(pos) != bench ||
                !Anvil.Strike(bench,gm.Inventory,Dev,out bool broke)) return false;
            bool finished = Anvil.Ingot(bench.Slots[0].id) != ItemId.None;
            AnvilView.Refresh(bench);
            if (bench.Workpiece != null) bench.Workpiece.Hit(finished);
            Sfx.Forge(pos + Vector3.up,finished);
            if (finished) gm.ShowToast(ItemInfo.Name(bench.Slots[0].id) + " ready. Right-click to collect");
            if (broke) ToolBroke((ushort)ItemId.Hammer);
            return true;
        }

        /// <summary>One right click on a crank: a fifth of a turn (Machines/Processing.cs TurnCrank). A full turn grinds the ingot below.</summary>
        void UseCrank(Vector3Int cell)
        {
            pebbleClick = true;   // this click turns the crank: don't place the held block next to it
            var result = Machines.Instance.TurnCrank(cell);
            var crank = Machines.Instance.Get(cell);
            if (crank != null) CrankView.Turned(crank);
            switch (result)
            {
                case Machines.CrankTurn.NoGrinder: Message("The crank only turns on top of a grinder"); return;
                case Machines.CrankTurn.Full: Message("The grinder's output is full"); break;
                case Machines.CrankTurn.Ground: Sfx.Break(BlockType.Grinder, cell + Vector3.down * 0.5f + new Vector3(0.5f, 0.5f, 0.5f)); break;
            }
            Sfx.Mining(BlockType.Grinder, cell + Vector3Int.down, 0.5f);
            SwingTimer = 0.25f;
        }

        bool Use(VoxelWorld world, Vector3Int cell, Vector3Int before)
        {
            var type = world.GetBlock(cell.x, cell.y, cell.z);
            ushort held = gm.Inventory.SelectedId;

            if (Crates.IsCrate(type) && Crates.IsKit(held))
            {
                pebbleClick = true;
                if (Machines.Instance != null && Machines.Instance.TryUpgradeCrate(cell,gm.Inventory))
                {
                    Sfx.Place(world.GetBlock(cell.x,cell.y,cell.z),cell + Vector3.one * .5f);
                    SwingTimer = .25f;
                }
                return true;
            }
            // Tier 3: an explosive charge right-clicked against Voltite goes off at once (Tier3/ExplosiveCharge.cs).
            if (held == (ushort)ItemId.ExplosiveCharge && type == BlockType.Voltite)
            {
                pebbleClick = true;
                PlaceCharge(world, cell);
                return true;
            }
            if (type == BlockType.Anvil) { UseAnvil(cell,false); return true; }
            if (type == BlockType.Crank && Machines.Instance != null) { UseCrank(cell); return true; }
            if (!Dev && BlockInfo.IsPebble(type))
            {
                pebbleClick = true; // Don't place a held block on the next frame of this click.
                CollectPebble(world, cell, type);
                return true;
            }
            if (held == (ushort)ItemId.Chisel && BlockInfo.NextCarving(type) != BlockType.Air)
            {
                // Chisel: cut marble or sandstone into its next form, right where it is.
                if (!world.SetBlock(cell.x, cell.y, cell.z, BlockInfo.NextCarving(type))) return true;
                Vector3 face = cell + Vector3.one * 0.5f + (Vector3)(before - cell) * 0.52f;
                var fx = GetComponent<BreakEffects>();
                if (fx != null) for (int i = 0; i < 5; i++) fx.SpawnChip(face + Random.insideUnitSphere * 0.2f, (Vector3)(before - cell) * 1.5f + Random.insideUnitSphere * 1.2f + Vector3.up, type);
                Sfx.Mining(type, cell, 0.5f);
                SwingTimer = 0.25f;
                if (!Dev && gm.Inventory.WearSelected(1)) ToolBroke(held);
                return true;
            }
            if (HomeBlocks.IsHome(type) && UseHome(world, cell, before, held)) return true;   // doors, lamps, beds, the singing fish (Home/HomeActions.cs)
            if (UseFarm(world, cell, type, held)) return true;   // hoe, seeds, picking crops (Farming/FarmActions.cs)
            if (BlockInfo.IsBerryBush(type))
            {
                pebbleClick = true; // this click is used up: don't place the held block next to it
                // Pick the berries; the bush grows them back after a while (Machines). Breaking it destroys it.
                if (type == BlockType.BerryBushPicked) { Message("No berries yet: come back later"); return true; }
                if (!world.SetBlock(cell.x, cell.y, cell.z, BlockType.BerryBushPicked)) return true;
                if (!Dev) Give(new List<ItemStack> { ItemStack.Of(ItemId.Berries, Random.value < 0.35f ? 3 : 2) });
                Sfx.Pickup();
                SwingTimer = 0.25f;
                return true;
            }
            if (BlockInfo.Toggled(type) != BlockType.Air)
            {
                pebbleClick = true;
                // Open or close a door (both halves) or a gate.
                world.BeginBatch();
                try
                {
                    world.SetBlock(cell.x, cell.y, cell.z, BlockInfo.Toggled(type));
                    if (BlockInfo.IsDoor(type))
                    {
                        int oy = BlockInfo.IsDoorTop(type) ? cell.y - 1 : cell.y + 1;
                        var other = world.GetBlock(cell.x, oy, cell.z);
                        if (BlockInfo.IsDoor(other)) world.SetBlock(cell.x, oy, cell.z, BlockInfo.Toggled(other));
                    }
                }
                finally { world.EndBatch(); }
                Sfx.Place(BlockType.Planks, cell + new Vector3(0.5f, 0.5f, 0.5f));
                SwingTimer = 0.25f;
                return true;
            }
            if (BlockInfo.IsBeacon(type))
            {
                // Consume the whole click, including held placement after the toggle.
                pebbleClick = true;
                if (Machines.ToggleBeacon(world, cell)) { Sfx.Place(BlockType.Glass, cell + new Vector3(0.5f, 0.5f, 0.5f)); SwingTimer = 0.25f; }
                return true;
            }
            if (Crops.IsCrop(type)) return UseItemInAir();   // growing, with food in hand: eat
            if (BlockInfo.IsLight(type) || BlockInfo.IsSapling(type)) return false;   // nothing to open: right click keeps placing what you hold
            if (type == BlockType.CraftingTable) { gm.OpenScreen(UiScreen.CraftingTable, null); return true; }
            if (type == BlockType.HugeCraftingTable) { gm.OpenScreen(UiScreen.CraftingTable5, null); return true; }   // tier 3 (DeepDark/); the automatic tables are machines
            if (type == BlockType.LargeCraftingTable) { gm.OpenScreen(UiScreen.CraftingTable4, null); return true; }
            if (type == BlockType.TreeTapBlock && Machines.Instance != null)
            {
                // Collect what the tap has dripped.
                var tap = Machines.Instance.Get(cell);
                int n = tap == null || tap.Slots[0].IsEmpty ? 0 : tap.Slots[0].count;
                if (n == 0) return true;
                if (!Dev) { var sap = tap.Slots[0]; sap.count = Skills.Tapped(n); Give(new List<ItemStack> { sap }); }
                tap.Slots[0] = default;
                Machines.Instance.RegisterCollect(cell);
                SwingTimer = 0.25f;
                return true;
            }
            if (Machines.IsEntityBlock(type) && Machines.Instance != null)
            {
                gm.OpenScreen(UiScreen.Machine, Machines.Instance.Get(cell));
                return true;
            }
            if ((type == BlockType.CopperWire || type == BlockType.InsulatedCopperWire || type == BlockType.GoldCable || type == BlockType.TitaniumCable) && Machines.Instance != null)
            {
                var n = Machines.Instance.NetworkAt(cell);
                Message(n == null ? "Wire: not connected to any machine"
                    : $"Wire: carries up to {n.CapacityW:0} W, loses {Machines.WireLossPerBlock(type) * 100f:0.##}% per block ({(1f - n.Transmittance) * 100f:0.#}% on this grid). A grid monitor on it shows the grid's power");   // the grid numbers live on the grid monitor
                return true;
            }
            bool autoTap = held == (ushort)BlockType.AutoTreeTap;   // Machines/RubberLine.cs
            if (held == (ushort)ItemId.TreeTap || autoTap)
            {
                // Place the tap on the side of a rubber log.
                if (type != BlockType.RubberLog) { if (autoTap) Message("The automatic tree tap goes on the side of a rubber tree"); return true; }
                if (RubberTrees.HasTap(world, cell)) { if (autoTap) Message("This rubber tree already has a tap"); return true; }
                var at = world.GetBlock(before.x, before.y, before.z);
                var support = cell - before;
                if (support.y != 0 || support.sqrMagnitude != 1 || Machines.Instance == null ||
                    (at != BlockType.Air && !BlockInfo.IsPebble(at))) return true;
                // SetBlock creates the entity. Defer meshing until its clicked face is recorded.
                world.BeginBatch();
                try
                {
                    if (!world.SetBlock(before.x, before.y, before.z, autoTap ? BlockType.AutoTreeTap : BlockType.TreeTapBlock)) return true;
                    Machines.Instance.Get(before).TapSupport = support;
                    if (!Dev) gm.Inventory.TakeSelected();
                }
                finally { world.EndBatch(); }
                if (autoTap) Sfx.Place(BlockType.AutoTreeTap, before + Vector3.one * 0.5f);
                SwingTimer = 0.25f;
                return true;
            }
            if (held == (ushort)ItemId.ExplosiveCharge) { Message("An explosive charge only works against Voltite"); return true; }
            return UseItemInAir();
        }

        /// <summary>
        /// Tier 3: the explosive charge in hand goes off against the Voltite block 'cell' (Tier3/ExplosiveCharge.cs). The host
        /// does it, also for a friend (RunRemote): what it frees goes into the inventory of whoever placed the charge, and what
        /// does not fit drops at their feet. Dev mode keeps the charge but still gets the Voltite.
        /// </summary>
        void PlaceCharge(VoxelWorld world, Vector3Int cell)
        {
            var drops = new List<ItemStack>();
            var removed = new List<(Vector3Int at, BlockType was)>();
            if (ExplosiveCharge.Detonate(world, cell, drops, removed) == 0) return;
            if (!Dev) gm.Inventory.TakeSelected();
            ExplosiveCharge.Effects(cell, removed);
            int voltite = 0;
            var left = new List<ItemStack>();
            foreach (var d in drops)
            {
                if (d.id == (ushort)ItemId.Voltite) voltite += d.count;
                int rest = gm.Inventory.Add(d);
                if (rest > 0) { var s = d; s.count = rest; left.Add(s); }
            }
            var feet = gm.ActingRemote ? gm.Acting.Position : transform.position;
            if (left.Count > 0) DroppedItems.SpawnAll(left, feet + Vector3.up * 0.4f);
            if (voltite > 0) gm.ShowToast(voltite == 1 ? "Blasted free: 1 Voltite" : $"Blasted free: {voltite} Voltite");
            SwingTimer = 0.25f;
        }

        /// <summary>Tests (Tier3/Tier3GameTest.cs): a right click on 'cell' from 'before', as the local player.</summary>
        internal bool TestUse(Vector3Int cell, Vector3Int before) => Use(VoxelWorld.Instance, cell, before);

        /// <summary>Tests (Tier3/Tier3GameTest.cs): one frame of holding the left button on 'cell' (true once it is broken).</summary>
        internal void TestPlace(Vector3Int hit, Vector3Int at) => Place(VoxelWorld.Instance, hit, at, true);
        internal bool TestHoldBreak(Vector3Int cell)
        {
            var world = VoxelWorld.Instance;
            breakNormal = Vector3Int.up;
            HoldBreak(world, cell);
            return world.GetBlock(cell.x, cell.y, cell.z) == BlockType.Air;
        }

        /// <summary>Things you can do with the item in hand without a block: eat, read the book.</summary>
        bool UseItemInAir()
        {
            ushort held = gm.Inventory.SelectedId;
            if (held == (ushort)ItemId.RecipeBook) { gm.OpenScreen(UiScreen.RecipeBook, null); return true; }
            if (held == (ushort)ItemId.Flint) { ThrowFlint(); return true; }
            if (!Meals.IsFood(held)) return false;
            var eaten = gm.ActingRemote ? gm.Acting.Meals : player.Food.Meals;
            if (!Meals.CanEat(eaten, held, out string why)) { Message(why); return true; }
            Meals.Eat(eaten, held);
            // A friend eats: the host takes the food from their inventory, their own game does the rest.
            if (gm.ActingRemote) NetServer.Instance?.SendAte(gm.Acting, held);
            else
            {
                Sfx.Eat();
                HandMotion.Ate(held);
                if (held == (ushort)ItemId.Cheeseburger) player.Health.Heal(999);
                SwingTimer = 0.25f;
            }
            if (!Dev) gm.Inventory.TakeSelected();
            return true;
        }

        /// <summary>A flint thrown away makes a noise where it lands: for whoever hunts by ear (Wildlife/Blindhorn.cs). You can pick it up again.</summary>
        void ThrowFlint()
        {
            Vector3 eye = gm.ActingRemote ? gm.Acting.Eye : player.CameraPivot.position, dir = LookDir;
            Bolt.Toss(eye + dir * .35f, dir * Bolt.TossSpeed + Vector3.up * 1.5f, Dev ? default : ItemStack.Of(ItemId.Flint));
            if (!gm.ActingRemote) { HitSound.Swing(0, .7f); SwingTimer = 0.25f; }
            if (!Dev) gm.Inventory.TakeSelected();
        }

        LineRenderer surveyLine;
        Vector3Int QuarryForward => Quarry.Facing(Quaternion.Euler(0,Yaw,0)*Vector3.forward);

        void PreviewQuarry(VoxelWorld world, Vector3Int at)
        {
            if (surveyLine == null)
            {
                surveyLine = new GameObject("Quarry survey").AddComponent<LineRenderer>();
                surveyLine.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                surveyLine.widthMultiplier = .085f;
                surveyLine.positionCount = 4;
                surveyLine.loop = true;
            }
            var direction = QuarryForward;
            int span = Quarry.SpanOf(gm.Inventory.SelectedBlock);
            bool valid = Quarry.ValidSite(at,direction,span) && Quarry.Loaded(world,at,direction,span) &&
                !OverlapsPlayer(at) && world.GetBlock(at.x,at.y,at.z)==BlockType.Air;
            var area = Quarry.Bounds(at,direction,span);
            float y = at.y + .16f;
            surveyLine.SetPosition(0,new Vector3(area.xMin,y,area.yMin));
            surveyLine.SetPosition(1,new Vector3(area.xMax,y,area.yMin));
            surveyLine.SetPosition(2,new Vector3(area.xMax,y,area.yMax));
            surveyLine.SetPosition(3,new Vector3(area.xMin,y,area.yMax));
            surveyLine.startColor = surveyLine.endColor = valid ? new Color(.2f,1f,.68f,.78f) : new Color(1f,.22f,.13f,.8f);
            surveyLine.enabled = true;
        }

        void Place(VoxelWorld world, Vector3Int hit, Vector3Int at, bool firstClick)
        {
            if (PlaceHome(world, hit, at, firstClick)) return;   // building pieces and furniture (Home/HomeActions.cs)
            var type = gm.Inventory.SelectedBlock;
            if (HomeBlocks.IsHome(type)) return;
            if (type == BlockType.Air || type == BlockType.AutoTreeTap || type == BlockType.LiquidRubber || Crops.IsCrop(type)) return;   // the tap only goes on a rubber log (Use), crops only grow from seeds
            if (BlockInfo.IsPebble(world.GetBlock(hit.x, hit.y, hit.z)) || MeadowPlants.Is(world.GetBlock(hit.x, hit.y, hit.z)) && !MeadowPlants.Is(type)) at = hit;   // a pebble, tall grass or a flower gets replaced
            else if (type == BlockType.RoofSpike && world.GetBlock(hit.x, hit.y, hit.z) == BlockType.RoofSpike)
            {
                at = hit;                                                            // a spike on a spike: it grows at its tip
                while (at.y > 0 && world.GetBlock(at.x, at.y, at.z) == BlockType.RoofSpike) at.y--;
            }
            else if (at == hit) return;                                              // eye inside a block: nowhere sensible
            // A half on the same half makes the whole block again: aimed at its top, or at the open space over it.
            bool join = false;
            if (HalfBlocks.IsHalf(type))
            {
                if (at == hit + Vector3Int.up && world.GetBlock(hit.x, hit.y, hit.z) == type) at = hit;
                join = at.y >= 0 && world.GetBlock(at.x, at.y, at.z) == type;
            }
            if (at.y < 0 || at.y >= Chunk.H) return;
            var existing = world.GetBlock(at.x, at.y, at.z);
            if (MeadowPlants.Is(existing) && existing != type) existing = BlockType.Air;
            if (existing != BlockType.Air && existing != BlockType.Water && !BlockInfo.IsPebble(existing) && !join) return;
            if (join) type = HalfBlocks.FullOf(type);
            if (BlockInfo.IsSolid(type) && OverlapsPlayer(at, HalfBlocks.Fill(type))) return;
            if (type == BlockType.RoofSpike && !RoofSpikes.HoldsAt(world, at))
            {
                if (firstClick) Message("A stone spike hangs from a roof: aim at the underside of a block");
                return;
            }
            if (NeedsWholeFloor(type) && HalfBlocks.IsHalf(world.GetBlock(at.x, at.y - 1, at.z)))
            {
                if (firstClick) Message("It needs a whole block under it");   // it would hang over the half block
                return;
            }
            if (type == BlockType.Rocket)
            {
                if (!firstClick) return;
                string no = Rockets.CannotStand(world, at);
                if (no != null) { Message(no); return; }
                for (int y = 1; y < Rockets.Tall; y++) if (OverlapsPlayer(at + Vector3Int.up * y)) return;
                Rockets.Put(world, at);
                Sfx.Place(type, at + new Vector3(0.5f, 0.5f, 0.5f));
                if (!Dev) gm.Inventory.TakeSelected();
                cooldown = PlaceRepeat; SwingTimer = 0.25f;
                return;
            }
            if (BlockInfo.IsSapling(type))
            {
                var ground = world.GetBlock(at.x, at.y - 1, at.z);
                if (ground != BlockType.Grass && ground != BlockType.Dirt) return;
            }
            if (BlockInfo.IsLight(type) && !BlockInfo.IsSolid(world.GetBlock(at.x, at.y - 1, at.z))) return;
            // The beacon is placed like a torch, the pump on the ground: both need something solid below.
            if ((BlockInfo.IsBeacon(type) || type == BlockType.GroundPump) && !BlockInfo.IsSolid(world.GetBlock(at.x, at.y - 1, at.z))) return;
            if (BlockInfo.IsBeacon(type)) type = BlockType.BeaconLit;
            if (type == BlockType.Crank && world.GetBlock(at.x, at.y - 1, at.z) != BlockType.Grinder)
            {
                if (firstClick) Message("The crank goes on top of a grinder");
                return;
            }
            // Drag-placing across a pebble must not overwrite it or bypass the pickup check.
            if (BlockInfo.IsPebble(existing) && !Dev) return;
            Quarry survey = null;
            if (Quarry.IsController(type))
            {
                if (!firstClick) return;
                var forward = QuarryForward;
                int span = Quarry.SpanOf(type);
                if (existing != BlockType.Air || !Quarry.ValidSite(at,forward,span) || !Quarry.Loaded(world,at,forward,span))
                {
                    Message($"Quarry needs a clear, loaded {span} x {span} site");
                    return;
                }
                survey = Quarry.Survey(world,at,forward,type);
            }
            if (type == BlockType.WoodDoor)
            {
                // A door is two blocks tall: it needs room above and something to stand on.
                if (!firstClick || at.y + 1 >= Chunk.H) return;
                if (!BlockInfo.IsSolid(world.GetBlock(at.x, at.y - 1, at.z))) return;
                var above = world.GetBlock(at.x, at.y + 1, at.z);
                if (above != BlockType.Air && above != BlockType.Water) return;
                if (OverlapsPlayer(at + Vector3Int.up)) return;
                world.BeginBatch();
                try
                {
                    if (!world.SetBlock(at.x, at.y, at.z, BlockType.WoodDoor)) return;
                    world.SetBlock(at.x, at.y + 1, at.z, BlockType.WoodDoorTop);
                }
                finally { world.EndBatch(); }
                Sfx.Place(type, at + new Vector3(0.5f, 0.5f, 0.5f));
                if (!Dev) gm.Inventory.TakeSelected();
                cooldown = PlaceRepeat;
                SwingTimer = 0.25f;
                return;
            }
            // A roof piece rises away from you, the way you look.
            if (type == BlockType.WoodRoof) type = RoofFacing();
            // A machine's front turns toward the player placing it (Machines/Facing.cs); the batch holds the mesh until it is set.
            bool turned = Machines.IsEntityBlock(type) && Machines.Instance != null;
            if (turned) world.BeginBatch();
            try
            {
                if (!world.SetBlock(at.x, at.y, at.z, type)) return;
                if (turned) Machines.Instance.SetFacing(at, type == BlockType.ValvePipe || type == BlockType.ItemPump ?
                    Machines.PlaceFacing(type, at, hit, LookDir) :   // the way items flow (Machines/PipeKinds.cs)
                    Machines.TowardViewer(Quaternion.Euler(0, Yaw, 0) * Vector3.forward));
            }
            finally { if (turned) world.EndBatch(); }
            if (survey != null) Machines.Instance.Get(at).Quarry = survey;
            Sfx.Place(type, at + new Vector3(0.5f, 0.5f, 0.5f));
            if (!Dev) gm.Inventory.TakeSelected();
            cooldown = PlaceRepeat;
            SwingTimer = 0.25f;
        }

        static bool NeedsWholeFloor(BlockType type) =>
            BlockInfo.IsSmallBox(type) || BlockInfo.IsWoodPiece(type) || type == BlockType.Anvil || type == BlockType.GroundPump || Rockets.IsRocket(type);

        /// <summary>The roof piece that rises the way the player is looking (+z, +x, -z or -x).</summary>
        BlockType RoofFacing()
        {
            var f = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
            if (Mathf.Abs(f.x) > Mathf.Abs(f.z)) return f.x > 0 ? BlockType.WoodRoofEast : BlockType.WoodRoofWest;
            return f.z > 0 ? BlockType.WoodRoof : BlockType.WoodRoofSouth;
        }

        void CollectPebble(VoxelWorld world, Vector3Int p, BlockType type)
        {
            ResetBreak();
            var drops = new List<ItemStack>(1);
            Mining.Drops(type, p.x, p.y, p.z, drops);
            var drop = drops[0]; // Both pebble types yield one item.
            var inv = gm.Inventory;
            int max = ItemInfo.MaxStackOf(drop.id);
            for (int i = 0; i < inv.Slots.Length; i++)
            {
                if (i == Inventory.BookSlot) continue;
                var slot = inv.Slots[i];
                if (!slot.IsEmpty && (slot.id != drop.id || slot.count >= max)) continue;
                if (!world.SetBlock(p.x, p.y, p.z, BlockType.Air)) return;
                inv.Add(drop);
                Sfx.Pickup();
                SwingTimer = 0.25f;
                return;
            }
            Message("Inventory full");
        }

        /// <summary>Would a block here be inside a player (the host's own, or a joined friend)?</summary>
        bool OverlapsPlayer(Vector3Int b, float tall = 1f)
        {
            if (Overlaps(b, transform.position, tall)) return true;
            var server = NetServer.Instance;
            if (server != null)
                foreach (var p in server.Players)
                    if (Overlaps(b, p.Position, tall)) return true;
            return false;
        }

        static bool Overlaps(Vector3Int b, Vector3 p, float tall)
        {
            const float hw = 0.3f, height = 1.8f;
            return b.x < p.x + hw && b.x + 1 > p.x - hw &&
                   b.z < p.z + hw && b.z + 1 > p.z - hw &&
                   b.y < p.y + height && b.y + tall > p.y;
        }

        void OnDestroy()
        {
            if (surveyLine != null) { Destroy(surveyLine.sharedMaterial); Destroy(surveyLine.gameObject); }
            if (highlight != null) Destroy(highlight);
            foreach (var go in extraHighlights) if (go != null) Destroy(go);
        }
    }
}
