using UnityEngine;

namespace Autonomia
{
    /// <summary>Which full-screen panel is open (all of them free the mouse and freeze the player).</summary>
    public enum UiScreen { None, Inventory, CraftingTable, Machine, RecipeBook, Map, CraftingTable4, Trade, CraftingTable5 }   // CraftingTable4: the 4x4 table (new values only at the end: the byte goes over the network)

    /// <summary>
    /// Sets the whole game up at runtime (world, player, camera, HUD), so an empty scene is enough.
    /// Starts at the title screen; a world is entered from the world list. Keys: WASD move, Space jump,
    /// Shift sprint, 1-9/scroll hotbar, E inventory, F1 dev mode (fly), F11 fullscreen,
    /// left mouse break, right mouse place, Esc menu.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public VoxelWorld World { get; private set; }
        public PlayerController Player { get; private set; }

        /// <summary>This game's own player: inventory, hotbar, cursor stack, crafting grids (Net/PlayerState.cs).</summary>
        public PlayerState Local { get; } = new PlayerState(true);
        /// <summary>
        /// The player the game code is acting for right now. Always Local, except while the host runs a friend's
        /// request (ActAs): then Inventory, ShowToast and OpenScreen go to that friend instead.
        /// </summary>
        public PlayerState Acting { get; private set; }
        public bool ActingRemote => Acting != null && !Acting.IsLocal;
        /// <summary>The inventory of the player being acted for (normally the local player's).</summary>
        public Inventory Inventory => (Acting ?? Local).Inventory;

        /// <summary>Host only: runs game code for a remote player until the scope is disposed.</summary>
        public ActScope ActAs(PlayerState p) => new ActScope(this, p);

        public readonly struct ActScope : System.IDisposable
        {
            readonly GameManager gm;
            readonly PlayerState previous;
            readonly DrillMode drill;
            public ActScope(GameManager gm, PlayerState p)
            {
                this.gm = gm;
                previous = gm.Acting;
                drill = DrillModes.Current;
                gm.Acting = p;
                if (p != null && !p.IsLocal) DrillModes.Current = p.Drill;
            }
            public void Dispose()
            {
                gm.Acting = previous;
                DrillModes.Current = drill;
            }
        }
        /// <summary>The world being played, or null while on the title screen.</summary>
        public WorldInfo CurrentWorld { get; private set; }
        public bool InGame => CurrentWorld != null;
        public bool SaveFailed { get; private set; }
        public bool Paused { get; private set; }
        public bool InventoryOpen { get; private set; }
        /// <summary>The open panel, and the machine it shows (for UiScreen.Machine).</summary>
        public UiScreen Screen { get; private set; }
        public BlockEntity ScreenEntity { get; private set; }
        public string Toast { get; private set; }
        public float ToastUntil { get; private set; }
        public bool Dead => InGame && Player.Health.IsDead;
        /// <summary>In a friend's world for the first time: the character and class screens are open, and nothing can hurt you (GameHud draws them).</summary>
        public bool Choosing { get; private set; }

