using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Pictures and frame times of the 3D blocks, for a visual check: Autonomia.exe -batchmode -shapeshot FOLDER [-shapepart machines|ores|wood|speed|check]
    /// (no window opens; only "check" works with -nographics: do the machines move when they should, and only then). Works in a throwaway world.
    /// </summary>
    public sealed class ShapeShot : MonoBehaviour
    {
        static string Arg(string name) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { if (Arg("-shapeshot") != null) new GameObject("Shape shot").AddComponent<ShapeShot>(); }

        GameManager gm; DayNightCycle day; string dir;
        Vector3 eye; float yaw, pitch; bool placed;
        int px, pz, top;

        void Put(int x, int y, int z, BlockType b) => gm.World.SetBlock(px + x, top + y, pz + z, b);
        BlockEntity Machine(int x, int y, int z, BlockType b, Vector3Int facing)
        {
            Put(x, y, z, b);
            var p = new Vector3Int(px + x, top + y, pz + z);
            Machines.Instance.SetFacing(p, facing);
            gm.World.MarkChanged(p.x, p.y, p.z);
            return Machines.Instance.Get(p);
        }

        void LateUpdate()
        {
            if (!placed) return;
            var cam = Camera.main.transform;
            cam.position = eye; cam.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        IEnumerator Start()
        {
            yield return null; yield return null;
            Application.runInBackground = true;
            AudioListener.volume = 0f;
            dir = Arg("-shapeshot"); Directory.CreateDirectory(dir);
            bool had = GameSettings.FancyLook, debug = GameSettings.ShowDebug;
            GameSettings.FancyLook = true; GameSettings.ShowDebug = false;
            QualitySettings.vSyncCount = 0;
            gm = GameManager.Instance;
            string part = Arg("-shapepart") ?? "all";
            var info = SaveSystem.Create("shapeshot-" + part, 12345);
            gm.OpenWorld(info);
            yield return new WaitForSeconds(1f);
            gm.SetDevMode(true);
            foreach (var s in FindObjectsByType<GoblinSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            day = FindAnyObjectByType<DayNightCycle>(); day.paused = true;
            FindAnyObjectByType<WeatherSystem>().Set(WeatherSystem.Kind.Clear);
            var me = gm.Player.transform.position;
            px = Mathf.FloorToInt(me.x) + 4; pz = Mathf.FloorToInt(me.z) + 4;
            NatureGround.TopSurface(gm.World, px, pz, out _, out top);
            if (part == "all" || part == "machines") yield return Yard();
            if (part == "all" || part == "titanium") yield return TitaniumYard();
            if (part == "all" || part == "ores") yield return Ores();
            if (part == "all" || part == "wood") yield return Wood();
            if (part == "speed") yield return Speed();
            if (part == "check") yield return Moving();
            MachineMotion.Pretend = false;
            GameSettings.FancyLook = had; GameSettings.ShowDebug = debug; GameSettings.Save();
            gm.ExitToTitle(); SaveSystem.Delete(info);
            Debug.Log("[ShapeShot] FINISHED");
            Application.Quit(failed ? 1 : 0);
        }

        void Clear(int w, int d, int h, BlockType floor)
        {
            gm.World.BeginBatch();
            for (int x = -2; x < w; x++)
                for (int z = -2; z < d; z++)
                {
                    for (int y = 0; y < h; y++) Put(x, y, z, BlockType.Air);
                    Put(x, -1, z, floor); Put(x, -2, z, BlockType.Dirt);
                }
            gm.World.EndBatch();
        }

        static ItemStack Some(ItemId id, int n) => ItemStack.Of(id, n);

        void Fill(BlockEntity e)
        {
            switch (e.Type)
            {
                case BlockType.Generator: e.Slots[0] = Some(ItemId.Coal, 64); break;
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: e.Slots[0] = Some(ItemId.Gasoline, 16); break;
                case BlockType.UraniumReactor: e.Slots[0] = Some(ItemId.UraniumRod, 4); break;
                case BlockType.ClayKiln: e.Slots[0] = Some(ItemId.CopperOreChunk, 64); e.Slots[1] = Some(ItemId.Coal, 64); break;
                case BlockType.ElectricFurnace: case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: e.Slots[0] = Some(ItemId.CopperOreChunk, 64); break;
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher: e.Slots[0] = Some(ItemId.IronIngot, 64); break;
                case BlockType.Macerator: case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator: e.Slots[0] = Some(ItemId.CopperOreChunk, 64); break;
                case BlockType.BatteryBox: case BlockType.IndustrialBatteryBox: case BlockType.AdvancedIndustrialBatteryBox: e.Energy = 0.7f * Machines.CapacityWh(e.Type); break;
            }
        }

        static readonly BlockType[][] Rows =
        {
            new[] { BlockType.Generator, BlockType.ElectricFurnace, BlockType.IndustrialElectricFurnace, BlockType.IngotSmasher, BlockType.GasolineGenerator, BlockType.Macerator, BlockType.IndustrialMacerator, BlockType.BatteryBox },
            new[] { BlockType.ClayKiln, BlockType.Grinder, BlockType.BlastFurnace, BlockType.CraftingTable, BlockType.LargeCraftingTable, BlockType.AutoCraftingTable, BlockType.SolarPanel, BlockType.IndustrialBatteryBox },
            new[] { BlockType.Refinery, BlockType.RubberExtractor, BlockType.GroundPump, BlockType.FluidPump, BlockType.ItemPump, BlockType.GridMonitor, BlockType.AutoFarm, BlockType.ChunkTotem },
        };

        IEnumerator Yard()
        {
            Clear(20, 16, 10, BlockType.Stone);
            MachineMotion.Pretend = true;
            gm.World.BeginBatch();
            var all = new List<BlockEntity>();
            for (int r = 0; r < 3; r++)
                for (int i = 0; i < 8; i++) { var e = Machine(i, r, 6 + r, Rows[r][i], Vector3Int.back); if (e != null) { Fill(e); all.Add(e); } }
            for (int r = 1; r < 3; r++) for (int i = 0; i < 8; i++) for (int y = 0; y < r; y++) Put(i, y, 6 + r, BlockType.Stone);
            // One with pipes and a cable on it, and one seen from the side.
            var side = Machine(11, 0, 6, BlockType.ElectricFurnace, Vector3Int.left); Fill(side);
            Fill(Machine(11, 0, 7, BlockType.Generator, Vector3Int.left));
            Put(10, 0, 6, BlockType.Air); Put(12, 0, 6, BlockType.TransportPipe); Put(13, 0, 6, BlockType.TransportPipe); Put(11, 1, 6, BlockType.InsulatedCopperWire); Put(11, 1, 7, BlockType.InsulatedCopperWire);
            Machine(14, 0, 6, BlockType.IngotSmasher, Vector3Int.zero); Put(14, 1, 6, BlockType.TransportPipe);
            // The ones the three rows leave out.
            BlockType[] more = { BlockType.Quarry, BlockType.AdvancedQuarry, BlockType.IndustrialAutoFarm, BlockType.AdvancedAutoFarm, BlockType.AdvancedIndustrialBatteryBox, BlockType.IndustrialSolarPanel, BlockType.Windmill, BlockType.ChargingTable, BlockType.IndustrialChargingTable, BlockType.AdvancedChargingTable };
            for (int i = 0; i < 10; i++) { var e = Machine(12 + i % 5, i / 5, 10 + i / 5, more[i], Vector3Int.back); if (e != null) Fill(e); if (i < 5) Put(12 + i, 0, 11, BlockType.Stone); }
            gm.World.EndBatch();
            var c = new Vector3(px, top, pz);
            yield return Shot("machines-all", c + new Vector3(4f, 3.6f, 0.2f), 0, 18, 0.42f, 4f);
            yield return Shot("machines-1", c + new Vector3(1.6f, 1.5f, 3.9f), 0, 22, 0.42f, 1.5f);
            yield return Shot("machines-2", c + new Vector3(5.6f, 1.5f, 3.9f), 0, 22, 0.42f, 0.5f);
            for (int i = 0; i < 6; i++) yield return Shot("move-" + i, c + new Vector3(2.5f, 0.9f, 4.4f), 0, 12, 0.42f, 0.21f);
            yield return Shot("machines-3", c + new Vector3(2f, 2.7f, 4.9f), 0, 24, 0.42f, 0.5f);
            yield return Shot("machines-4", c + new Vector3(6f, 2.7f, 4.9f), 0, 24, 0.42f, 0.5f);
            yield return Shot("machines-5", c + new Vector3(2f, 3.7f, 5.9f), 0, 24, 0.42f, 0.5f);
            yield return Shot("machines-6", c + new Vector3(6f, 3.7f, 5.9f), 0, 24, 0.42f, 0.5f);
            yield return Shot("machines-side", c + new Vector3(9.2f, 1.9f, 4.4f), 48, 24, 0.42f, 0.5f);
            yield return Shot("machines-pipe", c + new Vector3(13.4f, 1.9f, 4.3f), -40, 26, 0.42f, 0.5f);
            yield return Shot("machines-more", c + new Vector3(14.5f, 2.6f, 7.4f), 0, 22, 0.42f, 0.5f);
            yield return Shot("machines-top", c + new Vector3(3.5f, 4.0f, 4.0f), 0, 58, 0.42f, 0.5f);
            yield return Shot("machines-night", c + new Vector3(4f, 2.4f, 2.0f), 0, 12, 0.98f, 1f);
            GameSettings.FancyLook = false;
            yield return Shot("machines-plain", c + new Vector3(1.6f, 1.5f, 3.9f), 0, 22, 0.42f, 1f);
            GameSettings.FancyLook = true;
            foreach (var e in all) if (e.Slots != null) for (int i = 0; i < e.Slots.Length; i++) e.Slots[i] = default;
            foreach (var e in all) { e.Fuel = 0f; e.Energy = 0f; }
            MachineMotion.Pretend = false;
            yield return Shot("machines-off", c + new Vector3(2.5f, 1.3f, 3.9f), 0, 20, 0.42f, 5f);
        }

        /// <summary>The tier 3 machines (Tier3/Titanium.cs) at work, and their ores in hard stone.</summary>
        IEnumerator TitaniumYard()
        {
            MachineMotion.Pretend = true;
            Clear(20, 16, 10, BlockType.Stone);
            BlockType[] row = { BlockType.TitaniumFurnace, BlockType.TitaniumMacerator, BlockType.TitaniumSmasher, BlockType.TitaniumGenerator, BlockType.TitaniumBatteryBox,
                                BlockType.TitaniumRefinery, BlockType.TitaniumExtractor, BlockType.TitaniumSolarPanel, BlockType.TitaniumChargingTable, BlockType.TitaniumCrate };
            gm.World.BeginBatch();
            for (int i = 0; i < 10; i++) { var e = Machine(i % 5, i / 5, 6 + i / 5, row[i], Vector3Int.back); if (e != null) { Fill(e); if (Machines.IsBattery(e.Type)) e.Energy = 5000f; } }
            for (int i = 0; i < 5; i++) Put(i, 0, 7, BlockType.Stone);
            var reactor = Machine(5, 0, 6, BlockType.UraniumReactor, Vector3Int.back); if (reactor != null) Fill(reactor);
            for (int i = 0; i < 3; i++) { Put(7, 0, 5 + i, i == 1 ? BlockType.TitaniumBatteryBox : BlockType.TitaniumCable); Put(8, 0, 5 + i, BlockType.GoldCable); }
            for (int x = 10; x < 16; x++) for (int y = 0; y < 4; y++) Put(x, y, 7, y == 1 && (x == 11 || x == 12) || y == 2 && x == 11 ? BlockType.TitaniumOre : y == 1 && x == 14 || y == 2 && (x == 14 || x == 13) ? BlockType.DiamondOre : y == 0 && (x == 12 || x == 13) || y == 1 && x == 13 ? BlockType.UraniumOre : BlockType.HardStone);
            gm.World.EndBatch();
            var c = new Vector3(px, top, pz);
            yield return Shot("titanium-front", c + new Vector3(2.5f, 1.7f, 2.6f), 0, 14, 0.42f, 3f);
            yield return Shot("titanium-1", c + new Vector3(1.1f, 1.3f, 4.4f), 0, 24, 0.42f, 0.5f);
            yield return Shot("titanium-2", c + new Vector3(3.6f, 1.3f, 4.4f), 0, 24, 0.42f, 0.5f);
            yield return Shot("titanium-3", c + new Vector3(1.4f, 2.5f, 5.2f), 0, 26, 0.42f, 0.5f);
            yield return Shot("titanium-4", c + new Vector3(3.6f, 2.5f, 5.2f), 0, 26, 0.42f, 0.5f);
            yield return Shot("titanium-side", c + new Vector3(-1.4f, 2.4f, 4.4f), 38, 26, 0.42f, 0.5f);
            yield return Shot("titanium-cable", c + new Vector3(8f, 1.7f, 3.2f), 0, 24, 0.42f, 0.5f);
            yield return Shot("titanium-ore", c + new Vector3(13f, 1.7f, 3.4f), 0, 2, 0.42f, 0.5f);
            yield return Shot("titanium-night", c + new Vector3(2.5f, 1.7f, 2.6f), 0, 14, 0.98f, 1f);
        }

        bool failed;
        void Check(bool ok, string what) { failed |= !ok; Debug.Log((ok ? "[ShapeShot] PASS " : "[ShapeShot] FAIL ") + what); }

        /// <summary>The moving parts: at work, out of work, built over, broken, too far away, and too many.</summary>
        IEnumerator Moving()
        {
            Clear(20, 16, 10, BlockType.Stone);
            BlockType[] kinds = { BlockType.Generator, BlockType.ElectricFurnace, BlockType.IndustrialElectricFurnace, BlockType.IngotSmasher, BlockType.GasolineGenerator };
            var all = new List<BlockEntity>();
            gm.World.BeginBatch();
            for (int i = 0; i < kinds.Length; i++) all.Add(Machine(i, 0, 6, kinds[i], Vector3Int.back));
            all.Add(Machine(5, 0, 6, BlockType.Macerator, Vector3Int.back)); all.Add(Machine(6, 0, 6, BlockType.IndustrialMacerator, Vector3Int.back));
            all.Add(Machine(8, 0, 6, BlockType.ClayKiln, Vector3Int.back));
            var alone = Machine(12, 0, 6, BlockType.ElectricFurnace, Vector3Int.back);   // no power here
            Machine(14, 0, 6, BlockType.Grinder, Vector3Int.back);
            gm.World.EndBatch();
            gm.Player.Teleport(new Vector3(px + 4f, top, pz + 2f));
            yield return new WaitForSeconds(1f);
            Debug.Log($"[ShapeShot] finding lumps and bark took {BlockRelief.Spent:0} ms at the start, fingerprint {BlockRelief.Fingerprint()}");
            Check(MachineMotion.Count == 9, "the nine moving machines have their parts, the grinder has none: " + MachineMotion.Count);
            foreach (var e in all) Check(MachineMotion.WarmthAt(e.Pos) == 0f && !MachineMotion.GlowsAt(e.Pos), e.Type + " rests while it is empty");
            foreach (var e in all) Fill(e);
            Fill(alone);
            yield return new WaitForSeconds(4f);
            foreach (var e in all) Check(Machines.Works(e) && MachineMotion.WarmthAt(e.Pos) == 1f, e.Type + " moves while it works");
            Check(!Machines.Works(alone) && MachineMotion.WarmthAt(alone.Pos) == 0f, "a furnace without power stays still, also when it is full");
            foreach (var e in all) { for (int i = 0; i < e.Slots.Length; i++) e.Slots[i] = default; e.Fuel = 0f; }
            yield return new WaitForSeconds(4f);
            foreach (var e in all) Check(MachineMotion.WarmthAt(e.Pos) == 0f && !MachineMotion.GlowsAt(e.Pos), e.Type + " goes out when its work is gone");
            Put(1, 0, 6, BlockType.Air);
            yield return null;
            Check(MachineMotion.WarmthAt(all[1].Pos) == -1f && MachineMotion.Count == 8, "a broken furnace takes its parts along");
            gm.Player.Teleport(new Vector3(px + 4f, top + 60f, pz + 2f));
            yield return new WaitForSeconds(0.5f);
            Check(MachineMotion.Count == 0, "no parts for machines far away: " + MachineMotion.Count);
            var box = Machine(10, 0, 6, BlockType.BatteryBox, Vector3Int.back);
            Check(Machines.ChargeOf(box) == 0, "an empty battery box shows no light");
            box.Energy = Machines.CapacityWh(box.Type) * 0.02f; Check(Machines.ChargeOf(box) == 1, "nearly empty shows one");
            box.Energy = Machines.CapacityWh(box.Type) * 0.5f; int half = Machines.ChargeOf(box); Check(half == 4, "half full shows four: " + half);
            box.Energy *= 1.01f; Check(Machines.ChargeOf(box) == 4, "a little more does not make it flicker");
            box.Energy = Machines.CapacityWh(box.Type); Check(Machines.ChargeOf(box) == Machines.ChargeLights, "full shows all");
            box.Energy = 0f; Check(Machines.ChargeOf(box) == 0, "and empty again none");
            gm.World.BeginBatch();
            for (int x = 0; x < 18; x++) for (int y = 0; y < 4; y++) Machine(x, y, 8, BlockType.Generator, Vector3Int.back);
            gm.World.EndBatch();
            gm.Player.Teleport(new Vector3(px + 4f, top, pz + 2f));
            yield return new WaitForSeconds(1f);
            Check(MachineMotion.Count == 40, "never more than 40 at once: " + MachineMotion.Count);
        }

        IEnumerator Ores()
        {
            BlockType[] rocks = { BlockType.SoftStone, BlockType.Stone, BlockType.Stone };
            BlockType[][] ores =
            {
                new[] { BlockType.CoalOre, BlockType.IronOre, BlockType.CopperOre, BlockType.TinOre, BlockType.RubyOre, BlockType.RichIronOre },
                new[] { BlockType.CoalOreT2, BlockType.IronOreT2, BlockType.CopperOreT2, BlockType.TinOreT2, BlockType.BauxiteOre, BlockType.Voltite },
                new[] { BlockType.GoldOre, BlockType.NickelOre, BlockType.ZincOre, BlockType.UraniumOre, BlockType.SapphireOre, BlockType.RichGoldOre },
            };
            int ground = top;
            for (int r = 0; r < 3; r++)
            {
                top = r == 0 ? ground - 20 : ground - 120 - (r - 1) * 180;
                gm.World.BeginBatch();
                for (int x = -2; x < 15; x++) for (int z = -2; z < 9; z++) for (int y = -2; y < 7; y++) Put(x, y, z, x > 0 && x < 13 && z > 0 && z < 6 && y >= 0 && y < 4 ? BlockType.Air : rocks[r]);
                for (int i = 0; i < 6; i++) { Put(1 + i * 2, 1, 6, ores[r][i]); Put(1 + i * 2, 2, 6, ores[r][i]); Put(1 + i * 2, 0, 5, ores[r][i]); }
                Put(4, 0, 3, BlockType.Torch); Put(10, 0, 3, BlockType.Lantern);
                gm.World.EndBatch();
                yield return Shot("ores-" + (r + 1) + "a", new Vector3(px + 3.6f, top + 1.9f, pz + 2.4f), 0, 14, 0.42f, 2f);
                yield return Shot("ores-" + (r + 1) + "b", new Vector3(px + 9.6f, top + 1.9f, pz + 2.4f), 0, 14, 0.42f, 0.5f);
                if (r == 0) yield return Shot("ores-close", new Vector3(px + 4.4f, top + 1.9f, pz + 4.2f), -25, 12, 0.42f, 0.5f);
            }
            top = ground;
        }

        IEnumerator Wood()
        {
            Clear(14, 12, 10, BlockType.Grass);
            gm.World.BeginBatch();
            for (int i = 0; i < 4; i++) { Put(1, i, 6, BlockType.Log); Put(4, i, 6, BlockType.RubberLog); Put(-1, i, 5, BlockType.PineLog); }
            Put(6, 0, 5, BlockType.Log); Put(6, 0, 6, BlockType.CraftingTable); Put(7, 0, 5, BlockType.CraftingTable); Put(9, 0, 5, BlockType.LargeCraftingTable); Put(10, 0, 5, BlockType.AutoCraftingTable);
            Put(3, 0, 4, BlockType.Torch); Put(5, 0, 4, BlockType.Lantern); Put(8, 0, 4, BlockType.Torch); Put(11, 0, 4, BlockType.Lantern);
            gm.World.EndBatch();
            var c = new Vector3(px, top, pz);
            yield return Shot("wood-1", c + new Vector3(3.4f, 1.8f, 2.4f), -4, 12, 0.42f, 2f);
            yield return Shot("wood-2", c + new Vector3(8.5f, 1.8f, 2.4f), 0, 24, 0.42f, 0.5f);
            yield return Shot("wood-close", c + new Vector3(1.9f, 1.8f, 4.4f), -12, 6, 0.42f, 0.5f);
            yield return Shot("lights-close", c + new Vector3(4.1f, 0.95f, 2.9f), 0, 18, 0.42f, 0.5f);
            yield return Shot("wood-night", c + new Vector3(6f, 2.2f, 0.6f), 0, 14, 0.98f, 1f);
        }

        /// <summary>How long a picture takes to draw in three heavy places, with the 3D details and without them, in turns: whatever else the PC does hits both alike.</summary>
        IEnumerator Speed()
        {
            Clear(24, 24, 10, BlockType.Stone);
            var c = new Vector3(px, top, pz);
            // Far into a wood: the trees nearest to the start.
            Vector3 wood = c; int best = 0;
            for (int r = 40; r < 400; r += 24)
                for (int a = 0; a < 360; a += 30)
                {
                    int x = px + (int)(Mathf.Cos(a * Mathf.Deg2Rad) * r), z = pz + (int)(Mathf.Sin(a * Mathf.Deg2Rad) * r), logs = 0;
                    if (!NatureGround.TopSurface(gm.World, x, z, out _, out int y)) continue;
                    for (int dx = -14; dx <= 14; dx++) for (int dz = -14; dz <= 14; dz++) if (BlockInfo.IsLog(gm.World.GetBlock(x + dx, y + 2, z + dz))) logs++;
                    if (logs > best) { best = logs; wood = new Vector3(x + 0.5f, y + 2.7f, z + 0.5f); }
                    if (best > 24) { r = 999; break; }
                    if (a % 90 == 0) yield return null;
                }
            Debug.Log("[ShapeShot] logs round the wood spot: " + best);
            yield return Time_("wood", wood, 40, 4);
            // A factory: 100 machines at work.
            gm.World.BeginBatch();
            BlockType[] kinds = { BlockType.Generator, BlockType.ElectricFurnace, BlockType.IndustrialElectricFurnace, BlockType.IngotSmasher, BlockType.Macerator, BlockType.GasolineGenerator, BlockType.AutoFarm, BlockType.BatteryBox, BlockType.RubberExtractor, BlockType.Refinery };
            for (int x = 0; x < 20; x++) for (int r = 0; r < 5; r++) Fill(Machine(x, r, 8 + r, kinds[(x + r) % kinds.Length], Vector3Int.back));
            gm.World.EndBatch();
            MachineMotion.Pretend = true;
            yield return Time_("factory", c + new Vector3(10f, 4f, 0f), 0, 8);
            MachineMotion.Pretend = false;
            // An ore-rich cave: a hall of rock with every third block ore.
            int ground = top; top -= 60;
            gm.World.BeginBatch();
            for (int x = -2; x < 24; x++) for (int z = -2; z < 24; z++) for (int y = -2; y < 9; y++)
                Put(x, y, z, x > 0 && x < 22 && z > 0 && z < 22 && y >= 0 && y < 6 ? BlockType.Air : (x * 7 + y * 3 + z * 5) % 6 == 0 ? BlockType.IronOre : (x + y * 2 + z * 3) % 6 == 0 ? BlockType.CopperOre : BlockType.SoftStone);
            for (int i = 0; i < 4; i++) Put(4 + i * 4, 0, 10, BlockType.Torch);
            gm.World.EndBatch();
            yield return Time_("cave", new Vector3(px + 11f, top + 2.5f, pz + 2f), 0, 4);
            top = ground;
        }

        IEnumerator Time_(string name, Vector3 at, float y, float p)
        {
            yield return Shot("speed-" + name, at, y, p, 0.42f, 10f);
            // Both versions of every chunk, and what it costs to make them.
            var world = gm.World; var both = new List<(MeshFilter mf, Mesh now, Mesh flat)>();
            double makeNow = 0, makeFlat = 0; long cornersNow = 0, cornersFlat = 0;
            foreach (var c in new List<Chunk>(world.Built))
            {
                for (int i = 0; i < c.Sections.Length; i++)
                {
                    var section = c.Sections[i];
                    if (section?.Mesh == null) continue;
                    bool first = both.Count % 2 == 0;
                    Mesh flat = null;
                    for (int k = 0; k < 2; k++)
                    {
                        bool plain = first == (k == 0);
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        var made = ChunkMesher.Make(c, world, i * Chunk.SectionHeight, (i + 1) * Chunk.SectionHeight, plain);
                        var m = new Mesh();
                        if (made != null) { ChunkMesher.Fill(m, made, false); ChunkMesher.GiveBack(made); }
                        double ms = watch.Elapsed.TotalMilliseconds;
                        if (plain) { flat = m; makeFlat += ms; } else { makeNow += ms; Destroy(m); }
                    }
                    cornersNow += section.Mesh.vertexCount; cornersFlat += flat.vertexCount;
                    both.Add((section.Object.GetComponent<MeshFilter>(), section.Mesh, flat));
                }
                yield return null;
            }
            var bark = new List<GameObject>(); long barkCorners = 0;
            foreach (var c in world.Built) if (c.Bark != null) { bark.Add(c.Bark); barkCorners += c.Bark.GetComponent<MeshFilter>().sharedMesh.vertexCount; }
            var motion = FindAnyObjectByType<MachineMotion>();
            var parts = new List<Renderer>();
            if (motion != null) foreach (var r in motion.GetComponentsInChildren<Renderer>()) if (r.enabled) parts.Add(r);

            var cam = Camera.main;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var was = cam.targetTexture; var active = RenderTexture.active;
            // 0 all flat, 1 blocks 3D, 2 and the bark, 3 and the moving parts (the game as it is).
            var times = new[] { new List<double>(), new List<double>(), new List<double>(), new List<double>() };
            for (int i = 0; i < 90; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    int v = (k + i) % 4;
                    foreach (var (mf, now, flat) in both) if (mf != null) mf.sharedMesh = v == 0 ? flat : now;
                    foreach (var b in bark) if (b != null) b.SetActive(v >= 2);
                    foreach (var r in parts) if (r != null) r.enabled = v == 3;
                    for (int n = 0; n < 2; n++)   // the first one only warms up
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
                        RenderTexture.active = rt; one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = active;   // waits until the card is done
                        if (n == 1) times[v].Add(watch.Elapsed.TotalMilliseconds);
                    }
                }
                if (i % 5 == 4) yield return null;
            }
            foreach (var (_, _, flat) in both) Destroy(flat);
            string line = $"[ShapeShot] {name}: ";
            string[] names = { "flat", "3D blocks", "+ bark", "+ moving parts" };
            for (int v = 0; v < 4; v++) { times[v].Sort(); line += $"{names[v]} {times[v][times[v].Count / 2]:0.00} (best tenth {times[v][times[v].Count / 10]:0.00}) ms; "; }
            line += $"corners {cornersFlat / 1000}k -> {cornersNow / 1000}k, bark {barkCorners / 1000}k, parts {parts.Count}; making a chunk {makeFlat / both.Count:0.00} -> {makeNow / both.Count:0.00} ms ({both.Count} chunks)";
            Debug.Log(line); File.AppendAllText(Path.Combine(dir, "times.txt"), line + "\n");
            rt.Release(); Destroy(rt); Destroy(one);
        }

        IEnumerator Shot(string name, Vector3 where, float y, float p, float time, float wait)
        {
            eye = where; yaw = y; pitch = p; placed = true; day.timeOfDay = time;
            gm.Player.Teleport(where - Vector3.up * 1.6f);
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var was = cam.targetTexture; var active = RenderTexture.active;
            for (float t = 0f; t < wait; t += Time.deltaTime)   // looking all the while: without a window nothing counts as seen otherwise
            {
                yield return null;
                LateUpdate(); cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            }
            LateUpdate();
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            RenderTexture.active = rt;
            var pic = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            pic.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); pic.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), pic.EncodeToPNG());
            Destroy(pic); rt.Release(); Destroy(rt);
        }
    }
}
