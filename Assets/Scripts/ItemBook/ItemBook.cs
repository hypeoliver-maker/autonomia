using System;
using System.Collections.Generic;
using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// The item panel (Oliver, 25 Dec 2026), at the right edge whenever the inventory is open: a search field, one tier
    /// button and pages of icons in panel ID order (ItemCatalog), with names only on hover. Items of tiers not yet opened
    /// (TierProgress) are silhouettes, and search does not find them. Clicking an item opens its recipe where the inventory
    /// normally is; ingredients are clickable, with back and forward. Shift+click crafts one straight from the backpack,
    /// Ctrl+click puts all the material there is into the crafting grid. Only developers can take items ("Give" switch),
    /// and in dev mode nothing is locked.
    /// </summary>
    public static class ItemBook
    {
        // The panel in its own design units; PanelScale says how big a unit is on this screen.
        const int Columns = 8, Rows = 10, Pitch = 46, Pad = 12, Wide = Columns * Pitch + 2 * Pad, High = 12 + 34 + 8 + 30 + 8 + Rows * Pitch + 8 + 30 + 12;

        static float PanelScale => Mathf.Min(Screen.width * .29f / Wide, (Screen.height - 24f) / High);

        /// <summary>Screen pixels the panel takes at the right edge, its margin included.</summary>
        public static float Taken => (Wide + 8) * PanelScale;

        /// <summary>Where the panel is on screen.</summary>
        public static Rect Area
        {
            get
            {
                float u = PanelScale;
                return new Rect(Mathf.Round(Screen.width - (Wide + 8) * u), Mathf.Round((Screen.height - High * u) / 2), Wide * u, High * u);
            }
        }

        /// <summary>True while the search box has the keyboard (so E must not close the inventory).</summary>
        public static bool TextFocused { get; private set; }

        /// <summary>A recipe is on screen where the inventory normally is.</summary>
        public static bool Viewing { get; private set; }

        /// <summary>What the tier button shows: my tier, all of them, or one tier.</summary>
        public const int MyTier = 0, AllTiers = 1, FirstTier = 2;
        static int view = MyTier;

        static List<ushort> all;
        static readonly List<ushort> shown = new List<ushort>();
        static string shownSearch;
        static int shownView = -1, shownReached = -1;
        static bool shownDev, give = true;
        static int page;
        static string search = "";
        static ushort inspecting;
        static int variant;
        static bool showUses;

        static bool Dev => GameManager.Instance != null && GameManager.Instance.Player != null && GameManager.Instance.Player.DevMode;

        /// <summary>Has this item's tier been opened? In dev mode everything counts as open.</summary>
        public static bool Unlocked(ushort id) => Dev || ItemCatalog.TierOf(id) <= TierProgress.Reached;

        /// <summary>Every block and item the book lists (used by the checks).</summary>
        public static List<ushort> Catalogue() { if (all == null) Build(); return all; }

        // ---------------------------------------------------------------- the catalogue

        static void Build()
        {
            all = new List<ushort>();
            var seen = new HashSet<ushort>();
            foreach (BlockType b in Enum.GetValues(typeof(BlockType)))
            {
                if (b == BlockType.Air || HomeBlocks.IsHome(b) || BlockInfo.IsWoodPiece(b) || b == BlockType.Water || b == BlockType.Lava || BlockInfo.IsPebble(b) || b == BlockType.TreeTapBlock || b == BlockType.LiquidRubber || b == BlockType.RocketHull || Crops.IsCrop(b) || b == BlockType.CaveMushroom) continue;   // crops: the item and its seeds are listed
                if (seen.Add((ushort)b)) all.Add((ushort)b);
            }
            foreach (var piece in HomeBlocks.All) if (seen.Add(piece.Item)) all.Add(piece.Item);   // building pieces and furniture
            foreach (ItemId i in Enum.GetValues(typeof(ItemId)))
            {
                if (i == ItemId.RecipeBook || i == ItemId.None || i == ItemId.OilCanister) continue;   // the canister is retired (Items.cs)
                if (seen.Add((ushort)i)) all.Add((ushort)i);
            }
            all.Sort((a,b) => ItemCatalog.Number(a).CompareTo(ItemCatalog.Number(b)));
            foreach(var recipe in Recipes.All) Index(new Entry { Output=recipe.Output, Craft=recipe });
            foreach(var smelt in Recipes.Smelting) Index(new Entry { Output=smelt.Output, Smelt=smelt });
            foreach(var id in all) if(Anvil.Ingot(id)!=ItemId.None) Index(new Entry { Output=id });
            foreach (var tier in Crates.Upgrades)
                Index(new Entry { Output=(ushort)tier.Result, Input=(ushort)tier.From, Kit=tier.Kit });
            // Read the same conversions as the machines. Only crafting entries can fill a grid.
            foreach (var station in all)
            {
                if (!ItemInfo.IsBlock(station) || !Machines.IsProcessor((BlockType)station)) continue;
                foreach (var input in all)
                    if (Machines.ProcessResult((BlockType)station,input,out var output,out int count))
                        Index(new Entry { Processor=(BlockType)station, Input=input, Output=output, Produced=count });
            }
        }

        // Index both directions once. The item browser only reads existing recipes.
        sealed class Entry
        {
            public Recipe Craft;
            public SmeltRecipe Smelt;
            public ushort Input, Output;
            public BlockType Processor;
            public ItemId Kit;
            public int Produced = 1;
            public int Count => Craft?.Count ?? Smelt?.Count ?? Produced;
            public bool Forge => Kit==ItemId.None && Craft==null && Smelt==null && Processor==BlockType.Air;
            public ushort Part(int i,int size=3)
            {
                if (Kit!=ItemId.None) return i==3 ? Input : i==5 ? (ushort)Kit : (ushort)0;
                if (Craft!=null) return Recipes.Ingredient(Craft,i,size);
                if (Processor!=BlockType.Air) return i==4 ? Input : (ushort)0;
                if (Smelt!=null) return i==4 ? Smelt.Input : (ushort)0;
                return i==3 ? (ushort)Anvil.Ingot(Output) : i==4 ? (ushort)ItemId.Hammer :
                    i==5 ? (ushort)BlockType.Anvil : (ushort)0;
            }
        }

        static readonly Dictionary<ushort,List<Entry>> sources=new Dictionary<ushort,List<Entry>>();
        static readonly Dictionary<ushort,List<Entry>> uses=new Dictionary<ushort,List<Entry>>();
        static readonly Stack<(ushort id,bool uses,int variant)> back=new Stack<(ushort,bool,int)>(), forward=new Stack<(ushort,bool,int)>();
        static readonly List<Entry> empty=new List<Entry>();
        static string feedback;
        static bool feedbackBad;
        static float feedbackUntil;
        static GUIStyle field;

        static void Index(Entry entry)
        {
            void Add(Dictionary<ushort,List<Entry>> index,ushort key)
            {
                if (!index.TryGetValue(key,out var list)) index[key]=list=new List<Entry>();
                if (list.Count==0 || list[list.Count-1]!=entry) list.Add(entry);
            }
            Add(sources,entry.Output);
            for (int i=0;i<16;i++)   // 16: a recipe for the 4x4 table has ingredients in its fourth row and column
            {
                ushort id=entry.Part(i,4);
                if (id!=0) Add(uses,id);
            }
        }

        static readonly List<Entry> open=new List<Entry>();

        // How it is made, or what it is used in; what it is used in leaves out the things not yet opened.
        static List<Entry> Entries(bool byUse)
        {
            if (!(byUse?uses:sources).TryGetValue(inspecting,out var found)) return empty;
            if (!byUse) return found;
            open.Clear();
            foreach (var entry in found) if (Unlocked(entry.Output)) open.Add(entry);
            return open;
        }

        // ---------------------------------------------------------------- opening, history

        /// <summary>Back to the inventory.</summary>
        public static void Close()
        {
            GUI.FocusControl(null);
            TextFocused=false;
            Viewing=false;
        }

        /// <summary>The panels were closed and opened again: start on the inventory, not on a recipe.</summary>
        public static void Reopened() { Viewing=false; TextFocused=false; feedback=null; }

        /// <summary>Shows how an item is made (the screenshot check).</summary>
        public static void Show(ushort id) => Inspect(id,false);

        /// <summary>Sets the tier button and the search field (the screenshot check).</summary>
        public static void ShowList(int tierView, string find = "") { view=tierView; search=find; }

        static void Inspect(ushort id,bool byUse,GameManager gm=null,ItemStack[] grid=null)
        {
            if (id==0) return;
            if (all==null) Build();
            bool same = inspecting==id && byUse==showUses;
            if (inspecting!=0 && !same) { back.Push((inspecting,showUses,variant)); forward.Clear(); }
            inspecting=id;
            showUses=byUse;
            if (!same)
            {
                variant=0;
                // Start on the variant the player has the material for.
                gm ??= GameManager.Instance;
                var list=Entries(byUse);
                if (gm!=null)
                    for (int i=0;i<list.Count;i++)
                        if (list[i].Craft!=null && HaveMaterials(list[i].Craft,gm.Inventory,grid)) { variant=i; break; }
            }
            Viewing=true;
            feedback=null;
            TextFocused=false;
            GUI.FocusControl(null);
        }

        static void Step(Stack<(ushort id,bool uses,int variant)> from,Stack<(ushort id,bool uses,int variant)> to)
        {
            if (from.Count==0) return;
            to.Push((inspecting,showUses,variant));
            (inspecting,showUses,variant)=from.Pop();
            feedback=null;
        }

        // Works on actual inventory slots as well as catalogue and recipe ingredients.
        public static void Hover(ushort id)
        {
            var e=Event.current;
            if (e.type!=EventType.KeyDown || TextFocused || GameManager.Instance==null ||
                !GameManager.Instance.InventoryOpen || (e.keyCode!=KeyCode.R && e.keyCode!=KeyCode.U)) return;
            Inspect(id,e.keyCode==KeyCode.U);
            e.Use();
        }

        static void Message(string value,bool bad=false)
        {
            feedback=value;
            feedbackBad=bad;
            feedbackUntil=Time.unscaledTime+4f;
        }

        // ---------------------------------------------------------------- crafting from the book

        static int GridSize(ItemStack[] grid) => grid==null ? 0 : grid.Length==4 ? 2 : grid.Length==9 ? 3 : grid.Length==16 ? 4 : 5;
        static int NeedsSize(Recipe r) => r.Width>4 || r.Height>4 ? 5 : r.FitsInInventory ? 2 : r.Width>3 || r.Height>3 ? 4 : 3;
        static string StationName(int size) => size==2 ? "Hand crafting" : size==3 ? "Crafting table" : size==4 ? "4x4 crafting table" : "5x5 crafting table";
        /// <summary>The automatic crafting table whose screen is open, or null: a recipe then sets it to work (ContainerUI).</summary>
        public static BlockEntity AutoTable;

        static int Available(Inventory bag,ItemStack[] grid,ushort id)
        {
            int n=Recipes.CountFor(bag,id);
            if (grid!=null) foreach(var st in grid) if(!st.IsEmpty && Recipes.Suits(id,st.id)) n+=st.count;
            return n;
        }

        /// <summary>Is everything for one craft in the backpack or the open grid?</summary>
        static bool HaveMaterials(Recipe r,Inventory bag,ItemStack[] grid)
        {
            int size=NeedsSize(r);
            for (int i=0;i<size*size;i++)
            {
                ushort id=Recipes.Ingredient(r,i,size);
                if (id==0) continue;
                int need=0;
                for (int j=0;j<size*size;j++) if (Recipes.Ingredient(r,j,size)==id) need++;
                if (Available(bag,grid,id)<need) return false;
            }
            return true;
        }

        /// <summary>The recipe Shift / Ctrl+click on an item uses: one that can be made now, else the first.</summary>
        static Recipe Pick(ushort id,Inventory bag,ItemStack[] grid)
        {
            if (!sources.TryGetValue(id,out var list)) return null;
            Recipe first=null;
            foreach (var entry in list)
            {
                if (entry.Craft==null) continue;
                first ??= entry.Craft;
                if (NeedsSize(entry.Craft)<=GridSize(grid) && HaveMaterials(entry.Craft,bag,grid)) return entry.Craft;
            }
            return first;
        }

        /// <summary>Shift+click (one craft) or Ctrl+click (all the material into the grid).</summary>
        static void Quick(Recipe rec,bool fill,GameManager gm,ItemStack[] grid)
        {
            if (rec==null) { Message("That is not made by crafting",true); return; }
            int size=AutoTable!=null ? DeepItems.AutoSize(AutoTable.Type) : GridSize(grid), needs=NeedsSize(rec);
            if (size==0) { Message("Open your inventory or a crafting table first",true); return; }
            if (needs>size) { Message("Needs a "+StationName(needs).ToLowerInvariant(),true); return; }
            if (!Research.Allows(rec.Output,Dev)) { Message("Needs research: "+Research.Needs(rec.Output).Name,true); return; }
            if (AutoTable!=null)
            {
                ContainerOps.Run(new UiOp { Kind = UiOpKind.AutoButton, Extra = Recipes.All.IndexOf(rec) });
                Viewing=false;
                Message("Now makes "+ItemInfo.Name(rec.Output));
                return;
            }
            if (!HaveMaterials(rec,gm.Inventory,grid)) { Message("Missing material",true); return; }
            // Try it on copies first, to know what will happen (the host does the same to the real slots).
            var bag=new Inventory();
            gm.Inventory.Slots.CopyTo(bag.Slots,0);
            var copy=(ItemStack[])grid.Clone();
            int sets=fill ? Recipes.FillMax(rec,copy,size,bag) : Recipes.CraftFromInventory(rec,copy,size,bag) ? 1 : 0;
            if (sets==0) { Message("No room in the backpack",true); return; }
            int index=Recipes.All.IndexOf(rec);
            ContainerOps.Run(new UiOp { Kind = fill ? UiOpKind.FillRecipe : UiOpKind.CraftRecipe, Extra = index, Index = size, Shift = fill });
            string name=ItemInfo.Name(rec.Output);
            if (fill) { Viewing=false; Message($"Grid filled for {sets*rec.Count} x {name}. Shift+click the result."); }
            else Message($"Made {rec.Count} x {name}");
        }

        /// <summary>A click on any item in the book: left shows the recipe, right the uses, Shift crafts, Ctrl fills.</summary>
        static void Click(Rect r,ushort id,GameManager gm,ItemStack[] grid)
        {
            var e=Event.current;
            if (id==0 || e.type!=EventType.MouseDown || e.button>1 || !r.Contains(e.mousePosition)) return;
            if (e.button==0 && (e.shift || e.control)) Quick(Pick(id,gm.Inventory,grid),e.control,gm,grid);
            else Inspect(id,e.button==1,gm,grid);
            UiKit.PlayClick();
            e.Use();
        }

        // ---------------------------------------------------------------- the panel at the right edge

        /// <summary>What the panel lists, in order (the checks use this too). Searching looks through every opened tier.</summary>
        public static List<ushort> Listed(int tierView, string find, bool dev)
        {
            if (all == null) Build();
            var list = new List<ushort>();
            string q = (find ?? "").Trim().ToLowerInvariant();
            int reached = TierProgress.Reached;
            foreach (var id in all)
            {
                if (!dev && ItemCatalog.DevOnly(id)) continue;
                int tier = ItemCatalog.TierOf(id);
                if (q.Length > 0)
                {
                    if ((dev || tier <= reached) && ItemInfo.Name(id).ToLowerInvariant().Contains(q)) list.Add(id);
                }
                else if (tierView == AllTiers || tier == (tierView == MyTier ? reached : tierView - FirstTier)) list.Add(id);
            }
            return list;
        }

        static void Refresh()
        {
            bool dev = Dev;
            if (shownView == view && shownSearch == search && shownReached == TierProgress.Reached && shownDev == dev) return;
            if (shownView != view || shownSearch != search) page = 0;
            shownView = view; shownSearch = search; shownReached = TierProgress.Reached; shownDev = dev;
            shown.Clear();
            shown.AddRange(Listed(view, search, dev));
        }

        static void Search(Rect r)
        {
            if (field==null)
            {
                field=new GUIStyle { alignment=TextAnchor.MiddleLeft, clipping=TextClipping.Clip };
                field.normal.textColor=field.focused.textColor=field.hover.textColor=field.active.textColor=Ink;
            }
            var e=Event.current;
            if(e.rawType==EventType.MouseDown && !r.Contains(e.mousePosition)) GUI.FocusControl(null);
            field.fontSize=Mathf.RoundToInt(16*Scale);
            field.padding=new RectOffset(Mathf.RoundToInt(12*Scale),Mathf.RoundToInt(8*Scale),0,0);
            Glass.Box(r,Dark,10*Scale);
            Glass.Ring(r,TextFocused?Glass.Cyan:Glass.A(Glass.Cyan,.4f),Mathf.Max(1,1.3f*Scale),10*Scale);
            GUI.SetNextControlName("itembooksearch");
            string query=GUI.TextField(r,search,40,field);
            TextFocused=GUI.GetNameOfFocusedControl()=="itembooksearch";
            if(query!=search) search=query;
            if(search.Length==0 && !TextFocused) Text(new Rect(r.x+12*Scale,r.y,r.width-12*Scale,r.height),"Search...",15,Muted,-1);
        }

        static string ViewName => view == MyTier ? "My tier" : view == AllTiers ? "All" : "Tier " + (view - FirstTier);

        /// <summary>The panel, at its own scale (Workshop's scale is left there: the caller sets its own again).</summary>
        public static void DrawList(GameManager gm,ItemStack[] grid)
        {
            var r=Area;
            float u=PanelScale;
            Workshop.Begin(u);
            Panel(r,Glass.Violet);
            Search(At(r,Pad,12,Wide-2*Pad-40,34));
            if (Button(At(r,Wide-Pad-34,12,34,34),"×",false,search.Length>0,18)) search="";

            bool dev=gm.Player.DevMode;
            var tierButton=At(r,Pad,54,dev?Wide-2*Pad-104:Wide-2*Pad,30);
            var e=Event.current;
            if (e.type==EventType.MouseDown && e.button==1 && tierButton.Contains(e.mousePosition)) { view=(view+FirstTier+ItemCatalog.Tiers-1)%(FirstTier+ItemCatalog.Tiers); UiKit.PlayClick(); e.Use(); }
            if (Button(tierButton,ViewName)) view=(view+1)%(FirstTier+ItemCatalog.Tiers);
            if (dev && Button(At(r,Wide-Pad-96,54,96,30),give?"Give: ON":"Give: OFF",give,true,13)) give=!give;
            Refresh();

            const int perPage=Columns*Rows;
            int pages=Math.Max(1,(shown.Count+perPage-1)/perPage);
            if(e.type==EventType.ScrollWheel && r.Contains(e.mousePosition)) { page+=e.delta.y>0?1:-1; e.Use(); }
            page=Mathf.Clamp(page,0,pages-1);
            string hover=null;
            for (int k=0;k<perPage;k++)
            {
                int ix=page*perPage+k;
                if (ix>=shown.Count) break;
                var cell=At(r,Pad+1+k%Columns*Pitch,92+k/Columns*Pitch,Pitch-2,Pitch-2);
                ushort id=shown[ix];
                bool have=Unlocked(id), over=have && cell.Contains(e.mousePosition), chosen=Viewing && id==inspecting;
                float radius=8*u;
                Glass.Box(cell,over?Glass.A(Glass.Cyan,.28f):new Color(.52f,.80f,1f,have?.11f:.07f),radius);
                Glass.Ring(cell,chosen?Glass.Gold:over?Glass.Cyan:new Color(.62f,.86f,1f,have?.30f:.14f),Mathf.Max(1f,(chosen?2.6f:1.2f)*u),radius);
                ContainerUI.DrawIcon(Inset(cell,4),id,!have);
                if (!over) continue;
                hover=ItemInfo.Name(id);
                Hover(id);
                if (e.type!=EventType.MouseDown || e.button>1) continue;
                if (dev && give && e.control) { Inspect(id,e.button==1,gm,grid); UiKit.PlayClick(); e.Use(); }   // giving: Ctrl looks
                else if (dev && give)
                {
                    int max=ItemInfo.MaxStackOf(id);
                    int n=e.shift?max:e.button==1?Math.Min(10,max):1;
                    ContainerOps.Run(new UiOp { Kind = UiOpKind.DevTake, Extra = id, Index = n });   // through the host in multiplayer
                    Sfx.Pickup();
                    e.Use();
                }
                else Click(cell,id,gm,grid);
            }

            float y=High-12-30;
            if(Button(At(r,Pad,y,54,30),"‹",false,page>0,20)) page--;
            if(Button(At(r,Wide-Pad-54,y,54,30),"›",false,page+1<pages,20)) page++;
            var middle=At(r,Pad+60,y,Wide-2*Pad-120,30);
            if (!Viewing && feedback!=null && Time.unscaledTime<feedbackUntil) TextToFit(middle,feedback,13,feedbackBad?Red:Moss,0,true);
            else Text(middle,$"{page+1} / {pages}",14,Muted,0,true);
            if (hover!=null) ContainerUI.Hint(hover);
        }

        // ---------------------------------------------------------------- the recipe, where the inventory normally is

        static void Item(Rect r,ushort id,int count,GameManager gm,ItemStack[] grid,float s,bool missing=false)
        {
            if (id!=0 && !Unlocked(id))   // of a tier not yet opened: only its shape
            {
                ContainerUI.DrawSlot(r,default,false,s);
                ContainerUI.DrawIcon(Inset(r,5),id,true);
                return;
            }
            ContainerUI.DrawSlot(r,id==0?default:ItemStack.Of(id,count),false,s);
            if (missing) Glass.Ring(r,Glass.Red,2*s,8*s);
            if (id!=0 && r.Contains(Event.current.mousePosition)) ContainerUI.Hint(ItemInfo.Name(id));
            Click(r,id,gm,grid);
        }

        public static void DrawView(Rect r,GameManager gm,float s,ItemStack[] grid)
        {
            Panel(r,Glass.Cyan);
            if (all==null) Build();
            if (Button(At(r,12,14,42,36),"‹",false,back.Count>0,22)) Step(back,forward);
            if (Button(At(r,60,14,42,36),"›",false,forward.Count>0,22)) Step(forward,back);
            if (Button(At(r,454,14,42,36),"×",false,true,20)) { Close(); return; }
            if (inspecting==0) { Close(); return; }
            TextToFit(At(r,110,14,336,36),ItemInfo.Name(inspecting),21,Ink,0,true);

            var make=Entries(false);
            var use=Entries(true);
            if (Button(At(r,12,62,238,32),$"How to make it ({make.Count})",!showUses) && showUses) { showUses=false; variant=0; }
            if (Button(At(r,258,62,238,32),$"Used in ({use.Count})",showUses) && !showUses) { showUses=true; variant=0; }
            var choices=showUses?use:make;
            if (choices.Count==0)
            {
                Icon(At(r,212,170,84,84),inspecting);
                Text(At(r,24,278,460,30),showUses?"Not used in any recipe":"Not made: find it in the world",17,Ink,0,true);
                if (!showUses && use.Count>0 && Button(At(r,154,326,200,36),"See what it is for")) { showUses=true; variant=0; }
                return;
            }
            var e=Event.current;
            if (e.type==EventType.ScrollWheel && r.Contains(e.mousePosition)) { variant+=e.delta.y>0?1:-1; e.Use(); }
            variant=Mathf.Clamp(variant,0,choices.Count-1);
            var entry=choices[variant];
            var rec=entry.Craft;
            var smelt=entry.Smelt;
            var processor=entry.Processor;
            string station=entry.Kit!=ItemId.None ? "Upgrade a placed crate" : processor!=BlockType.Air ? ItemInfo.Name((ushort)processor) :
                entry.Forge ? "Anvil" : smelt!=null ? (smelt.BlastOnly?"Blast furnace":smelt.ElectricOnly?"Electric furnace":"Kiln or electric furnace") : StationName(NeedsSize(rec));
            if (choices.Count>1)
            {
                if (Button(At(r,12,104,42,30),"‹",false,variant>0,20)) variant--;
                if (Button(At(r,454,104,42,30),"›",false,variant+1<choices.Count,20)) variant++;
            }
            TextToFit(At(r,60,104,388,30),choices.Count>1?$"{station}   {variant+1} / {choices.Count}":station,16,Glass.Cyan,0,true);

            // ---- the picture: what goes in, an arrow, what comes out
            var lines=new List<(ushort id,int need)>();
            if (rec!=null)
            {
                int size=NeedsSize(rec);
                float cell=size==5?37:size==4?46:size==3?56:64, pitch=cell+4, gx=36+(200-size*pitch)/2f, gy=146+(196-size*pitch)/2f;
                for (int i=0;i<size*size;i++)
                {
                    ushort id=entry.Part(i,size);
                    int prior=0, need=0;
                    if (id!=0)
                    {
                        for (int j=0;j<size*size;j++) if (entry.Part(j,size)==id) { need++; if (j<i) prior++; }
                        if (prior==0) lines.Add((id,need));
                    }
                    Item(At(r,gx+i%size*pitch,gy+i/size*pitch,cell,cell),id,1,gm,grid,s,id!=0 && Available(gm.Inventory,grid,id)<=prior);
                }
            }
            else
            {
                ushort first=entry.Kit!=ItemId.None ? entry.Input : processor!=BlockType.Air ? entry.Input : smelt!=null ? smelt.Input : (ushort)Anvil.Ingot(entry.Output);
                ushort second=entry.Kit!=ItemId.None ? (ushort)entry.Kit : processor==BlockType.Grinder ? (ushort)BlockType.Crank : entry.Forge ? (ushort)ItemId.Hammer : (ushort)0;
                lines.Add((first,1));
                Item(At(r,second!=0?54:104,206,64,64),first,1,gm,grid,s);
                if (second!=0) Item(At(r,160,206,64,64),second,1,gm,grid,s);
                if (processor!=BlockType.Air) { Text(At(r,54,282,170,22),"in the",13,Muted); Item(At(r,116,308,46,46),(ushort)processor,1,gm,grid,s); }
                string how=entry.Kit!=ItemId.None ? "Hold the kit and right click the crate" :
                    entry.Forge ? $"On an anvil: {Anvil.Blows} strikes, right click to take it" :
                    smelt!=null && smelt.BlastOnly ? $"{Machines.ElectricSmeltTime(ItemStack.Of(smelt.Input))/DeepSettings.BlastSpeed:0.#} s at {DeepSettings.BlastW:0} W" :
                    smelt!=null ? (smelt.ElectricOnly?"":$"Kiln {smelt.Seconds:0.#} s   /   ")+$"Electric {Machines.ElectricSmeltTime(ItemStack.Of(smelt.Input)):0.#} s" :
                    processor==BlockType.Grinder ? $"Right click the crank {Machines.GrindClicks} times" :
                    $"{Machines.ProcessSeconds(processor):0.#} s at {Machines.ProcessW(processor):0} W";
                Text(At(r,24,366,460,24),how,14,Muted);
            }
            Arrow(At(r,268,224,52,40));
            var output=At(r,352,204,84,84);
            Item(output,entry.Output,entry.Count,gm,grid,s);
            TextToFit(At(r,300,294,188,24),(entry.Count>1?entry.Count+" x ":"")+ItemInfo.Name(entry.Output),15,Moss,0,true);

            if (rec==null) return;

            // ---- what it takes, and how much of it there is
            bool missing=false;
            Fill(At(r,20,352,468,1),Shadow);
            for (int i=0;i<lines.Count && i<8;i++)
            {
                var (id,need)=lines[i];
                int have=Available(gm.Inventory,grid,id);
                missing|=have<need;
                float x=20+i%2*240, y=360+i/2*22;
                Icon(At(r,x,y+2,18,18),id);
                TextToFit(At(r,x+24,y,150,22),ItemInfo.Name(id),14,Ink,-1);
                Text(At(r,x+176,y,48,22),$"{have} / {need}",14,have>=need?Moss:Red,1,true);
            }
            if (!Research.Allows(rec.Output,Dev)) Text(At(r,12,432,484,24),"Needs research: "+Research.Needs(rec.Output).Name,14,Red,0,true);
            if (AutoTable!=null)
            {
                bool small=DeepItems.AutoSize(AutoTable.Type)<NeedsSize(rec);
                if (Button(At(r,135,456,238,40),small?"Too big for this table":"Make this over and over",false,!small,15)) Quick(rec,false,gm,grid);
                if (feedback!=null && Time.unscaledTime<feedbackUntil) Text(At(r,12,506,484,24),feedback,14,feedbackBad?Red:Moss,0,true);
                return;
            }
            int dim=GridSize(grid);
            bool fits=dim>=NeedsSize(rec);
            if (Button(At(r,12,456,238,40),"Craft one",false,fits && !missing,15)) Quick(rec,false,gm,grid);
            if (Button(At(r,258,456,238,40),"Fill all",false,fits && !missing,15)) Quick(rec,true,gm,grid);
            if (feedback!=null && Time.unscaledTime<feedbackUntil) Text(At(r,12,506,484,24),feedback,14,feedbackBad?Red:Moss,0,true);
        }
    }
}
