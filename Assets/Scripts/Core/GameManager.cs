using UnityEngine;

namespace Autonomia
{
    /// <summary>Which full-screen panel is open (all of them free the mouse and freeze the player).</summary>
    public enum UiScreen { None, Inventory, CraftingTable, Machine, RecipeBook, Map }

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
        public Inventory Inventory { get; } = new Inventory();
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

        Material material;
        Camera cam;
        GameHud hud;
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
            float view = WorldSettings.RenderDistanceChunks * WorldSettings.ChunkSize;
            cam.farClipPlane = view * 1.6f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = view * 0.55f;
            RenderSettings.fogEndDistance = view * 0.97f;

            playerObj.AddComponent<BlockInteraction>();
            playerObj.AddComponent<DrillView>();
            playerObj.AddComponent<ToolView>();     // two-handed pickaxe and axes, with a heavy swing
            playerObj.AddComponent<BreakEffects>();   // first-person hand, cracks and chips while breaking

            hud = gameObject.AddComponent<GameHud>();
            gameObject.AddComponent<GoblinSpawner>();   // goblins in caves and on the surface at night (Assets/Scripts/Combat/)
            gameObject.AddComponent<CombatHud>();
            if (SmokeTest.Requested) gameObject.AddComponent<SmokeTest>();   // automatic check of the built game (-smoketest)
            gameObject.AddComponent<Machines>();   // crates, kilns, generators, furnaces, batteries, solar (Assets/Scripts/Machines/)
            gameObject.AddComponent<LiquidSystem>();  // flowing water, oil and lava, fire (Assets/Scripts/Liquids/)
            gameObject.AddComponent<LightSystem>();   // torches, lanterns, helmet lamp (Assets/Scripts/Lighting/)
            gameObject.AddComponent<WeatherSystem>(); // rain, dry thunderstorm, fog (Assets/Scripts/Weather/)
            gameObject.AddComponent<NatureManager>(); // day/night sky, grass and chickens (Assets/Scripts/Nature/)
            gameObject.AddComponent<MapSystem>();     // minimap, M map, waypoints, home (Assets/Scripts/Map/)
            gameObject.AddComponent<SoundManager>();  // footsteps, mining, pickups, machine hum (Assets/Scripts/Audio/)

