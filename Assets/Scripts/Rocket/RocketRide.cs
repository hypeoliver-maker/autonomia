using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// You in the rocket, on your own game: getting in, the countdown, the flight up, the moon (or Earth) and the landing.
    /// Right click gets in, Space launches, Left Shift gets out. While you fly nothing can hurt you, and a save made then puts you
    /// next to the rocket where it is going to land (Rockets.Launch has already moved it there).
    /// </summary>
    public sealed class RocketRide : MonoBehaviour
    {
        enum Phase { None, Seated, Countdown, Asking, Up, Across, Down }

        public static RocketRide Instance { get; private set; }
        static Phase phase;
        public static bool Riding => phase != Phase.None;
        /// <summary>In the air: the rocket is no longer (or not yet) standing where it was.</summary>
        public static bool Flying => phase >= Phase.Up;
        /// <summary>For friends: 0 not in a rocket, 1 sitting in a standing one, 2 flying.</summary>
        public static byte State => (byte)(phase == Phase.None ? 0 : Flying ? 2 : 1);

        const float CountSeconds = 3f, Thrust = 13f, UpSeconds = 10.5f, FadeSeconds = 1.6f, DownFrom = 240f, DownSeconds = 10f;

        GameManager gm;
        Vector3Int foot, goal;       // the rocket's base block now, and where it will be
        float clock, black, speed, puff;
        GameObject ship;
        AudioSource roar;
        ParticleSystem smoke;
        readonly System.Random rng = new System.Random();

        /// <summary>Test hooks: keys pressed by a script, and a faster flight.</summary>
        public static bool TestLaunch, TestLeave;

        void Awake() { Instance = this; gm = GetComponent<GameManager>(); phase = Phase.None; }

        /// <summary>Where a save puts you: beside the landing place while you fly, beside the rocket while you sit in it, else null.</summary>
        public static Vector3? SavePosition => Riding && VoxelWorld.Instance != null ? Rockets.Beside(VoxelWorld.Instance, Flying ? Instance.goal : Instance.foot) : (Vector3?)null;

        /// <summary>Right click on a rocket.</summary>
        public void Board(VoxelWorld world, Vector3Int cell)
        {
            if (Riding || gm.Dead || !Rockets.BaseOf(world, cell, out var f)) return;
            foreach (var a in RemoteAvatar.All)
                if (a.Ride != 0 && Mathf.Abs(a.transform.position.x - f.x - 0.5f) < 1f && Mathf.Abs(a.transform.position.z - f.z - 0.5f) < 1f) { gm.ShowToast(a.DisplayName + " is in this rocket"); return; }
            foot = f; phase = Phase.Seated; clock = 0f;
            gm.Player.Sit(Seat(foot));
            Sfx.Place(BlockType.Rocket, foot + Vector3.one * 0.5f);
            gm.ShowToast("Space: launch    Left Shift: get out");
        }

        static Vector3 Seat(Vector3Int f) => new Vector3(f.x + 0.5f, f.y + 0.02f, f.z + 0.5f);

        /// <summary>Stops the ride where it is (death, teleport, a world closed): you are just not in it any more.</summary>
        public void Cancel()
        {
            if (!Riding) return;
            bool told = Flying;
            phase = Phase.None; black = 0f;
            if (ship != null) Destroy(ship);
            if (roar != null) roar.Stop();
            if (told && Net.IsClient && gm.InGame) NetClient.SendAct(ActKind.RocketLanded, goal, goal, false);
        }

        void GetOut()
        {
            var at = Rockets.Beside(VoxelWorld.Instance, foot);
            phase = Phase.None;
            gm.Player.Teleport(at);
        }

        void Update()
        {
            if (black > 0f && !Flying) black = Mathf.Max(0f, black - Time.deltaTime);
            if (!Riding) return;
            var world = VoxelWorld.Instance;
            if (!gm.InGame || world == null) { phase = Phase.None; black = 0f; if (ship != null) Destroy(ship); if (roar != null) roar.Stop(); return; }
            if (gm.Dead) { Cancel(); return; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            bool keys = !gm.Paused && !gm.InventoryOpen;
            clock += dt;
            var pos = gm.Player.transform.position;
            switch (phase)
            {
                case Phase.Seated:
                case Phase.Countdown:
                case Phase.Asking when !Arrived(world):
                    if (world.GetBlock(foot.x, foot.y, foot.z) != BlockType.Rocket && phase != Phase.Asking)
                    {
                        gm.ShowToast("The rocket was taken down");
                        GetOut();
                        break;
                    }
                    if (phase == Phase.Asking)
                    {
                        // The host says no by not moving it (it has sent the reason as a message).
                        if (clock > 5f) { phase = Phase.Seated; if (roar != null) roar.Stop(); }
                        break;
                    }
                    if (keys && (Input.GetKeyDown(Keys.Of(KeyCode.LeftShift)) || TestLeave)) { TestLeave = false; if (roar != null) roar.Stop(); GetOut(); break; }
                    if (phase == Phase.Seated && keys && (Input.GetKeyDown(Keys.Of(KeyCode.Space)) || TestLaunch))
                    {
                        TestLaunch = false;
                        string why = Rockets.CannotLaunch(world, foot);
                        if (why != null) { gm.ShowToast(why); break; }
                        phase = Phase.Countdown; clock = 0f;
                        Sound();
                    }
                    if (phase == Phase.Countdown)
                    {
                        int left = Mathf.CeilToInt(CountSeconds - clock);
                        if (left > 0) gm.ShowToast(left.ToString());
                        Smoke(new Vector3(foot.x + 0.5f, foot.y + 0.2f, foot.z + 0.5f), 0.5f * clock / CountSeconds, dt);
                        if (clock >= CountSeconds) Ignite(world);
                    }
                    break;
                case Phase.Asking:
                    LiftOff();
                    break;
                case Phase.Up:
                    speed += Thrust * Mathf.Clamp01(clock * 0.6f) * dt;
                    pos.y += speed * dt;
                    gm.Player.Sit(pos);
                    black = Mathf.Clamp01((clock - (UpSeconds - FadeSeconds)) / FadeSeconds);
                    if (clock < UpSeconds) break;
                    phase = Phase.Across; clock = 0f;
                    gm.Player.Sit(Seat(goal) + Vector3.up * DownFrom);
                    break;
                case Phase.Across:
                    black = 1f;
                    // Wait in the dark until the ground below is there.
                    if (clock < 1.2f || clock < 20f && !Ready(world)) break;
                    phase = Phase.Down; clock = 0f;
                    break;
                case Phase.Down:
                    black = Mathf.Max(0f, black - dt / 1.2f);
                    float k = Mathf.Clamp01(clock / DownSeconds);
                    gm.Player.Sit(Seat(goal) + Vector3.up * DownFrom * (1f - k) * (1f - k));
                    if (k < 1f) break;
                    foot = goal; phase = Phase.Seated; clock = 0f;
                    if (ship != null) Destroy(ship);
                    if (Net.IsClient) NetClient.SendAct(ActKind.RocketLanded, goal, goal, false);
                    Sfx.Place(BlockType.Rocket, foot + Vector3.one * 0.5f);
                    gm.ShowToast(Moon.Contains(foot.x, foot.z) ? "The moon. Left Shift: get out" : "Home again. Left Shift: get out");
                    break;
            }
            Effects(dt);
        }

        void Ignite(VoxelWorld world)
        {
            string why = Rockets.CannotLaunch(world, foot);
            bool toMoon = !Moon.Contains(foot.x, foot.z);
            var land = why == null ? Rockets.FindLanding(world, toMoon, rng) : null;
            if (why == null && land == null) why = "No place to land";
            if (why == null)
            {
                goal = land.Value;
                if (toMoon) Rockets.LastPad = foot;
                phase = Phase.Asking; clock = 0f;
                if (Net.IsClient) { NetClient.SendAct(ActKind.RocketLaunch, foot, goal, false); return; }
                if (Rockets.Launch(world, foot, goal, out why)) { LiftOff(); return; }
            }
            gm.ShowToast(why);
            phase = Phase.Seated;
            if (roar != null) roar.Stop();
        }

        /// <summary>A joined game: the host has moved the rocket.</summary>
        bool Arrived(VoxelWorld world) => phase == Phase.Asking && world.GetBlock(foot.x, foot.y, foot.z) != BlockType.Rocket && world.GetBlock(goal.x, goal.y, goal.z) == BlockType.Rocket;

        void LiftOff()
        {
            phase = Phase.Up; clock = 0f; speed = 0f;
            if (ship != null) Destroy(ship);
            ship = RocketView.Build("Your rocket");
        }

        static bool Ready(VoxelWorld world)
        {
            var p = Instance.goal;
            for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                    if (!world.IsLoaded(p.x / Chunk.S + x, p.z / Chunk.S + z)) return false;
            return true;
        }

        // ---- seeing and hearing it ----------------------------------------------------------------------------

        void Effects(float dt)
        {
            float power = phase == Phase.Countdown ? 0.25f + 0.5f * clock / CountSeconds : phase == Phase.Asking || phase == Phase.Up ? 1f : phase == Phase.Down ? 0.35f + 0.65f * clock / DownSeconds : 0f;
            bool stopped = gm.Paused && !Net.Online;
            if (roar != null)
            {
                bool space = phase == Phase.Across || Look.MoonSky;
                roar.volume = Mathf.MoveTowards(roar.volume, stopped ? 0f : power * (phase == Phase.Up ? Mathf.Clamp01(1.4f - clock / UpSeconds) : 1f) * (space ? 0.25f : 0.8f), Time.unscaledDeltaTime * 2f);
                roar.pitch = 0.75f + 0.35f * power;
                if (power <= 0f && roar.volume <= 0.001f && roar.isPlaying) roar.Stop();
            }
            if (ship == null) return;
            var p = gm.Player.transform.position;
            ship.transform.position = p + (phase == Phase.Up ? Random.insideUnitSphere * 0.03f : Vector3.zero);
            RocketView.Burn(ship, phase == Phase.Across ? 0f : power);
            if (phase == Phase.Up || phase == Phase.Down) Smoke(p, phase == Phase.Down ? 0.35f : 1f, dt);
        }

        void Sound()
        {
            if (roar == null)
            {
                roar = gameObject.AddComponent<AudioSource>();
                roar.clip = NatureSounds.RocketLoop(); roar.loop = true; roar.playOnAwake = false; roar.spatialBlend = 0f;
            }
            roar.volume = 0f; roar.Play();
        }

        void Smoke(Vector3 at, float amount, float dt)
        {
            if (smoke == null)
            {
                var go = new GameObject("Rocket smoke");
                go.transform.SetParent(transform, false);
                smoke = go.AddComponent<ParticleSystem>();
                smoke.Stop();
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f); main.startSpeed = 0f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 900;
                var em = smoke.emission; em.enabled = false;
                var size = smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));
                var col = smoke.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.75f, 0.4f), 0f), new GradientColorKey(new Color(0.80f, 0.80f, 0.82f), 0.12f), new GradientColorKey(new Color(0.55f, 0.55f, 0.58f), 1f) },
                    new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var pr = go.GetComponent<ParticleSystemRenderer>();
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                smoke.Play();
            }
            for (puff += amount * 90f * dt * GameSettings.Particles; puff >= 1f; puff -= 1f)
            {
                var side = Random.insideUnitCircle;
                smoke.Emit(new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(side.x * 0.3f, -0.2f, side.y * 0.3f),
                    velocity = new Vector3(side.x * 2.6f, -1.5f - Random.value * 2f, side.y * 2.6f),
                    startSize = 0.7f + Random.value * 0.9f,
                }, 1);
            }
        }

        /// <summary>The camera hangs behind the rocket and turns with your mouse (after PlayerController).</summary>
        void LateUpdate()
        {
            if (!Riding || gm.Player.CameraPivot == null || VoxelWorld.Instance == null) return;
            var world = VoxelWorld.Instance;
            var pivot = gm.Player.CameraPivot;
            Vector3 mid = gm.Player.transform.position + Vector3.up * 3f, back = -pivot.forward;
            float d = 0.5f;
            for (; d < 9f; d += 0.25f)
            {
                var q = mid + back * (d + 0.5f);
                if (d > 1f && BlockInfo.IsSolid(world.GetBlock(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z)))) break;
            }
            pivot.position = mid + back * d;
            if (phase == Phase.Up && clock < 5f) pivot.position += Random.insideUnitSphere * 0.05f * (1f - clock / 5f);
        }

        void OnGUI()
        {
            if (black <= 0f || Event.current.type != EventType.Repaint) return;
            GUI.depth = 50;
            GUI.color = new Color(0f, 0f, 0f, black);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
