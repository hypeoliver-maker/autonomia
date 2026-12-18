using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A crashed ship on the surface: a scorched crater with a broken hull of dark plating (hard stone),
    /// glass cockpit windows, solar-panel wings, battery modules and spilled cable. The cargo crate always
    /// holds a Quantum circuit (only found here; it is for later recipes) plus high-tech salvage.
    /// The engines still burn in some wrecks. Rare. No goblins.
    ///
    /// Four layouts (Variant):
    ///   0 Belly landing   one long hull in a crater, a breach in its side
    ///   1 Broken in two   front and back halves with a gap of debris between them
    ///   2 Nose dive       the hull rammed nose-first into a deeper crater, open at the back
    ///   3 Scattered wreck a small escape pod plus wings, plating and a burning engine strewn around
    /// Footprint 17 x 11. GroundY is the blueprint y at the surface; the crater goes below it.
    /// </summary>
    public static class ShipCrash
    {
        public const int Variants = 4;
        const int W = 17, D = 11, Cz = 5;
        static readonly string[] Names = { "Belly landing", "Broken in two", "Nose dive", "Scattered wreck" };
        const BlockType Plate = BlockType.HardStone;

        public static StructureBlueprint Generate(int seed) => Generate(seed, (int)((uint)seed % Variants));

        public static StructureBlueprint Generate(int seed, int variant)
        {
            variant = ((variant % Variants) + Variants) % Variants;
            var b = new StructureBlueprint
            {
                Kind = StructureKind.ShipCrash,
                Layer = StructureLayer.Surface,
                Name = "Ship crash",
                Seed = seed,
                Variant = variant,
                VariantName = Names[variant],
                ChunksPerStructure = DungeonSettings.ChunksPer(StructureKind.ShipCrash),
                PlacementNote = "Surface structure; blueprint y GroundY sits at ground level, the crater is dug below it.",
            };
            var rng = new System.Random(unchecked(seed * 6007 + 31));
            switch (variant)
            {
                case 0: BellyLanding(b, rng); break;
                case 1: BrokenInTwo(b, rng); break;
                case 2: NoseDive(b, rng); break;
                default: Scattered(b, rng); break;
            }
            return b.Finish();
        }

        // ---- layouts -------------------------------------------------------------------------------

        static void BellyLanding(StructureBlueprint b, System.Random rng)
        {
            var bowl = new Bowl(3, 8f, 5f, 8f, 4.8f, 3);
            b.GroundY = bowl.G;
            Crater(b, bowl);
            Hull(b, 2, 14, 2, 0f, true, true);
            Breach(b, 10, 11, 2);
            Wing(b, 5, 8, 2, -1, false);
            Wing(b, 5, 8, 2, +1, false);
            Engine(b, bowl, 2, 2, true);
            Modules(b, 4, 6, 2);
            Cargo(b, rng, 12, 1, Cz + 1, true);
            Cables(b, bowl, new[] { 9, 12, 13 }, Cz - 3);
        }

        static void BrokenInTwo(StructureBlueprint b, System.Random rng)
        {
            var bowl = new Bowl(3, 8f, 5f, 8.2f, 4.8f, 3);
            b.GroundY = bowl.G;
            Crater(b, bowl);
            Hull(b, 1, 6, 2, 0f, true, false);       // back half, torn open at the front
            Hull(b, 10, 15, 2, 0f, false, true);     // front half with the cockpit, torn open at the back
            Engine(b, bowl, 1, 2, true);
            Wing(b, 3, 5, 2, +1, true);
            Modules(b, 3, 4, 2);
            Cargo(b, rng, 13, 1, Cz + 1, true);
            Cargo(b, rng, 3, 1, Cz - 1, false);
            // Debris in the gap.
            foreach (var (x, z) in new[] { (7, 3), (8, 6), (9, 4), (8, 8) })
                b.Set(x, bowl.Bottom(x, z) + 1, z, Plate);
            Cables(b, bowl, new[] { 7, 9 }, Cz);
        }

        static void NoseDive(StructureBlueprint b, System.Random rng)
        {
            var bowl = new Bowl(4, 10f, 5f, 7.5f, 4.8f, 4);
            int g = bowl.G;
            b.GroundY = g;
            Crater(b, bowl);
            // The hull slopes down to the front: centre 5 at the back (x 2), 2 at the nose (x 14).
            Hull(b, 2, 14, 5, -0.25f, false, true);
            Wing(b, 4, 6, 5, -1, true);
            Modules(b, 5, 7, 4);
            Cargo(b, rng, 12, CentreY(5, -0.25f, 2, 12) - 1, Cz + 1, true);
            // The way in: the open back end, reached over a heap of plating.
            b.Set(1, g, Cz, Plate);
            b.Box(1, g + 1, Cz - 1, 1, g + 3, Cz + 1, BlockType.Air);
            b.Set(0, g + 1, 1, BlockType.Fire);
        }

        static void Scattered(StructureBlueprint b, System.Random rng)
        {
            var bowl = new Bowl(3, 5f, 5f, 5f, 4.2f, 3);
            int g = bowl.G;
            b.GroundY = g;
            Crater(b, bowl);
            Hull(b, 2, 8, 2, 0f, true, true);         // the escape pod
            Breach(b, 5, 5, 2);
            Modules(b, 3, 4, 2);
            Cargo(b, rng, 6, 1, Cz + 1, true);
            // A second, smaller crater with the burning engine.
            var pit = new Bowl(3, 13.5f, 6f, 3.2f, 3.2f, 2);
            Crater(b, pit);
            int ey = pit.Bottom(13, 6) + 1;
            b.Box(13, ey, 5, 14, ey + 1, 6, BlockType.Generator);
            b.Set(12, pit.Bottom(12, 7) + 1, 7, BlockType.Fire);
            // Wing pieces and plating strewn over the grass.
            foreach (var (x, z) in new[] { (10, 1), (11, 1), (12, 2), (15, 9), (16, 9) })
                b.Set(x, g + 1, z, BlockType.SolarPanel);
            foreach (var (x, z) in new[] { (11, 9), (9, 2), (16, 3) })
                b.Set(x, g + 1, z, Plate);
            b.Set(10, g + 1, 9, BlockType.InsulatedCopperWire);
            b.Set(9, g + 1, 9, BlockType.InsulatedCopperWire);
        }

        // ---- parts -----------------------------------------------------------------------------------

        /// <summary>A crater: ground level G, centre (Cx, Cz), radii, and depth in the middle.</summary>
        readonly struct Bowl
        {
            public readonly int G, Depth;
            public readonly float Cx, Cz, Rx, Rz;
            public Bowl(int g, float cx, float cz, float rx, float rz, int depth) { G = g; Cx = cx; Cz = cz; Rx = rx; Rz = rz; Depth = depth; }
            public float R2(int x, int z) { float dx = (x - Cx) / Rx, dz = (z - Cz) / Rz; return dx * dx + dz * dz; }
            /// <summary>The crater floor's y at (x, z): deepest in the middle, ground level at the edge and outside.</summary>
            public int Bottom(int x, int z) { float r2 = R2(x, z); return r2 > 1f ? G : G - Mathf.RoundToInt(Depth * (1f - r2)); }
        }

        /// <summary>A bowl of scorched dirt with air above it, and a ring of thrown-up dirt around the edge.</summary>
        static void Crater(StructureBlueprint b, Bowl bowl)
        {
            int g = bowl.G;
            for (int z = 0; z < D; z++)
                for (int x = 0; x < W; x++)
                {
                    float r2 = bowl.R2(x, z);
                    if (r2 <= 1f)
                    {
                        int bottom = bowl.Bottom(x, z);
                        if (b.Has(x, bottom, z) && b.TryGet(new Vector3Int(x, bottom, z), out var was) && was == BlockType.Air) continue;
                        b.Set(x, bottom, z, BlockType.Dirt);
                        b.Box(x, bottom + 1, z, x, g + 4, z, BlockType.Air);
                    }
                    else if (r2 <= 1.4f && !b.Has(x, g + 1, z))
                    {
                        b.Set(x, g + 1, z, BlockType.Dirt);
                        b.Box(x, g + 2, z, x, g + 4, z, BlockType.Air);
                    }
                }
        }

        static int CentreY(int baseY, float tilt, int x0, int x) => baseY + Mathf.RoundToInt(tilt * (x - x0));

        /// <summary>
        /// The hull from x0 to x1 along x: a rounded 5 x 5 tube of plating (3 x 3 inside) with its centre at
        /// height baseY (sloping by 'tilt' per block). End caps are optional (a torn-open end has none).
        /// The last three blocks at the nose get glass windows on top.
        /// </summary>
        static void Hull(StructureBlueprint b, int x0, int x1, int baseY, float tilt, bool capBack, bool capFront)
        {
            for (int x = x0; x <= x1; x++)
            {
                int cy = CentreY(baseY, tilt, x0, x);
                bool cap = x == x0 && capBack || x == x1 && capFront;
                bool nose = capFront && x >= x1 - 2;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        if (!Inside(dz, dy)) continue;
                        bool shell = cap || !Inside(dz + 1, dy) || !Inside(dz - 1, dy) || !Inside(dz, dy + 1) || !Inside(dz, dy - 1);
                        var t = shell ? (nose && dy >= 1 ? BlockType.Glass : Plate) : BlockType.Air;
                        b.Set(x, cy + dy, Cz + dz, t);
                    }
            }
        }

        static bool Inside(int dz, int dy) => (dz / 2.5f) * (dz / 2.5f) + (dy / 2.5f) * (dy / 2.5f) <= 1f;

        /// <summary>A hole torn in the hull's south side (z = Cz - 2) from x0 to x1, two blocks high.</summary>
        static void Breach(StructureBlueprint b, int x0, int x1, int cy)
        {
            b.Box(x0, cy - 1, Cz - 2, x1, cy, Cz - 2, BlockType.Air);
            b.Box(x0, cy - 1, Cz - 1, x1, cy, Cz - 1, BlockType.Air);
        }

        /// <summary>A solar-panel wing sticking out on one side (side -1 = south, +1 = north); a broken one droops.</summary>
        static void Wing(StructureBlueprint b, int x0, int x1, int cy, int side, bool broken)
        {
            for (int x = x0; x <= x1; x++)
            {
                b.Set(x, cy, Cz + side * 3, BlockType.SolarPanel);
                if (!broken || x != x1) b.Set(x, broken ? cy - 1 : cy, Cz + side * 4, BlockType.SolarPanel);
            }
        }

        /// <summary>The engine: generator blocks filling the back cap, with fire behind it if it still burns.</summary>
        static void Engine(StructureBlueprint b, Bowl bowl, int x, int cy, bool burning)
        {
            b.Box(x, cy - 1, Cz - 1, x, cy + 1, Cz + 1, BlockType.Generator);
            if (!burning || x <= 0) return;
            foreach (int z in new[] { Cz - 1, Cz + 1 })
            {
                int y = bowl.Bottom(x - 1, z);
                b.Set(x - 1, y, z, BlockType.Dirt);
                b.Set(x - 1, y + 1, z, BlockType.Fire);
            }
        }

        /// <summary>Battery modules set into the north wall of the hull.</summary>
        static void Modules(StructureBlueprint b, int x0, int x1, int cy)
        {
            for (int x = x0; x <= x1; x++) b.Set(x, cy, Cz + 2, BlockType.BatteryBox);
        }

        /// <summary>A cargo crate inside the hull. The main one always holds a Quantum circuit.</summary>
        static void Cargo(StructureBlueprint b, System.Random rng, int x, int y, int z, bool main)
        {
            b.Set(x, y, z, BlockType.Crate);
            var loot = main
                ? DungeonLoot.Roll(rng, DungeonLoot.Ship, rng.Next(5, 8), ItemStack.Of(ItemId.QuantumCircuit, 1), ItemStack.Of(ItemId.ElectronicCircuit, rng.Next(1, 3)))
                : DungeonLoot.Roll(rng, DungeonLoot.Ship, rng.Next(3, 5), ItemStack.Of(ItemId.ElectronicCircuit, 1));
            b.AddMarker(MarkerKind.LootCrate, x, y, z, main ? "cargo (quantum circuit)" : "cargo", loot);
        }

        /// <summary>Cable spilled out on the crater floor along row z.</summary>
        static void Cables(StructureBlueprint b, Bowl bowl, int[] xs, int z)
        {
            foreach (int x in xs)
            {
                int y = bowl.Bottom(x, z) + 1;
                if (b.TryGet(new Vector3Int(x, y, z), out var t) && t != BlockType.Air) continue;
                b.Set(x, y, z, BlockType.InsulatedCopperWire);
            }
        }
    }
}
