using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Sets the whole game up at runtime (world, player, camera, HUD), so an empty scene is enough.
    /// Keys: WASD move, Space jump, Shift sprint, F1 dev mode (fly), Esc menu.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public VoxelWorld World { get; private set; }
        public PlayerController Player { get; private set; }
        public bool Paused { get; private set; }
        public bool Dead => Player != null && Player.Health.IsDead;

        Material material;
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

            var shader = Resources.Load<Shader>("VoxelUnlit");
            material = new Material(shader) { mainTexture = BlockAtlas.Create() };

            World = new GameObject("World").AddComponent<VoxelWorld>();

            var playerObj = new GameObject("Player");
            Player = playerObj.AddComponent<PlayerController>();
            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(playerObj.transform, false);
            Player.CameraPivot = pivot;
            World.SetViewer(playerObj.transform);

            var cam = Camera.main;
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
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            float view = WorldSettings.RenderDistanceChunks * WorldSettings.ChunkSize;
            cam.farClipPlane = view * 1.6f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = view * 0.55f;
            RenderSettings.fogEndDistance = view * 0.97f;

            gameObject.AddComponent<GameHud>();

            StartWorld(new System.Random().Next(1, int.MaxValue));
            SetPaused(false);
        }

        public void StartWorld(int seed)
        {
            World.Init(seed, material);
            Player.Teleport(World.SpawnPoint());
            Player.Health.Respawn();
            Player.Frozen = false;
        }

        public void Respawn()
        {
            Player.Teleport(World.SpawnPoint());
            Player.Health.Respawn();
            SetPaused(false);
        }

        public void SetDevMode(bool on) => Player.SetDevMode(on);

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            Player.Frozen = paused;
            UpdateCursor();
        }

        void UpdateCursor()
        {
            bool free = Paused || Dead;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        void Update()
        {
            if (Dead)
            {
                Player.Frozen = true;
                UpdateCursor();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) SetPaused(!Paused);
            if (!Paused && Input.GetKeyDown(KeyCode.F1)) SetDevMode(!Player.DevMode);
            if (!Paused && Cursor.lockState != CursorLockMode.Locked) UpdateCursor();
        }
    }
}
