using System;
using System.Collections.Generic;
using UnityEngine;
using static Autonomia.Workshop;

namespace Autonomia
{
    /// <summary>
    /// Shared catalogue. Survival can inspect and fill recipes. Only developers can take items.
    /// </summary>
    public static class ItemBook
    {
        /// <summary>True while the search box has the keyboard (so E must not close the inventory).</summary>
        public static bool TextFocused { get; private set; }

        static readonly string[] Tabs = { "All", "Blocks", "Machines", "Materials", "Tools", "Food" };

        static List<ushort> all;
        static readonly List<ushort> shown = new List<ushort>();
        static string shownSearch;
        static int shownTab = -1;
        static int tab, page;
        static string search = "";
        static ushort inspecting;
        static int variant;

        /// <summary>Every block and item the book lists (used by the checks).</summary>
        public static List<ushort> Catalogue() { if (all == null) Build(); return all; }

        // ---------------------------------------------------------------- the catalogue

        static void Build()
        {
            all = new List<ushort>();
            var seen = new HashSet<ushort>();
            foreach (BlockType b in Enum.GetValues(typeof(BlockType)))
            {
                if (b == BlockType.Air || HomeBlocks.IsHome(b) || BlockInfo.IsWoodPiece(b) || b == BlockType.Water || b == BlockType.Lava || BlockInfo.IsPebble(b) || b == BlockType.TreeTapBlock || b == BlockType.LiquidRubber || b == BlockType.RocketHull || Crops.IsCrop(b)) continue;   // crops: the item and its seeds are listed
                if (seen.Add((ushort)b)) all.Add((ushort)b);
            }
            foreach (var piece in HomeBlocks.All) if (seen.Add(piece.Item)) all.Add(piece.Item);   // building pieces and furniture
            foreach (ItemId i in Enum.GetValues(typeof(ItemId)))
            {
                if (i == ItemId.RecipeBook || i == ItemId.None || i == ItemId.OilCanister) continue;   // the canister is retired (Items.cs)
                if (seen.Add((ushort)i)) all.Add((ushort)i);
            }
            all.Sort((a,b) => {
                int order=StringComparer.OrdinalIgnoreCase.Compare(ItemInfo.Name(a),ItemInfo.Name(b));
                return order!=0 ? order : a.CompareTo(b);
            });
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

        static bool IsMachine(ushort id)
        {
            if (Machines.IsPowerBlock((BlockType)id) || Crates.IsCrate((BlockType)id)) return true;
            switch ((BlockType)id)
            {
                case BlockType.ClayKiln: case BlockType.Generator: case BlockType.ElectricFurnace: case BlockType.BlastFurnace:
                case BlockType.Anvil: case BlockType.Quarry: case BlockType.SolarPanel: case BlockType.BatteryBox: case BlockType.Grinder: case BlockType.ItemPump:
                case BlockType.FluidPipe: case BlockType.FluidPump: case BlockType.FluidTank:
                case BlockType.AutoTreeTap:   // the extractor is a power block
                case BlockType.RocketPad: case BlockType.Rocket:
                case BlockType.Refinery: case BlockType.Crank: case BlockType.Beacon: case BlockType.BeaconLit:
                case BlockType.CopperWire: case BlockType.InsulatedCopperWire: case BlockType.TransportPipe:
                case BlockType.CraftingTable: case BlockType.Torch: case BlockType.Lantern:
                case BlockType.LargeCraftingTable: case BlockType.AutoCraftingTable:   // industrial tier 2 (the power blocks are covered above)
                    return true;
                default: return false;
            }
        }

        static bool InTab(ushort id, int t)
        {
            switch (t)
            {
                case 0: return true;
                case 1: return HomeBlocks.OfItem(id) != null || ItemInfo.IsBlock(id) && !IsMachine(id);
                case 2: return ItemInfo.IsBlock(id) && IsMachine(id);
                case 3: return !ItemInfo.IsBlock(id) && HomeBlocks.OfItem(id) == null && !ItemInfo.IsTool(id) && !ItemInfo.IsPoweredTool(id) && ItemInfo.Food(id) <= 0;
                case 4: return !ItemInfo.IsBlock(id) && (ItemInfo.IsTool(id) || ItemInfo.IsPoweredTool(id));
                default: return !ItemInfo.IsBlock(id) && ItemInfo.Food(id) > 0;
            }
        }

        static void Refresh()
        {
            if (all == null) Build();
            if (shownTab == tab && shownSearch == search) return;
            shownTab = tab; shownSearch = search; page = 0;
            shown.Clear();
            string q = search.Trim().ToLowerInvariant();
            foreach (var id in all)
                if (InTab(id, tab) && (q.Length == 0 || ItemInfo.Name(id).ToLowerInvariant().Contains(q))) shown.Add(id);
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
        static readonly Stack<(ushort id,bool uses,int variant)> history=new Stack<(ushort,bool,int)>();
        static readonly List<Entry> empty=new List<Entry>();
        static bool showUses;
        static string feedback;
        static float feedbackUntil;
        static GUIStyle field;
        public static bool Open { get; private set; }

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

        static List<Entry> Entries(bool byUse) =>
            (byUse?uses:sources).TryGetValue(inspecting,out var found)?found:empty;

        public static void Toggle()
        {
            if (Open) { GUI.FocusControl(null); Close(); }
            else Open=true;
        }

        /// <summary>Hides the recipe window. It keeps the recipe it showed (item, page, recipes or uses), so it reopens
        /// with the last recipe used (Oliver, 20 Dec 2026); only its × button clears it.</summary>
        public static void Close()
        {
            TextFocused=false;
            Open=false;
            feedback=null;
        }

        static void Inspect(ushort id,bool byUse)
        {
            if (id==0) return;
            if (inspecting!=0 && (inspecting!=id || byUse!=showUses))
                history.Push((inspecting,showUses,variant));
            inspecting=id;
            showUses=byUse;
            variant=0;
            Open=true;
            feedback=null;
            TextFocused=false;
            GUI.FocusControl(null);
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

        static void Message(string value)
        {
            feedback=value;
            feedbackUntil=Time.unscaledTime+2.5f;
        }

        static void Heading(Rect r,string value)
        {
            Panel(r,Paper,Dark);
            Fill(At(r,8,10,328,42),Dark);
            Text(At(r,18,10,268,42),value,value.Length>24?16:18,Ivory,-1,true);
        }

        static void Search(Rect r)
        {
            if (field==null)
            {
                field=new GUIStyle(GUI.skin.textField) { alignment=TextAnchor.MiddleLeft,
                    padding=new RectOffset(7,7,0,0),border=new RectOffset() };
                foreach (var st in new[]{field.normal,field.focused,field.hover,field.active})
                {
                    st.background=Texture2D.whiteTexture;
                    st.textColor=Ink;
                }
            }
            var e=Event.current;
            if(e.rawType==EventType.MouseDown && !r.Contains(e.mousePosition)) GUI.FocusControl(null);
            field.fontSize=Mathf.RoundToInt(16*Scale);
            Bevel(r,Ivory,true);
            GUI.SetNextControlName("itembooksearch");
            string query=GUI.TextField(Inset(r,3),search,40,field);
            TextFocused=GUI.GetNameOfFocusedControl()=="itembooksearch";
            if(query!=search) search=query;
            if(search.Length==0 && !TextFocused) Text(At(r,10,0,250,34),"Search items...",15,Muted,-1);
        }

        public static void Draw(Rect main,GameManager gm,float s,ItemStack[] grid)
        {
            var r=new Rect(main.x-358*s,main.center.y-271*s,344*s,542*s);
            Heading(r,"Item browser");
            Search(At(r,16,63,274,34));
            if (Button(At(r,295,63,33,34),"×",false,search.Length>0,18)) search="";
            for (int i=0;i<Tabs.Length;i++)
                if(Button(At(r,16+i%3*105,106+i/3*32,102,29),Tabs[i],tab==i)) tab=i;
            Refresh();
            const int perPage=42;
            int pages=Math.Max(1,(shown.Count+perPage-1)/perPage);
            var e=Event.current;
            if(e.type==EventType.ScrollWheel && r.Contains(e.mousePosition))
            {
                page+=e.delta.y>0?1:-1;
                e.Use();
            }
            page=Mathf.Clamp(page,0,pages-1);
            Text(At(r,225,10,98,42),shown.Count==1?"1 item":shown.Count+" items",14,Ivory,1);
            for (int k=0;k<perPage;k++)
            {
                var cell=At(r,16+k%7*45,179+k/7*45,42,42);
                int ix=page*perPage+k;
                if(ix>=shown.Count) continue;
                ushort id=shown[ix];
                ContainerUI.DrawSlot(cell,ItemStack.Of(id),id==inspecting,s);
                if(e.type!=EventType.MouseDown || !cell.Contains(e.mousePosition) || e.button>1) continue;
                if(!gm.Player.DevMode || e.control) Inspect(id,e.button==1);
                else
                {
                    int max=ItemInfo.MaxStackOf(id);
                    int n=e.shift?max:e.button==1?Math.Min(10,max):1;
                    ContainerOps.Run(new UiOp { Kind = UiOpKind.DevTake, Extra = id, Index = n });   // through the host in multiplayer
                    Sfx.Pickup();
                }
                e.Use();
            }
            if(shown.Count==0) Text(At(r,16,262,312,40),"No matching items",16,Muted);
            if(Button(At(r,16,458,76,30),"< Prev",false,page>0)) page--;
            if(Button(At(r,252,458,76,30),"Next >",false,page+1<pages)) page++;
            Text(At(r,95,458,154,30),$"Page {page+1} / {pages}",15,Ink,0,true);
            Text(At(r,16,494,312,24),Time.unscaledTime<feedbackUntil && feedback!=null?feedback:
                gm.Player.DevMode?"Take 1   /   Right 10   /   Shift stack   /   Ctrl inspect":"Left click   Recipes       Right click   Uses",13,Muted);
            if (inspecting!=0) Detail(gm,grid,new Rect(main.xMax+14*s,r.y,r.width,r.height),s);
        }

        static void Link(Rect r,ushort id,int count,float s,bool missing=false)
        {
            if (missing) Fill(new Rect(r.x-2*s,r.y-2*s,r.width+4*s,r.height+4*s),Red);
            ContainerUI.DrawSlot(r,id==0?default:ItemStack.Of(id,count),false,s);
            var e=Event.current;
            if(id==0 || e.type!=EventType.MouseDown || e.button>1 || !r.Contains(e.mousePosition)) return;
            Inspect(id,e.button==1);
            e.Use();
        }

        static int Available(Inventory bag,ItemStack[] grid,ushort id)
        {
            int n=Recipes.CountFor(bag,id);
            if (grid!=null) foreach(var st in grid) if(!st.IsEmpty && Recipes.Suits(id,st.id)) n+=st.count;
            return n;
        }

        static void Detail(GameManager gm,ItemStack[] grid,Rect r,float s)
        {
            Heading(r,ItemInfo.Name(inspecting));
            if (Button(At(r,292,16,34,29),"×",false,true,18))
            {
                inspecting=0; history.Clear(); return;
            }
            if (Button(At(r,16,62,70,30),"< Back",false,history.Count>0))
                (inspecting,showUses,variant)=history.Pop();
            var make=Entries(false);
            var use=Entries(true);
            if(Button(At(r,92,62,120,30),$"Recipes ({make.Count})",!showUses) && showUses)
                {showUses=false;variant=0;}
            if(Button(At(r,218,62,110,30),$"Uses ({use.Count})",showUses) && !showUses)
                {showUses=true;variant=0;}
            var choices=showUses?use:make;
            if(choices.Count==0)
            {
                Icon(At(r,130,165,84,84),inspecting);
                Text(At(r,13,278,318,27),showUses?"No registered uses":"No production recipe",16,Ink,0,true);
                if(!showUses && use.Count>0 && Button(At(r,63,320,218,36),"View uses",true))
                    {showUses=true;variant=0;}
                return;
            }
            var e=Event.current;
            if(e.type==EventType.ScrollWheel && r.Contains(e.mousePosition))
            {
                variant=Mathf.Clamp(variant+(e.delta.y>0?1:-1),0,choices.Count-1);
                e.Use();
            }
            if(Button(At(r,16,101,32,28),"<",false,variant>0)) variant--;
            if(Button(At(r,296,101,32,28),">",false,variant+1<choices.Count)) variant++;
            var entry=choices[variant];
            var rec=entry.Craft;
            var smelt=entry.Smelt;
            bool table=rec!=null && !rec.FitsInInventory;
            bool large=rec!=null && (rec.Width>3 || rec.Height>3);   // a recipe for the 4x4 table (industrial tier 2)
            var processor=entry.Processor;
            string station=entry.Kit!=ItemId.None ? "In-place upgrade" : processor!=BlockType.Air ? ItemInfo.Name((ushort)processor) : entry.Forge?"Anvil":smelt!=null?(smelt.ElectricOnly?"Electric furnace":"Kiln or electric furnace"):
                large?"4x4 crafting table":table?"Crafting table":"Hand crafting";
            Text(At(r,49,101,246,28),$"{station}    {variant+1}/{choices.Count}",14,Ink,0,true);
            Text(At(r,10,135,324,26),entry.Count+" × "+ItemInfo.Name(entry.Output),16,Moss,0,true);
            if (entry.Kit!=ItemId.None)
            {
                Text(At(r,18,172,138,27),"Placed crate",14,Muted);
                Text(At(r,188,172,138,27),"After upgrade",14,Muted);
                Link(At(r,54,208,64,64),entry.Input,1,s);
                Arrow(At(r,151,219,42,42));
                Link(At(r,225,208,64,64),entry.Output,1,s);
                Text(At(r,18,279,138,25),Crates.Capacity((BlockType)entry.Input)+" slots",14,Ink);
                Text(At(r,188,279,138,25),Crates.Capacity((BlockType)entry.Output)+" slots",14,Ink);
                Fill(At(r,20,325,303,1),Shadow);
                Link(At(r,20,348,48,48),(ushort)entry.Kit,1,s);
                Text(At(r,78,348,246,48),ItemInfo.Name((ushort)entry.Kit),15,Ink,-1,true);
                Text(At(r,15,420,314,26),"Hold the kit and right-click the crate.",14,Ink);
                Text(At(r,15,453,314,26),"Stored items stay inside.",14,Moss,0,true);
                return;
            }
            bool missing=false;
            int line=0;
            int size=rec!=null && rec.FitsInInventory ? 2 : large ? 4 : 3;
            int offset=size==2 ? 24 : 0;
            int pitch=size==4 ? 36 : 48, cell=size==4 ? 33 : 43, startX=size==4 ? 16 : 21+offset, startY=size==4 ? 162 : 167+offset;
            for(int i=0;i<size*size;i++)
            {
                ushort id=entry.Part(i,size);
                int have=id==0?0:Available(gm.Inventory,grid,id);
                int prior=0,need=0;
                if(id!=0)
                {
                    for(int j=0;j<size*size;j++)
                        if(entry.Part(j,size)==id) {need++;if(j<i)prior++;}
                    if(prior==0)
                    {
                        bool enough=have>=need;
                        float ty=332+line++*22;
                        Text(At(r,20,ty,231,22),ItemInfo.Name(id),14,Ink,-1);
                        Text(At(r,252,ty,71,22),$"{have} / {need}",14,enough?Moss:Red,1,true);
                    }
                }
                bool shortfall=id!=0 && have<=prior;
                missing|=shortfall;
                if(rec!=null || id!=0)
                    Link(At(r,startX+i%size*pitch,startY+i/size*pitch,cell,cell),id,1,s,shortfall);
            }
            Arrow(At(r,175,216,39,42));
            Link(At(r,238,204,64,64),entry.Output,entry.Count,s);
            if(processor!=BlockType.Air)
            {
                bool hand=processor==BlockType.Grinder;
                Text(At(r,17,169,310,30),hand?"Fit a crank above the grinder":"Powered processing",14,Muted);
                string rate=hand ? $"Right-click the crank {Machines.GrindClicks} times" :
                    $"{Machines.ProcessSeconds(processor):0.#} s at {Machines.ProcessW(processor):0} W";
                Text(At(r,17,269,310,30),rate,14,Muted);
                Text(At(r,20,390,168,24),"Equipment",13,Muted,-1,true);
                Link(At(r,20,419,43,43),(ushort)processor,1,s);
                if (hand) Link(At(r,70,419,43,43),(ushort)BlockType.Crank,1,s);
            }
            if(entry.Forge)
            {
                Text(At(r,17,163,307,34),"Place the ingot on the anvil.",14,Muted);
                Text(At(r,17,274,307,32),$"Strike {Anvil.Blows} times. Right-click to collect.",14,Muted);
            }
            if(smelt!=null)
            {
                float seconds=Machines.ElectricSmeltTime(ItemStack.Of(smelt.Input));
                Text(At(r,17,169,310,30),smelt.ElectricOnly?"Electric only":$"Kiln   {smelt.Seconds:0.#} s   /   {smelt.Heat:0.#} heat",14,Muted);
                Text(At(r,17,269,310,30),$"Electric   {seconds:0.#} s at {Machines.FurnaceW:0} W",14,Muted);
            }
            Text(At(r,20,308,300,22),"Ingredients",13,Muted,-1,true);
            Text(At(r,189,308,134,22),"Have / need",13,Muted,1,true);
            Fill(At(r,20,330,303,1),Shadow);
            if(rec!=null && rec.Pattern==null && size==2)
                Text(At(r,18,277,309,24),"Any arrangement",14,Muted);
            int dim=grid==null ? 0 : grid.Length==4 ? 2 : grid.Length==9 ? 3 : 4;
            bool fits=grid!=null && (large ? dim==4 : !table || dim>=3);
            string action=rec==null?station:!fits?(large?"Use the 4x4 crafting table":table?"Use a crafting table":"Open a crafting grid"):
                missing?"Missing ingredients":"Fill crafting grid";
            if(Button(At(r,18,481,308,37),action,true,rec!=null && fits && !missing))
                ContainerOps.Run(new UiOp { Kind = UiOpKind.FillRecipe, Extra = Recipes.All.IndexOf(rec), Index = dim });
        }
    }
}
