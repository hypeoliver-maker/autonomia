using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Beds. Right click a bed: from then on you wake up there after dying. At night you also lie down, and when everybody in the
    /// world lies in a bed it turns morning. Any walking key gets you up again. The host (or the single player) decides who sleeps
    /// and when it is morning; a friend's game only shows it (message s.sleep, and ActKind.WakeUp the other way).
    /// </summary>
    public static class Sleep
    {
        const float Needed = 3.5f, Morning = 0.26f, GoblinsNear = 9f;

        /// <summary>This game's own player is lying in bed.</summary>
        public static bool Lying { get; private set; }
        public static float Since { get; private set; }
        public static int Asleep { get; private set; }
        public static int Everyone { get; private set; }
        static Vector3 stoodAt;

        static DayNightCycle sky;
        static DayNightCycle Sky { get { if (sky == null) sky = Object.FindAnyObjectByType<DayNightCycle>(); return sky; } }
        public static float TimeOfDay => Sky != null ? Sky.timeOfDay : 0.3f;
        public static bool Night { get { float t = TimeOfDay; return t > 0.76f || t < 0.235f; } }

        // ---- saving ----

        public static void Store(SaveData d)
        {
            var p = GameManager.Instance != null ? GameManager.Instance.Local : null;
            if (p == null) return;
            d.hasBed = p.HasBed; d.bedX = p.Bed.x; d.bedY = p.Bed.y; d.bedZ = p.Bed.z;
        }

        public static void Load(SaveData d)
        {
            Lying = false; Asleep = Everyone = 0;
            var p = GameManager.Instance.Local;
            p.Sleeping = false;
            p.HasBed = d.hasBed; p.Bed = new Vector3Int(d.bedX, d.bedY, d.bedZ);
        }

        // ---- waking up there after dying ----

        static bool IsBed(Vector3Int p) => Home.DefAt(p)?.Shape == HomeShape.Bed;

        /// <summary>A free place to stand beside your bed (or on it), or null without a bed.</summary>
        public static Vector3? WakePoint() => WakePoint(GameManager.Instance.Local);

        public static Vector3? WakePoint(PlayerState me)
        {
            var world = VoxelWorld.Instance;
            if (!me.HasBed || world == null || !IsBed(me.Bed)) return null;
            return Beside(world, me.Bed);
        }

        static Vector3 Beside(VoxelWorld world, Vector3Int bed)
        {
            var half = Home.OtherHalf(bed, Home.Get(bed)) ?? bed;
            foreach (var b in new[] { bed, half })
                for (int rot = 0; rot < 4; rot++)
                {
                    var p = b + Home.Forward(rot);
                    if (p == bed || p == half) continue;
                    if (Free(world, p) && Free(world, p + Vector3Int.up) && BlockInfo.IsSolid(world.GetBlock(p.x, p.y - 1, p.z)))
                        return new Vector3(p.x + 0.5f, p.y + 0.01f, p.z + 0.5f);
                }
            return new Vector3(bed.x + 0.5f, bed.y + 0.6f, bed.z + 0.5f);
        }

        static bool Free(VoxelWorld w, Vector3Int p)
        {
            var t = w.GetBlock(p.x, p.y, p.z);
            return !BlockInfo.IsSolid(t) && !BlockInfo.IsLiquid(t) && t != BlockType.Fire;
        }

        // ---- the host decides ----

        /// <summary>Host: the acting player right clicked a bed.</summary>
        internal static void Use(GameManager gm, Vector3Int cell)
        {
            var p = gm.Acting ?? gm.Local;
            ushort s = Home.Get(cell);
            var head = (HomeBlocks.FlagOf(s) & 1) != 0 ? cell : Home.OtherHalf(cell, s) ?? cell;
            bool fresh = !p.HasBed || p.Bed != head;
            p.HasBed = true; p.Bed = head;
            string why = null;
            var server = NetServer.Instance;
            if (Moon.Contains(head)) why = "The sun never sets up here";
            else if (!Night) why = fresh ? "You will wake up here from now on. Come back at night to sleep" : "You can only sleep at night";
            else
            {
                foreach (var g in Goblin.All) if (g != null && (g.transform.position - (head + Vector3.one * 0.5f)).sqrMagnitude < GoblinsNear * GoblinsNear) why = "Not with goblins this close";
                if (gm.Local != p && gm.Local.Sleeping && gm.Local.Bed == head) why = "Somebody is already in it";
                if (server != null) foreach (var o in server.Players) if (o != p && o.Sleeping && o.Bed == head) why = "Somebody is already in it";
            }
            if (why != null)
            {
                gm.ShowToast(why);
                if (!p.IsLocal) server?.SendSleep(p, false, 0, 0);   // their game remembers the bed
                return;
            }
            p.Sleeping = true; p.SleepSince = Time.time;
            if (p.IsLocal) LieDown(head); else server?.SendSleep(p, true, 0, 0);
            Count(gm, true);
        }

        /// <summary>Host, every frame: when everybody sleeps it turns morning.</summary>
        internal static void Tick(GameManager gm)
        {
            if (Net.IsClient || !gm.InGame) return;
            if (gm.Local.Sleeping && gm.Dead) GetUp();
            int asleep = Count(gm, false);
            if (asleep == 0) return;
            if (!Night) { WakeAll(gm, false); return; }
            if (asleep < Everyone) return;
            foreach (var p in All(gm)) if (Time.time - p.SleepSince < Needed) return;
            SharedClock.Slept += Mathf.Repeat(Morning - Sky.timeOfDay, 1f) * DayNightCycle.DaySeconds;   // the asteroid came closer meanwhile
            Sky.timeOfDay = Morning;
            NetServer.Instance?.ClockChanged();
            WakeAll(gm, true);
        }

        static System.Collections.Generic.IEnumerable<PlayerState> All(GameManager gm)
        {
            if (!gm.Dead) yield return gm.Local;
            var server = NetServer.Instance;
            if (server != null) foreach (var p in server.Players) if (p.Welcomed && !p.Dead) yield return p;
        }

        static int Count(GameManager gm, bool tell)
        {
            int asleep = 0, all = 0;
            foreach (var p in All(gm))
            {
                all++;
                if (p.Sleeping && !IsBed(p.Bed)) { p.Sleeping = false; if (p.IsLocal) StandUp(); else NetServer.Instance.SendSleep(p, false, 0, 0); }   // broken under you
                if (p.Sleeping) asleep++;
            }
            tell |= asleep != Asleep || all != Everyone;
            Asleep = asleep; Everyone = all;
            if (tell && NetServer.Instance != null)
                foreach (var p in NetServer.Instance.Players) if (p.Sleeping) NetServer.Instance.SendSleep(p, false, asleep, all);
            return asleep;
        }

        static void WakeAll(GameManager gm, bool rested)
        {
            foreach (var p in All(gm))
            {
                if (!p.Sleeping) continue;
                p.Sleeping = false;
                if (p.IsLocal)
                {
                    StandUp();
                    if (rested) { gm.Player.Health.Heal(8); gm.ShowToast("Good morning!"); }
                }
                else
                {
                    NetServer.Instance.SendSleep(p, false, rested ? 8 : 0, 0);   // their own game heals them
                    if (rested) NetServer.Instance.SendToast(p, "Good morning!");
                }
            }
        }

        // ---- this game's own player ----

        static void LieDown(Vector3Int head)
        {
            var player = GameManager.Instance.Player;
            if (!Lying) stoodAt = player.transform.position;
            Lying = true; Since = Time.time;
            player.Sit(new Vector3(head.x + 0.5f, head.y + 0.55f, head.z + 0.5f));
            player.Yaw = HomeBlocks.RotOf(Home.Get(head)) * 90f + 180f;   // you look at your feet
        }

        static void StandUp()
        {
            if (!Lying) return;
            Lying = false;
            var gm = GameManager.Instance;
            gm.Player.Teleport(VoxelWorld.Instance != null && IsBed(gm.Local.Bed) ? Beside(VoxelWorld.Instance, gm.Local.Bed) : stoodAt);
        }

        /// <summary>A walking key: out of bed.</summary>
        public static void GetUp()
        {
            var gm = GameManager.Instance;
            gm.Local.Sleeping = false;
            if (Net.IsClient) NetClient.SendAct(ActKind.WakeUp, gm.Local.Bed, gm.Local.Bed, false);
            StandUp();
        }

        /// <summary>Moved away some other way (died, home teleport).</summary>
        internal static void Interrupted()
        {
            if (!Lying) return;
            Lying = false;
            var gm = GameManager.Instance;
            gm.Local.Sleeping = false;
            if (Net.IsClient) NetClient.SendAct(ActKind.WakeUp, gm.Local.Bed, gm.Local.Bed, false);
        }

        /// <summary>A friend's game: lie down (start), how many sleep (all above 0), or get up and remember this bed.</summary>
        internal static void OnMessage(bool start, Vector3Int bed, int asleep, int all)
        {
            var me = GameManager.Instance.Local;
            me.HasBed = true; me.Bed = bed;
            if (start) LieDown(bed);
            else if (all > 0) { Asleep = asleep; Everyone = all; }
            else { StandUp(); if (asleep > 0) GameManager.Instance.Player.Health.Heal(asleep); }   // up again; after a whole night 'asleep' is the health it gives
        }
    }
}
