using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Autonomia.EditorTools
{
    /// <summary>
    /// Checks of the Hearth and Home pieces (Scripts/Home/): recipes that do not get in each other's way, pictures, forms, states and icons.
    /// Headless: -executeMethod Autonomia.EditorTools.HomeTests.Run [-iconOut FILE.png] -quit
    /// </summary>
    public static class HomeTests
    {
        static int failed;
        static void Check(bool ok, string what) { if (!ok) { failed++; Debug.Log("[FAIL] " + what); } }

        public static void Run()
        {
            failed = 0;
            Pieces(); RecipesOk(); States(); Icons();
            Debug.Log(failed == 0 ? "[PASS] HOME TESTS PASSED, " + HomeBlocks.All.Count + " pieces" : "[FAIL] HOME TESTS: " + failed + " failed");
            if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        static void Pieces()
        {
            var names = new HashSet<string>();
            var boxes = new List<Bounds>();
            foreach (var d in HomeBlocks.All)
            {
                Check(names.Add(d.Name), "two pieces are called " + d.Name);
                Check(HomeBlocks.OfItem(d.Item) == d && HomeBlocks.ById(d.Id) == d, "numbers of " + d.Name);
                for (int flag = 0; flag < 16; flag++)
                {
                    var m = new HomeMesh(); m.At(0, 0, 0, 0);
                    HomeShapes.DrawAll(m, d, flag);
                    Check(m.V.Count > 0 && m.V.Count == m.Uv.Count && m.V.Count == m.C.Count, d.Name + " draws nothing or half (setting " + flag + ")");
                    foreach (var u in m.Uv) if (!(u.x >= -0.001f && u.x <= 1.001f && u.y >= -0.001f && u.y <= 1.001f)) { Check(false, d.Name + ": picture outside the sheet (setting " + flag + ")"); break; }
                    foreach (var v in m.V) if (!(v.magnitude < 6f)) { Check(false, d.Name + ": a corner far outside (setting " + flag + ")"); break; }
                    if (d.Shape == HomeShape.Item) continue;
                    ushort s = HomeBlocks.State(d.Id, flag & 3, flag);
                    boxes.Clear(); HomeShapes.Boxes(s, 5, 60, 5, boxes, false);
                    Check(boxes.Count > 0, d.Name + " cannot be aimed at (setting " + flag + ")");
                    if (HomeBlocks.TypeOf(s) != BlockType.HomeShape) continue;
                    boxes.Clear(); HomeShapes.Boxes(s, 5, 60, 5, boxes, true);
                    Check(boxes.Count > 0, d.Name + " is solid but has no boxes (setting " + flag + ")");
                    foreach (var b in boxes) Check(b.min.x > 4.99f && b.max.x < 6.01f && b.min.z > 4.99f && b.max.z < 6.01f && b.min.y > 59.99f && b.max.y < 61.01f, d.Name + ": solid outside its own block (setting " + flag + ") " + b);
                }
            }
        }

        static ItemStack[] Laid(Recipe r, int size)
        {
            var g = new ItemStack[size * size];
            for (int i = 0; i < g.Length; i++) { ushort id = Recipes.Ingredient(r, i, size); if (id != 0) g[i] = ItemStack.Of(id); }
            return g;
        }

        static void RecipesOk()
        {
            var made = new HashSet<ushort>();
            foreach (var s in Recipes.Smelting) made.Add(s.Output);
            foreach (var r in Recipes.All)
            {
                made.Add(r.Output);
                foreach (int size in new[] { 2, 3, 4 })
                {
                    if (size == 2 && !r.FitsInInventory || r.Width > size || r.Height > size || r.Pattern == null && r.Ingredients.Length > size * size) continue;
                    var got = Recipes.Match(Laid(r, size), size);
                    Check(got != null && got.Output == r.Output, "the recipe of " + ItemInfo.Name(r.Output) + " makes " + (got == null ? "nothing" : ItemInfo.Name(got.Output)) + " in a grid of " + size);
                }
            }
            foreach (var d in HomeBlocks.All) Check(made.Contains(d.Item), d.Name + " has no recipe");
            foreach (var id in new[] { ItemId.IronSaw, ItemId.RubySaw, ItemId.SapphireSaw })
            {
                Check(made.Contains((ushort)id), id + " has no recipe");
                var g = new ItemStack[4]; g[0] = ItemStack.Of(id); g[1] = ItemStack.Of(BlockType.Log);
                Check(Recipes.Match(g, 2)?.Count == HomeBlocks.PlanksPerLog((ushort)id), id + ": planks from a log");
                // every wooden thing that asks for the flint saw takes this one too
                foreach (var r in Recipes.All)
                {
                    int size = r.Width > 3 || r.Height > 3 ? 4 : 3;
                    var laid = Laid(r, size); bool saw = false;
                    for (int i = 0; i < laid.Length; i++) if (laid[i].id == (ushort)ItemId.FlintSaw) { laid[i] = ItemStack.Of(id); saw = true; }
                    if (saw) Check(Recipes.Match(laid, size)?.Output == r.Output, id + " does not make " + ItemInfo.Name(r.Output));
                }
            }
            // any planks for things that do not care, the right wood for things that do
            var table = new ItemStack[4]; for (int i = 0; i < 4; i++) table[i] = ItemStack.Of(HomeBlocks.PlanksOf(i % 3 + 1)); table[2] = ItemStack.Of(ItemId.IronSaw);
            Check(Recipes.Match(table, 2)?.Output == (ushort)BlockType.CraftingTable, "mixed planks and an iron saw make a crafting table");
            var bag = new Inventory(); bag.Add(ItemStack.Of(HomeBlocks.PlanksOf(1), 8)); bag.Add(ItemStack.Of(ItemId.RubySaw));
            var grid = new ItemStack[9];
            var bed = Recipes.All.Find(r => r.Output == (ushort)BlockType.CraftingTable);
            Check(Recipes.Fill(bed, grid, 3, bag) && Recipes.Match(grid, 3)?.Output == (ushort)BlockType.CraftingTable, "the recipe book fills in pine planks and the ruby saw");
        }

        static void States()
        {
            foreach (var d in HomeBlocks.All)
            {
                ushort s = HomeBlocks.State(d.Id, 3, 9);
                Check(HomeBlocks.Def(s) == d && HomeBlocks.RotOf(s) == 3 && HomeBlocks.FlagOf(s) == 9 && HomeBlocks.FlagOf(HomeBlocks.WithFlag(s, 2)) == 2 && HomeBlocks.RotOf(HomeBlocks.WithFlag(s, 2)) == 3, "state of " + d.Name);
            }
            Home.Clear();
            ushort lamp = HomeBlocks.State(HomeBlocks.Chandelier, 1, 0), high = HomeBlocks.State(HomeBlocks.Clock, 2, 15);
            var far = new Vector3Int(WorldSettings.SizeBlocks - 1, Chunk.H - 1, WorldSettings.SizeBlocks - 1);
            Home.Set(3, 0, 7, lamp); Home.Set(far.x, far.y, far.z, high);
            var saved = Home.Export();
            Home.Clear(); Check(Home.Count == 0 && Home.Lit.Count == 0, "clear");
            Home.Import(saved);
            Check(Home.Get(3, 0, 7) == lamp && Home.Get(far) == high && Home.Count == 2 && Home.Lit.Count == 1 && Home.Live.Count == 1, "saving and loading keep the pieces");
            var drops = new List<ItemStack>();
            Home.Set(3, 0, 7, HomeBlocks.State(HomeBlocks.Wood(1, HomeBlocks.Slab), 0, 2)); Home.Set(3, 0, 7, 0);
            Home.Drops(new Vector3Int(3, 0, 7), drops);
            Check(drops.Count == 1 && drops[0].count == 2 && drops[0].id == HomeBlocks.ItemOf(HomeBlocks.Wood(1, HomeBlocks.Slab)), "a double slab gives two slabs, also just after it is gone");
            Home.Clear();
        }

        /// <summary>Every icon has something on it. With -iconOut all of them go into one picture.</summary>
        static void Icons()
        {
            const int cell = 32, across = 16, scale = 2;
            int rows = (HomeBlocks.All.Count + across - 1) / across, w = across * cell, h = rows * cell;
            var px = new Color32[w * h];
            for (int i = 0; i < HomeBlocks.All.Count; i++)
            {
                int ox = i % across * cell, oy = (rows - 1 - i / across) * cell, full = 0;
                HomeArt.DrawIcon(HomeBlocks.All[i].Item, px, w, ox, oy, cell, new Color(0.06f, 0.06f, 0.07f));
                for (int y = 0; y < cell; y++) for (int x = 0; x < cell; x++) if (px[(oy + y) * w + ox + x].a > 40) full++;
                Check(full > 40, HomeBlocks.All[i].Name + " has an empty icon");
                Check(ItemIcons.TryGet(HomeBlocks.All[i].Item, out _), HomeBlocks.All[i].Name + " is not in the icon sheet");
            }
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-iconOut");
            if (at < 0) return;
            var big = new Texture2D(w * scale, h * scale, TextureFormat.RGBA32, false);
            for (int y = 0; y < h * scale; y++) for (int x = 0; x < w * scale; x++)
            {
                Color c = px[y / scale * w + x / scale];
                big.SetPixel(x, y, Color.Lerp(new Color(0.16f, 0.17f, 0.2f), new Color(c.r, c.g, c.b), c.a));
            }
            File.WriteAllBytes(args[at + 1], big.EncodeToPNG());
        }
    }
}
