using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// You on the zip line, on your own game. Right click an anchor (or the cable itself) to grab hold: you gather speed, glide
    /// down, slow down softly before the far anchor and step off. Space lets go with your speed, Left Ctrl brakes. A cable that
    /// goes on from the far anchor is taken without stopping. Where you are is sent to friends with your pose, like walking.
    /// </summary>
    public sealed class ZipRide : MonoBehaviour
    {
        public static ZipRide Instance { get; private set; }
        public static bool Riding { get; private set; }
        /// <summary>For friends (with the rocket's 1 and 2): 3 = hanging from a zip line.</summary>
        public static byte State => Riding ? (byte)3 : RocketRide.State;
        /// <summary>Degrees added to the view, and the sway of your head.</summary>
        public static float Widen { get; private set; }
        public static float Roll { get; private set; }
        /// <summary>Where on the cable you hang, the way you go, and how fast.</summary>
        public static Vector3 Cable { get; private set; }
        public static Vector3 Along { get; private set; }
        public static float Speed { get; private set; }

        /// <summary>Test hooks: keys held by a script.</summary>
        public static bool TestJump, TestBrake;

        GameManager gm;
        Vector3Int from, to;
        float s, clock, blend, landed;
        bool landing;
        Vector3 blendFrom, landFrom, landTo;
        AudioSource run;
        AudioClip clank, thunk;

        void Awake() { Instance = this; gm = GetComponent<GameManager>(); Riding = false; Widen = Roll = Speed = 0f; }

        /// <summary>A right click: on an anchor, or on the cable itself with nothing to build in your hand. True if it was used.</summary>
        public bool TryGrab(VoxelWorld world, Vector3 origin, Vector3 dir, bool hitBlock, Vector3Int cell, float blockDist)
        {
            if (Riding || gm.Dead || gm.Player.Crouching || gm.Player.Seated) return false;
            ushort held = gm.Inventory.SelectedId;
            if (hitBlock && ZipLines.IsAnchor(cell))
            {
                if (ZipLines.IsAnchorItem(held)) return false;   // that starts or ends a cable (Home/HomeActions.cs)
                if (ZipLines.CountAt(cell) == 0) { gm.ShowToast("No cable yet: place a second anchor to string one"); return true; }
                var best = cell;
                float most = float.MinValue;
                foreach (var l in ZipLines.All)
                {
                    if (!l.At(cell)) continue;
                    var other = l.Other(cell);
                    float like = Vector3.Dot(dir, (ZipLines.Point(other) - ZipLines.Point(cell)).normalized);
                    if (like > most) { most = like; best = other; }
                }
                Board(cell, best, 0f);
                return true;
            }
            if (gm.Inventory.SelectedBlock != BlockType.Air || HomeBlocks.OfItem(held) != null) return false;   // building next to a cable
            float near = 0.35f, at = 0f;
            bool found = false;
            ZipLines.Line line = default;
            foreach (var l in ZipLines.All)
            {
                var a = ZipLines.Point(l.A);
                var v = ZipLines.Point(l.B) - a;
                float length = v.magnitude;
                v /= length;
                // the closest points of your look and the cable
                var w = origin - a;
                float b = Vector3.Dot(dir, v), d = Vector3.Dot(dir, w), e = Vector3.Dot(v, w), k = 1f - b * b;
                float t = Mathf.Clamp(k < 1e-4f ? e : (e - b * d) / k, 0f, length);
                float u = Mathf.Clamp(t * b - d, 0f, BlockInteraction.Reach);
                float gap = Vector3.Distance(origin + dir * u, a + v * t);
                if (gap >= near || hitBlock && u > blockDist + 0.6f) continue;
                near = gap; at = t; line = l; found = true;
            }
            if (!found) return false;
            {
                var a = ZipLines.Point(line.A);
                var v = ZipLines.Point(line.B) - a;
                float length = v.magnitude, facing = Vector3.Dot(dir, v / length);
                bool toB = facing > 0.25f || facing > -0.25f && v.y < 0f;   // the way you look, else down
                if (toB && length - at < 1.5f) toB = false;
                else if (!toB && at < 1.5f) toB = true;
                if (toB) Board(line.A, line.B, at); else Board(line.B, line.A, length - at);
            }
            return true;
        }

        /// <summary>Takes hold of the cable from a to b, start blocks along it.</summary>
        public void Board(Vector3Int a, Vector3Int b, float start)
        {
            from = a; to = b; s = start;
            Riding = true; landing = false;
            clock = 0f; blend = 0f; Speed = 0f;
            blendFrom = gm.Player.transform.position;
            Along = (ZipLines.Point(b) - ZipLines.Point(a)).normalized;
            Cable = ZipLines.Point(a) + Along * s;
            Ready();
            SoundManager.Instance?.PlayClip(clank, 0.6f, SoundGroup.Player);
        }

        /// <summary>Off the cable where you are, without a sound (death, a teleport, a world closed).</summary>
        public void Cancel()
        {
            Riding = false; landing = false; Speed = 0f;
        }

        /// <summary>A cable that goes on from the far anchor, not too sharp a turn.</summary>
        bool Onwards(Vector3 way, out Vector3Int next)
        {
            next = default;
            float most = -0.2f;
            bool any = false;
            foreach (var l in ZipLines.All)
            {
                if (!l.At(to) || l.At(from)) continue;
                var other = l.Other(to);
                float like = Vector3.Dot(way, (ZipLines.Point(other) - ZipLines.Point(to)).normalized);
                if (like > most) { most = like; next = other; any = true; }
            }
            return any;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            var world = VoxelWorld.Instance;
            if (Riding && (!gm.InGame || world == null || gm.Dead)) Cancel();
            if (Riding) Glide(world, dt);
            float fast = Riding ? Mathf.Clamp01((Speed - 4f) / (ZipSettings.SteepSpeed - 4f)) : 0f;
            Widen = Mathf.MoveTowards(Widen, fast * ZipSettings.Widen, 28f * dt);
            Roll = Mathf.MoveTowards(Roll, fast * (Mathf.Sin(clock * 2.1f) * 1.1f + Mathf.Sin(clock * 19f) * 0.12f), 12f * dt);
            Sound(dt);
        }

        void Glide(VoxelWorld world, float dt)
        {
            var player = gm.Player;
            clock += dt;
            if (landing)
            {
                landed += dt / 0.28f;
                player.Carry(Vector3.Lerp(landFrom, landTo, Mathf.SmoothStep(0f, 1f, landed)));
                Speed = 0f;
                if (landed >= 1f) Cancel();
                return;
            }
            if (!ZipLines.Joined(from, to)) { LetGo(world, "The cable is gone"); return; }
            bool keys = !gm.Paused && !gm.InventoryOpen;
            if (TestJump || keys && Input.GetKeyDown(Keys.Of(KeyCode.Space))) { TestJump = false; LetGo(world, null); return; }
            bool brake = TestBrake || keys && Input.GetKey(Keys.Of(PlayerController.CrouchKey));

            var a = ZipLines.Point(from);
            var v = ZipLines.Point(to) - a;
            float length = v.magnitude;
            var way = v / length;
            float slope = -way.y;
            float top = slope > 0.08f ? Mathf.Lerp(ZipSettings.SlopeSpeed, ZipSettings.SteepSpeed, (slope - 0.08f) / 0.65f)
                : slope < -0.08f ? ZipSettings.ClimbSpeed : ZipSettings.FlatSpeed;
            float pull = slope > 0.08f ? ZipSettings.PullAway + ZipSettings.SlopePull * slope : ZipSettings.MotorPull;
            bool more = Onwards(way, out var next);
            float want = brake ? ZipSettings.BrakedSpeed : top;
            float speed = Mathf.MoveTowards(Speed, want, (Speed > want ? ZipSettings.Braking : pull * Mathf.SmoothStep(0.35f, 1f, clock / 0.7f)) * dt);
            // slow down softly so that you arrive at walking pace
            if (!more) speed = Mathf.Min(speed, Mathf.Sqrt(2f * ZipSettings.Braking * Mathf.Max(0f, length - s)) + ZipSettings.CreepSpeed);
            Speed = speed;
            s += speed * dt;
            if (s >= length)
            {
                if (more && !brake)
                {
                    s -= length;
                    from = to; to = next;
                    a = ZipLines.Point(from);
                    way = (ZipLines.Point(to) - a).normalized;
                    SoundManager.Instance?.PlayClip(clank, 0.35f, SoundGroup.Player);
                }
                else { s = length; landing = true; }
            }
            Cable = a + way * s;
            Along = way;
            var hang = Cable + Vector3.down * ZipSettings.Hang;
            if (blend < 1f)
            {
                blend += dt / 0.32f;
                hang = Vector3.Lerp(blendFrom, hang, Mathf.SmoothStep(0f, 1f, blend));
            }
            player.Carry(hang);
            if (landing)
            {
                landed = 0f;
                landFrom = hang;
                landTo = to + new Vector3(0.5f, 0.02f, 0.5f);
                SoundManager.Instance?.PlayClip(thunk, 0.7f, SoundGroup.Player);
                return;
            }
            // somebody built across the way since it was strung
            float gone = (Cable - ZipLines.Point(from)).magnitude, left = (ZipLines.Point(to) - Cable).magnitude;
            if (blend >= 1f && gone > 0.6f && left > 1.5f && ZipLines.Blocked(world, Cable + way * 0.6f, way)) LetGo(world, "Something is in the way");
        }

        /// <summary>Lets go here: you keep your speed and drop.</summary>
        void LetGo(VoxelWorld world, string why)
        {
            var player = gm.Player;
            float speed = Mathf.Min(Speed, 14f);
            var way = Along;
            Cancel();
            var p = player.transform.position;
            // hanging, your feet may be in the edge of a step: up to where there is room
            for (int i = 0; i < 14 && Inside(world, p); i++) p.y += 0.1f;
            player.Carry(p);
            player.Fling(way * speed * 0.8f + Vector3.up * (why == null ? 5f : 1f));
            Sfx.Dash();
            if (why != null) gm.ShowToast(why);
        }

        static bool Inside(VoxelWorld world, Vector3 feet)
        {
            foreach (float h in new[] { 0.05f, 0.9f, 1.7f })
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        if (ZipLines.SolidAt(world, feet + new Vector3(x * 0.3f, h, z * 0.3f))) return true;
            return false;
        }

        // ---- sound ----

        const int Rate = 22050;

        void Ready()
        {
            if (run != null) return;
            var rng = new System.Random(31);
            float Noise() => (float)rng.NextDouble() * 2f - 1f;
            // wheels on steel and air rushing by, two seconds that join up with themselves
            var d = new float[Rate * 2];
            float low = 0f, mid = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                low += (Noise() - low) * 0.035f;
                mid += (Noise() - mid) * 0.22f;
                float tick = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 11f)), 18f);
                float whine = Mathf.Sin(t * Mathf.PI * 2f * 310f) * 0.05f + Mathf.Sin(t * Mathf.PI * 2f * 467f) * 0.03f;
                d[i] = low * 1.7f + (mid - low) * 0.35f + whine + tick * mid * 0.5f;
            }
            const int Join = Rate / 10;
            for (int i = 0; i < Join; i++) d[d.Length - Join + i] = Mathf.Lerp(d[d.Length - Join + i], d[i], i / (float)Join);
            run = gameObject.AddComponent<AudioSource>();
            run.clip = Clip("Zip run", d);
            run.loop = true; run.playOnAwake = false; run.spatialBlend = 0f; run.volume = 0f;
            clank = Clip("Zip grab", Ring(Noise, 0.22f, new[] { 620f, 1180f, 2050f }, 22f));
            thunk = Clip("Zip stop", Ring(Noise, 0.28f, new[] { 95f, 240f, 710f }, 16f));
        }

        static float[] Ring(System.Func<float> noise, float seconds, float[] notes, float fade)
        {
            var d = new float[(int)(Rate * seconds)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, x = 0f;
                foreach (float f in notes) x += Mathf.Sin(t * Mathf.PI * 2f * f) / notes.Length;
                d[i] = (x + noise() * Mathf.Exp(-t * 120f) * 0.7f) * Mathf.Exp(-t * fade) * 0.7f;
            }
            return d;
        }

        static AudioClip Clip(string name, float[] d)
        {
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        void Sound(float dt)
        {
            if (run == null) return;
            float want = Riding && !landing && !gm.Paused ? Mathf.Clamp01(Speed / ZipSettings.SteepSpeed) * 0.75f * GameSettings.Volume(SoundGroup.Player) : 0f;
            run.volume = Mathf.MoveTowards(run.volume, want, 2.2f * Time.unscaledDeltaTime);
            run.pitch = 0.65f + Speed / ZipSettings.SteepSpeed * 0.8f;
            if (want > 0f && !run.isPlaying) run.Play();
            else if (want <= 0f && run.volume <= 0.001f && run.isPlaying) run.Stop();
        }

        void OnGUI()
        {
            if (!Riding || clock > 3.5f || gm.InventoryOpen || gm.Paused) return;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold };
            var r = new Rect(0f, Screen.height * 0.68f, Screen.width, 26f);
            string text = "Space: let go     " + Keys.Of(PlayerController.CrouchKey) + ": brake";
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
            style.normal.textColor = Color.white;
            GUI.Label(r, text, style);
        }
    }
}