            StartPanorama();
        }

        /// <summary>Title screen backdrop: a random world seen from the air, turning slowly.</summary>
        void StartPanorama()
        {
            World.Init(new System.Random().Next(1, int.MaxValue), material);
            Player.SetDevMode(false);
            Player.Teleport(World.SpawnPoint() + Vector3.up * 28f);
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
            var d = info.Data;
            World.Init(d.seed, material, d);
            World.ImportEdits(d.edits);
            if (Machines.Instance != null) Machines.Instance.Import(d.machines);
            if (LiquidSystem.Instance != null) LiquidSystem.Instance.Import(d.liquidLevels, d.liquidQueue);
            MapSystem.Instance?.Load(d);
            Inventory.Clear();
            if (d.hasPlayer && d.items != null && d.items.Length == Inventory.Size)
            {
                Player.Teleport(SafePosition(new Vector3(d.x, d.y, d.z)));
                Player.Yaw = d.yaw;
                Player.SetDevMode(d.dev);
                Player.Health.Respawn();
                Player.Health.SetCurrent(d.health);
                Player.Hunger.Set(d.hunger);
                d.items.CopyTo(Inventory.Slots, 0);
                Inventory.Migrate();   // old saves: block-only slots, and the recipe book goes in slot 0
                Inventory.Selected = Mathf.Clamp(d.selected, 0, Inventory.HotbarSize - 1);
            }
            else
            {
                Player.SetDevMode(false);
                Player.Teleport(World.SpawnPoint());
                Player.Yaw = 0f;
                Player.Health.Respawn();
                Player.Hunger.Set(PlayerHunger.Max);
                Inventory.GiveStarterItems();
            }
            CurrentWorld = info;
            SaveFailed = false;
            InventoryOpen = false;
            SaveSystem.Touch(info);
            SetPaused(false);
            if (d.pendingReturns?.Count > 0) hud.ReturnItems();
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
            if (!TrySave(false)) return;
            CurrentWorld = null;
            StartPanorama();
        }

        public void SaveNow(bool announce = true) => TrySave(announce);

        bool TrySave(bool announce)
        {
            if (!InGame) return false;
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

        public void ShowToast(string t) { Toast = t; ToastUntil = Time.unscaledTime + 2.5f; }

        public void Respawn()
        {
            Player.Teleport(World.SpawnPoint());
            Player.Health.Respawn();
            Player.Hunger.Set(PlayerHunger.Max);
            SetPaused(false);
        }

        public void SetDevMode(bool on) => Player.SetDevMode(on);

        /// <summary>Dev mode: F7 prints oil pool numbers, F8 / F9 / F10 put a water / oil / lava source where you look.</summary>
        /// <summary>Dev mode F5: lists the nearest goblin fort, ship crash, mineshafts and hideout (log, dungeons.txt and a toast).</summary>
        void DungeonFinder()
        {
            var p = Player.transform.position;
            string text = DungeonPlacer.FindNearby(World.Generator, Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), 60);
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
            Time.timeScale = paused ? 0f : 1f;
            Player.Frozen = paused || InventoryOpen || !InGame;
            UpdateCursor();
        }

        /// <summary>Opens a panel (inventory, crafting table, a machine, the recipe book). Not while crouched (Left Ctrl):
        /// then nothing opens, so right click places the held block against a kiln or a machine.</summary>
        public void OpenScreen(UiScreen screen, BlockEntity entity)
        {
            if (screen != UiScreen.None && Player != null && Player.Crouching) return;
            Screen = screen;
            ScreenEntity = entity;
            SetInventoryOpen(screen != UiScreen.None);
        }

        /// <summary>Dev mode: 64 cheeseburgers (fill health and food) and the quantum drill.</summary>
        public void GiveDevKit()
        {
            Inventory.Add(ItemId.Cheeseburger, 64);
            Inventory.Add(ItemId.QuantumDrill, 1);
            Inventory.Add(BlockType.Grinder, 1);   // turned by a crank on top (Machines/Processing.cs)
            Inventory.Add(BlockType.Crank, 1);
            ShowToast("Dev kit: 64 cheeseburgers and a quantum drill");
        }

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
        }

        void UpdateCursor()
        {
            bool free = Paused || Dead || InventoryOpen || !InGame;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void Update()
        {
            cam.fieldOfView = GameSettings.Fov;
            if (Input.GetKeyDown(KeyCode.F11)) GameSettings.Fullscreen = !GameSettings.Fullscreen;

            if (!InGame)
            {
                Player.Yaw += Time.deltaTime * 4f;   // slow turn behind the menu
                Player.transform.rotation = Quaternion.Euler(0f, Player.Yaw, 0f);
                return;
            }
            if (Dead)
            {
                Player.Frozen = true;
                UpdateCursor();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (hud.CloseOptionsOnEscape()) { }
                else if (InventoryOpen) SetInventoryOpen(false);
                else SetPaused(!Paused);
            }
            if (!Paused)
            {
                if (Input.GetKeyDown(KeyCode.F1)) SetDevMode(!Player.DevMode);
                if (Input.GetKeyDown(KeyCode.F2) && Player.DevMode) GiveDevKit();
                if (Player.DevMode) LiquidDebugKeys();   // F7 oil numbers, F8 water, F9 oil, F10 lava at the cursor
                if (Player.DevMode && Input.GetKeyDown(KeyCode.F5) && World.Generator != null) DungeonFinder();   // F5 nearest dungeons
                bool typing = MapSystem.TextFocused || (InventoryOpen && ItemBook.TextFocused);   // a text box has the keyboard
                if (Input.GetKeyDown(KeyCode.E) && !typing && (InventoryOpen || !Player.Crouching)) SetInventoryOpen(!InventoryOpen);   // crouched: no screen opens
                if (Input.GetKeyDown(KeyCode.M) && !typing)   // the map (Assets/Scripts/Map/)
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

        void OnApplicationQuit() { SaveNow(false); GameSettings.Save(); }
    }
}