        Material material;
        Camera cam;
        GameHud hud;
        BlockInteraction hands;
        static readonly Color Sky = new Color(0.55f, 0.74f, 0.95f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindFirstObjectByType<GameManager>() != null) return;
            new GameObject("Autonomia").AddComponent<GameManager>();
        }

        void Awake()
        {
            Instance = this;
            GameSettings.Apply();

            var shader = Resources.Load<Shader>("VoxelUnlit");
            material = new Material(shader) { mainTexture = BlockAtlas.Create(detailed: true) };
            material.SetFloat("_Sway", 1f);   // plants and leaves move in the wind (Look/Wind.cs)

            World = new GameObject("World").AddComponent<VoxelWorld>();

            var playerObj = new GameObject("Player");
            Player = playerObj.AddComponent<PlayerController>();
            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(playerObj.transform, false);
            Player.CameraPivot = pivot;
            World.SetViewer(playerObj.transform);

            cam = Camera.main;
            if (cam == null)
            {
                var camObj = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
            }
            cam.transform.SetParent(pivot, false);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.nearClipPlane = 0.05f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            cam.gameObject.AddComponent<VideoSettings>();   // view distance, fog, edges and everything else on the settings screen (Assets/Scripts/Menu/)

            hands = playerObj.AddComponent<BlockInteraction>();
            playerObj.AddComponent<HandMotion>();   // what your body does, for the hands and a camera that leans a little
            playerObj.AddComponent<DrillView>();
            playerObj.AddComponent<ToolView>();     // two-handed pickaxe and axes, with a heavy swing
            playerObj.AddComponent<HandView>();     // your hand and everything else you hold: swords, the knife, food, blocks
            playerObj.AddComponent<BreakEffects>();   // cracks and chips while breaking

            hud = gameObject.AddComponent<GameHud>();
            gameObject.AddComponent<GoblinSpawner>();   // goblins in caves and on the surface at night (Assets/Scripts/Combat/)
            gameObject.AddComponent<WildlifeDirector>();   // when and where every wild animal appears (Assets/Scripts/Wildlife/WildlifeSettings.cs)
            gameObject.AddComponent<WildlifeSpawner>();
            gameObject.AddComponent<AnimalSpawner>();   // goats, pigs, deer and foxes (Assets/Scripts/Animals/)
            gameObject.AddComponent<AnimalFarm>();      // your own goats, pigs and chickens: feeding, babies, saving
            gameObject.AddComponent<GolemSpawner>();    // shy wood and stone golems (Assets/Scripts/Golems/)
            gameObject.AddComponent<Blindhorns>();      // the special enemy of the tier 1 caves (Assets/Scripts/Wildlife/Blindhorn.cs)
            gameObject.AddComponent<KingdomLife>();     // the last dwarf, and the spiders in his kingdom (Assets/Scripts/Kingdom/)
            gameObject.AddComponent<JungleLife>();      // the glowing animals and the hunters of the jungle in the hard stone (Assets/Scripts/DeepDark/)
            gameObject.AddComponent<Stalkers>();        // what stands in the dark down there
            gameObject.AddComponent<MoonDanger>();      // air, meteor showers and guards on the moon
            gameObject.AddComponent<DeepHud>();         // the power armor battery, night vision, air
            gameObject.AddComponent<LavaFrogs>();       // very rare frogs in the tier 2 lava lakes (Assets/Scripts/Wildlife/LavaFrog.cs)
            gameObject.AddComponent<CombatHud>();
            gameObject.AddComponent<SkillTicker>();     // experience from running, sneaking and stamina (Assets/Scripts/Skills/)
            gameObject.AddComponent<LevelUps>();        // the sound and notification every fifth level
            gameObject.AddComponent<SneakView>();       // the screen while you sneak
            if (UiShot.Requested) gameObject.AddComponent<UiShot>();   // screenshots of every screen (-uishot)
            if (PanelShot.Requested) gameObject.AddComponent<PanelShot>();   // every machine panel (-panelshot)
            if (MenuShot.Requested) gameObject.AddComponent<MenuShot>();   // screenshots of the title menu and its scenes (-menushot)
            if (ArmorShot.Requested) gameObject.AddComponent<ArmorShot>();   // screenshots of the character screen (-armorshot)
            if (FlightTest.Requested) gameObject.AddComponent<FlightTest>();   // jetpack and hoverpack check (-flighttest)
            if (SmokeTest.Requested) gameObject.AddComponent<SmokeTest>();   // automatic check of the built game (-smoketest)
            if (MultiplayerTest.Mode != null) gameObject.AddComponent<MultiplayerTest>();   // two-game multiplayer check (-mptest host / client)
            gameObject.AddComponent<Machines>();   // crates, kilns, generators, furnaces, batteries, solar (Assets/Scripts/Machines/)
            gameObject.AddComponent<LiquidSystem>();  // flowing water, oil and lava, fire (Assets/Scripts/Liquids/)
            gameObject.AddComponent<LightSystem>();   // torches, lanterns, helmet lamp (Assets/Scripts/Lighting/)
            gameObject.AddComponent<WeatherSystem>(); // rain, dry thunderstorm, fog (Assets/Scripts/Weather/)
            gameObject.AddComponent<NatureManager>(); // day/night sky, grass and chickens (Assets/Scripts/Nature/)
            gameObject.AddComponent<RocketRide>();    // the rocket to the moon (Assets/Scripts/Rocket/)
            gameObject.AddComponent<ZipRide>();       // zip lines (Assets/Scripts/ZipLine/)
            gameObject.AddComponent<ZipView>();
            gameObject.AddComponent<GraveSystem>();   // what a death leaves behind (Assets/Scripts/Player/Graves.cs)
            gameObject.AddComponent<RocketView>();
            gameObject.AddComponent<HomeLive>();      // moving parts, sounds and smoke of the furniture, sleeping (Assets/Scripts/Home/)
            gameObject.AddComponent<MapSystem>();     // minimap, M map, waypoints, home (Assets/Scripts/Map/)
            gameObject.AddComponent<SoundManager>();  // footsteps, mining, pickups, machine hum (Assets/Scripts/Audio/)
            gameObject.AddComponent<NetSession>();    // multiplayer: host a world or join a friend (Assets/Scripts/Net/)

            StartPanorama();
        }

        /// <summary>The title screen's backdrop: a world of its own in which the menu scenes play (Menu/MenuScenes.cs), or just stand still where there is no screen.</summary>
        void StartPanorama()
        {
            World.Init(MenuScenes.Seed, material);
            Player.SetDevMode(false);
            Player.Teleport(World.SpawnPoint() + Vector3.up * 28f);
            MenuScenes.Begin(this);
            Player.Health.Respawn();
            Player.Yaw = Random.Range(0f, 360f);
            Player.Frozen = true;
            Player.CameraPivot.localPosition = new Vector3(0f, 1.62f, 0f);
            Player.CameraPivot.localRotation = Quaternion.Euler(16f, 0f, 0f);
            Paused = false;
            InventoryOpen = false;
            Time.timeScale = 1f;
            UpdateCursor();
        }

        /// <summary>Enters a world from the list: restores the saved player, or starts a fresh one.</summary>
        public void OpenWorld(WorldInfo info)
        {
            Net.Role = NetRole.Offline;   // NetSession.Host switches to Host right after, when hosting
            LoadWorld(info);
            SaveSystem.Touch(info);
        }

        /// <summary>A joined friend's game enters the host's world (sent by NetServer.Welcome; never saved here).</summary>
        public void EnterRemoteWorld(SaveData d)
        {
            LoadWorld(new WorldInfo { Folder = null, Data = d });
        }

        void LoadWorld(WorldInfo info)
        {
            var d = info.Data;
            MenuScenes.End();
            Acting = null;
            Local.ClearUi();
            // Stamina usage is a per-world counter. A new host starts counting from zero.
            Local.StaminaUsed = Local.StaminaCounted = 0f;
            SharedClock.Seconds = d.worldSeconds; SharedClock.Slept = d.sleptSeconds;
            World.Init(d.seed, material, d);
            Home.Import(d.home);
            ZipLines.Import(d.zips);
            GraveSystem.Instance?.Load(d.graves);
            Sleep.Load(d);
            World.ImportEdits(d.edits);
            if (Machines.Instance != null) Machines.Instance.Import(d.machines);
            if (LiquidSystem.Instance != null) LiquidSystem.Instance.Import(d.liquidLevels, d.liquidQueue);
            MapSystem.Instance?.Load(d);
            Local.Skills.Import(d.skills);
            SetCharacter(d.look, Classes.From(d.playerClass));
            Inventory.Clear();
            System.Array.Clear(Local.Equip, 0, Local.Equip.Length);   // what is worn comes from the save below
            if (d.hasPlayer && d.items != null && d.items.Length == Inventory.Size)
            {
                Player.Teleport(SafePosition(new Vector3(d.x, d.y, d.z)));
                Player.Yaw = d.yaw;
                Player.SetDevMode(d.dev);
                Player.Food.Load(d.meals);   // first: food decides how many hearts there are
                Player.Health.Respawn();
                Player.Health.SetCurrent(d.health);
                Player.Stamina.Refill();
                d.items.CopyTo(Inventory.Slots, 0);
                if (d.equip != null && d.equip.Length == Armor.SlotCount) d.equip.CopyTo(Local.Equip, 0);
                Inventory.Migrate();   // old saves: block-only slots, and the recipe book goes in slot 0
                Inventory.Selected = Mathf.Clamp(d.selected, 0, Inventory.HotbarSize - 1);
            }
            else
            {
                Player.SetDevMode(false);
                Player.Teleport(World.SpawnPoint());
                Player.Yaw = 0f;
                Player.Food.Clear();
                Player.Health.Respawn();
                Player.Stamina.Refill();
                Inventory.GiveStarterItems();
                Classes.GiveHeadStart(Local.Class, Local.Skills);
            }

            TierProgress.Load(d);
            Research.Load(d);
            CurrentWorld = info;
            Choosing = d.choosing && Net.IsClient;
            if (Choosing && LookNetTest.PickForMe) ChooseCharacter(Appearance.Default, PlayerClass.Survivor);
            SaveFailed = false;
            InventoryOpen = false;
            SetPaused(false);
            if (d.pendingReturns?.Count > 0) hud.ReturnItems();
        }

        /// <summary>Who you are in this world: your look and your class. Your own hands take the colours of both.</summary>
        public void SetCharacter(int look, PlayerClass cls)
        {
            Local.Id = NetSession.PlayerId;
            Local.LookPacked = look;
            Local.Class = cls;
            HandColours.Set(Local.Appearance, cls);
        }

        /// <summary>The first time in a friend's world: look and class are chosen, and the host hears about it.</summary>
        public void ChooseCharacter(Appearance look, PlayerClass cls)
        {
            SetCharacter(look.Pack(), cls);
            Choosing = false;
            Player.Health.Respawn();
            NetClient.SendWho(look.Pack(), cls);
            SetPaused(false);
        }

        /// <summary>Another look, same class (the game menu).</summary>
        public void ChangeLook(Appearance look)
        {
            SetCharacter(look.Pack(), Local.Class);
            if (Net.IsClient) NetClient.SendWho(look.Pack(), Local.Class);
        }

        /// <summary>If the terrain changed since the save (new generator), lift the player out of solid ground.</summary>
        Vector3 SafePosition(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            int top = WorldSettings.Height - 3;
            for (int y = Mathf.Clamp(Mathf.FloorToInt(p.y), 0, top); y < top; y++)
            {
                if (!Solid(x, y, z) && !Solid(x, y + 1, z) && !Solid(x, y + 2, z))
                    return new Vector3(p.x, Mathf.Max(p.y, y + 0.01f), p.z);
            }
            return World.SpawnPoint();
        }

        bool Solid(int x, int y, int z)
        {
            var b = World.GetBlock(x, y, z);
            return b != BlockType.Air && b != BlockType.Water;
        }

        public void ExitToTitle()
        {
            if (!TrySave(false)) return;   // a joined friend saves nothing: the host keeps their inventory and position
            NetSession.Instance?.Stop();
            CurrentWorld = null;
            StartPanorama();
        }

        /// <summary>The session ended under us (the host left or the connection dropped): back to the title screen.</summary>
        public void SessionLost(string why)
        {
            if (!InGame) return;
            CurrentWorld = null;
            Net.Role = NetRole.Offline;
            StartPanorama();
            ShowToast(why);
        }

        public void SaveNow(bool announce = true) => TrySave(announce);

        bool TrySave(bool announce)
        {
            if (!InGame) return false;
            if (Net.IsClient) return true;
            try
            {
                hud.ReturnItems();
                SaveSystem.Save(CurrentWorld, this);
                SaveFailed = false;
                if (announce) ShowToast("Game saved");
                return true;
            }
            catch (System.Exception e)
            {
                SaveFailed = true;
                Debug.LogWarning("Save failed: " + e.Message);
                return false;
            }
        }

        public void ShowToast(string t)
        {
            if (ActingRemote) { NetServer.Instance?.SendToast(Acting, t); return; }   // the host acting for a friend: tell the friend
            Toast = t; ToastUntil = Time.unscaledTime + 2.5f;
        }

        public void Respawn()
        {
            Player.Teleport(Sleep.WakePoint() ?? World.SpawnPoint());   // beside your bed, if it still stands
            Player.Food.Clear();   // dying empties you
            Player.Health.Respawn();
            Player.Stamina.Refill();
            SetPaused(false);
        }

        public void SetDevMode(bool on) => Player.SetDevMode(on);

        /// <summary>Dev mode: F7 prints oil pool numbers, F8 / F9 / F10 put a water / oil / lava source where you look.</summary>
        /// <summary>Dev mode F5: lists the nearest goblin fort, ship crash, mineshafts and hideout (log, dungeons.txt and a toast).</summary>
        void DungeonFinder()
        {
            var p = Player.transform.position;
            string text = DungeonPlacer.FindNearby(World.Generator, Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), 60);
            var ways = World.Sites?.Dungeons.Walkways.Near(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), 6);
            if (ways != null)
            {
                Vector3Int? near = null;
                foreach (var w in ways) if (near == null || (w - p).sqrMagnitude < (near.Value - p).sqrMagnitude) near = w;
                if (near != null) text += "Cave walkways at " + near.Value.x + " " + near.Value.y + " " + near.Value.z + "\n";
            }
            if (World.Sites != null)
                foreach (bool deep in new[] { false, true })
                {
                    Vector3Int? near = null;
                    foreach (var m in World.Sites.Dungeons.Mazes.Near(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), 2, deep)) if (near == null || (m.Door - p).sqrMagnitude < (near.Value - p).sqrMagnitude) near = m.Door;
                    if (near != null) text += "Goblin maze, tier " + (deep ? 2 : 1) + ", door at " + near.Value.x + " " + (near.Value.y + 1) + " " + near.Value.z + "\n";
                }
            if (World.Sites != null)
                for (var kind = BigKind.Fortress; kind <= BigKind.Kingdom; kind++)
                {
                    var big = World.Sites.Dungeons.Big.Nearest(kind, Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), 2);
                    if (big == null) continue;
                    var door = big.At(big.V.Entrance);
                    text += (kind == BigKind.Fortress ? "Goblin fortress at " : "Dwarf kingdom at ") + door.x + " " + door.y + " " + door.z + "\n";
                }
            foreach (var b in Blindhorn.All) text += "Blindhorn at " + Mathf.FloorToInt(b.transform.position.x) + " " + Mathf.FloorToInt(b.transform.position.y) + " " + Mathf.FloorToInt(b.transform.position.z) + "\n";
            foreach (var f in LavaFrog.All) text += "Lava frog at " + f.Cell.x + " " + (f.Cell.y + 1) + " " + f.Cell.z + "\n";
            foreach (bool deep in new[] { false, true })
                if (MushroomPatches.Nearest(World.Generator, Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), deep, out var patch)) text += "Mushrooms, tier " + (deep ? 2 : 1) + ", near " + patch.x + " " + patch.y + " " + patch.z + "\n";
            Debug.Log(text);
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "dungeons.txt"), text); } catch (System.Exception) { }
            var lines = text.Split('\n');
            ShowToast(lines.Length > 1 ? lines[1].Trim() : text);
        }

        void LiquidDebugKeys()
        {
            if (Input.GetKeyDown(KeyCode.F7) && World.Generator != null)
            {
                var p = Player.transform.position;
                string stats = World.Generator.Oil.Stats(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), 2400);
                Debug.Log(stats);
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "oil-stats.txt"), stats); } catch (System.Exception) { }
                var lines = stats.Split('\n');
                ShowToast(lines.Length > 5 ? lines[4].Trim() + " / " + lines[5].Trim() : stats);
            }
            BlockType put = Input.GetKeyDown(KeyCode.F8) ? BlockType.Water : Input.GetKeyDown(KeyCode.F9) ? BlockType.Oil : Input.GetKeyDown(KeyCode.F10) ? BlockType.Lava : BlockType.Air;
            if (put == BlockType.Air || LiquidSystem.Instance == null) return;
            var eye = Player.CameraPivot;
            Vector3Int at;
            if (BlockInteraction.Raycast(World, eye.position, eye.forward, 8f, out _, out var before)) at = before;
            else { var q = eye.position + eye.forward * 4f; at = new Vector3Int(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z)); }
            LiquidSystem.Instance.PlaceSource(at.x, at.y, at.z, put);
            ShowToast(put + " source placed");
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            // In a multiplayer session the world keeps running while one player has the menu open.
            Time.timeScale = paused && !Net.Online ? 0f : 1f;
            Player.Frozen = paused || InventoryOpen || !InGame || Choosing;
            UpdateCursor();
        }

        /// <summary>Opens a panel (inventory, crafting table, a machine, the recipe book). Not while crouched (Left Ctrl):
        /// then nothing opens, so right click places the held block against a kiln or a machine.</summary>
        public void OpenScreen(UiScreen screen, BlockEntity entity)
        {
            if (ActingRemote)
            {
                // The host opened a crafting table or a machine for a friend: remember it and tell their game to show it.
                if (screen != UiScreen.None && Acting.Crouching) return;
                Acting.Screen = screen;
                Acting.OpenEntity = entity != null ? entity.Pos : default;
                NetServer.Instance?.SendOpen(Acting, screen, Acting.OpenEntity);
                return;
            }
            if (screen != UiScreen.None && Player != null && Player.Crouching) return;
            Screen = screen;
            ScreenEntity = entity;
            SetInventoryOpen(screen != UiScreen.None);
        }

        /// <summary>Dev mode: 64 cheeseburgers (fill health and food), the quantum drill, a grinder and a crank (Net/ContainerOps.cs).</summary>
        public void GiveDevKit() => ContainerOps.Run(new UiOp { Kind = UiOpKind.DevKit });

        public void SetInventoryOpen(bool open)
        {
            if (!open)
            {
                if (InGame) hud.ReturnItems();
                Screen = UiScreen.None;
                ScreenEntity = null;
            }
            else if (Screen == UiScreen.None) Screen = UiScreen.Inventory;
            InventoryOpen = open;
            Player.Frozen = Paused || open || !InGame;
            UpdateCursor();
            // A joined friend tells the host which panel is open, so crafting uses the right grid there too.
            if (Net.IsClient && InGame) ContainerOps.Run(new UiOp { Kind = UiOpKind.SetScreen, Extra = (int)Screen });
        }

        void UpdateCursor()
        {
            bool free = Paused || Dead || InventoryOpen || !InGame || Choosing;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void Update()
        {
            if (!MenuScenes.Running) cam.fieldOfView = GameSettings.Fov - SneakView.Narrower + (Player != null ? Player.DashWiden : 0f) + ZipRide.Widen;
            if (Input.GetKeyDown(Keys.Of(KeyCode.F11))) GameSettings.Fullscreen = !GameSettings.Fullscreen;
            GameMute.Enforce();

            if (!InGame) return;
            if (Net.IsAuthority) TierProgress.Watch(this);
            if (Choosing) { Player.Frozen = true; UpdateCursor(); return; }
            if (Dead)
            {
                if (InventoryOpen) SetInventoryOpen(false);   // dying shuts whatever was open
                Player.Frozen = true;
                UpdateCursor();
                return;
            }
            if (Input.GetKeyDown(GameMute.Key) && !MapSystem.TextFocused && !(InventoryOpen && ItemBook.TextFocused) && !OptionsMenu.WaitingForKey)
            {
                GameMute.Toggle();   // works paused too; typing in a text box or choosing a key does not mute
                ShowToast(GameMute.On ? "Sound off (" + Keys.Name(GameMute.Key) + " to turn it on)" : "Sound on");
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (hud.CloseOptionsOnEscape()) { }
                else if (InventoryOpen) SetInventoryOpen(false);
                else SetPaused(!Paused);
            }
            if (!Paused)
            {
                if (Input.GetKeyDown(Keys.Of(KeyCode.F1))) SetDevMode(!Player.DevMode);
                if (Input.GetKeyDown(KeyCode.F2) && Player.DevMode) GiveDevKit();
                if (Player.DevMode && Net.IsAuthority) LiquidDebugKeys();   // F7 oil numbers, F8 water, F9 oil, F10 lava at the cursor
                if (Player.DevMode && Input.GetKeyDown(KeyCode.F5) && World.Generator != null) DungeonFinder();   // F5 nearest dungeons
                bool typing = MapSystem.TextFocused || (InventoryOpen && ItemBook.TextFocused);   // a text box has the keyboard
                if (Input.GetKeyDown(Keys.Of(KeyCode.E)) && !typing && (InventoryOpen || !Player.Crouching)) SetInventoryOpen(!InventoryOpen);   // crouched: no screen opens
                if (Input.GetKeyDown(Keys.Of(KeyCode.M)) && !typing)   // the map (Assets/Scripts/Map/)
                {
                    if (Screen == UiScreen.Map) SetInventoryOpen(false);
                    else if (!InventoryOpen) OpenScreen(UiScreen.Map, null);
                }
                for (int i = 0; i < Inventory.HotbarSize; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) && !typing && !InventoryOpen) Inventory.Selected = i;
                float wheel = Input.GetAxis("Mouse ScrollWheel");
                if (InventoryOpen) { }   // the active panel owns the wheel
                else if (wheel > 0f) Inventory.Scroll(-1);
                else if (wheel < 0f) Inventory.Scroll(1);
                if (!InventoryOpen && Cursor.lockState != CursorLockMode.Locked) UpdateCursor();
            }
        }

        void LateUpdate()
        {
            // The local player's pose, for the network (sent to the host, or by the host to everyone).
            if (!InGame) return;
            Local.Position = Player.transform.position;
            Local.Yaw = Player.Yaw;
            Local.Pitch = Player.Pitch;
            Local.Crouching = Player.Crouching;
            Local.DevMode = Player.DevMode;
            Local.Sprinting = Player.Sprinting;
            Local.Swinging = hands != null && hands.SwingTimer > 0f;
            Local.Health = Player.Health.Current;
            System.Array.Copy(Player.Food.Meals, Local.Meals, Meals.Slots);
            Local.Drill = DrillModes.Current;
            Local.Dead = Dead;
            Local.Ride = ZipRide.State;
            Local.Thrusting = Player.Thrusting;
            if (Net.IsAuthority && InGame) Packs.Tick(Local, Time.deltaTime);   // a joined game's host does this for it
            if (Net.IsAuthority && (!Paused || Net.Online)) SharedClock.Seconds += Time.deltaTime;   // a paused host keeps the world going for friends
        }

        void OnApplicationQuit() { SaveNow(false); NetSession.Instance?.Stop(); GameSettings.Save(); }
    }
}
