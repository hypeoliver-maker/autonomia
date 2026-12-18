using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Plays the game's sounds. Other code calls the static Sfx methods (see below); this object owns the
    /// audio sources, makes the clips (SoundLib) a few at a time while the game starts, and itself makes the
    /// footsteps, landings, splashes and the hum of running machines.
    /// </summary>
    public sealed class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        const int Variants = 4;
        const int PoolSize = 24;
        const int LoopSlots = 6;
        const float LoopRange = 22f;

        GameManager gm;
        AudioSource[] pool;
        int next;
        readonly AudioClip[][] matClips = new AudioClip[10 * 4][];
        readonly int[] matLast = new int[10 * 4];
        readonly AudioClip[][] idClips = new AudioClip[24][];
        readonly int[] idLast = new int[24];
        int warmIndex;

        // machine loops
        AudioClip[] loopClips;
        AudioSource[] loopSources;
        readonly Vector3Int[] loopKeys = new Vector3Int[LoopSlots];
        readonly bool[] loopUsed = new bool[LoopSlots];
        float nextLoopCheck;

        // footsteps
        Vector3 lastPos;
        bool haveLast, wasGround, wasWater, footAlt;
        float stepDist, airTime, minVy;

        // mining
        Vector3Int lastMineCell = new Vector3Int(int.MinValue, 0, 0);
        float lastMineTime;

        void Awake()
        {
            Instance = this;
            gm = GetComponent<GameManager>();
            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Sfx" + i);
                go.transform.SetParent(transform, false);
                pool[i] = MakeSource(go, false);
            }
            loopSources = new AudioSource[LoopSlots];
            for (int i = 0; i < LoopSlots; i++)
            {
                var go = new GameObject("MachineLoop" + i);
                go.transform.SetParent(transform, false);
                loopSources[i] = MakeSource(go, true);
            }
        }

        static AudioSource MakeSource(GameObject go, bool loop)
        {
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.minDistance = loop ? 1.5f : 3f;
            a.maxDistance = loop ? LoopRange : 48f;
            a.dopplerLevel = 0f;
            return a;
        }

        // ---------------------------------------------------------------- clips

        static int MatIndex(SfxMat m, SfxKind k) => (int)m * 4 + (int)k;

        AudioClip Variant(SfxMat m, SfxKind k, int v)
        {
            int idx = MatIndex(m, k);
            var arr = matClips[idx] ?? (matClips[idx] = new AudioClip[Variants]);
            return arr[v] ?? (arr[v] = SoundLib.Make(m, k, v));
        }

        AudioClip Pick(SfxMat m, SfxKind k)
        {
            int idx = MatIndex(m, k);
            int v = Random.Range(0, Variants);
            if (v == matLast[idx]) v = (v + 1) % Variants;   // never the same variant twice in a row
            matLast[idx] = v;
            return Variant(m, k, v);
        }

        AudioClip Variant(SfxId id, int v)
        {
            var arr = idClips[(int)id] ?? (idClips[(int)id] = new AudioClip[Variants]);
            return arr[v] ?? (arr[v] = SoundLib.Make(id, v));
        }

        AudioClip Pick(SfxId id)
        {
            int v = Random.Range(0, Variants);
            if (v == idLast[(int)id]) v = (v + 1) % Variants;
            idLast[(int)id] = v;
            return Variant(id, v);
        }

        /// <summary>Makes a few clips per frame at the start, so nothing hitches the first time it is needed.</summary>
        void Prewarm()
        {
            int matTotal = 10 * 4 * Variants, idTotal = 21 * Variants;
            for (int n = 0; n < 4 && warmIndex < matTotal + idTotal; n++, warmIndex++)
            {
                if (warmIndex < matTotal)
                {
                    int combo = warmIndex / Variants, v = warmIndex % Variants;
                    Variant((SfxMat)(combo / 4), (SfxKind)(combo % 4), v);
                }
                else
                {
                    int j = warmIndex - matTotal;
                    Variant((SfxId)(j / Variants), j % Variants);
                }
            }
        }

        // ---------------------------------------------------------------- playing

        void Play(AudioClip clip, Vector3 pos, float volume, float pitch, bool spatial)
        {
            if (clip == null || pool == null) return;
            var s = pool[next];
            next = (next + 1) % pool.Length;
            s.transform.position = pos;
            s.spatialBlend = spatial ? 1f : 0f;
            s.pitch = pitch;
            s.volume = Mathf.Clamp01(volume * GameSettings.SfxVolume);
            s.clip = clip;
            s.Play();
        }

        Vector3 Ear => Camera.main != null ? Camera.main.transform.position : transform.position;

        public void PlayMat(SfxMat m, SfxKind k, Vector3 pos, float volume, float pitch = 1f) =>
            Play(Pick(m, k), pos, volume, pitch * Random.Range(0.95f, 1.05f), true);

        public void PlayId(SfxId id, float volume, float pitch = 1f) =>
            Play(Pick(id), Ear, volume, pitch * Random.Range(0.96f, 1.04f), false);

        public void PlayIdAt(SfxId id, Vector3 pos, float volume, float pitch = 1f) =>
            Play(Pick(id), pos, volume, pitch * Random.Range(0.96f, 1.04f), true);

        /// <summary>Called every frame while a block is being broken: a hit every quarter second, higher as it nears breaking.</summary>
        public void Mining(BlockType type, Vector3Int cell, float progress)
        {
            float now = Time.time;
            if (cell == lastMineCell && now - lastMineTime < 0.26f) return;
            lastMineCell = cell;
            lastMineTime = now;
            PlayMat(Sfx.MaterialOf(type), SfxKind.Hit, cell + Vector3.one * 0.5f, 0.75f, 0.9f + 0.3f * Mathf.Clamp01(progress));
        }

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            Prewarm();
            if (gm == null || !gm.InGame || gm.Paused) { haveLast = false; return; }
            Footsteps();
            Creatures();
            if (Time.time >= nextLoopCheck) { nextLoopCheck = Time.time + 0.3f; MachineLoops(); }
        }

        float nextCreature;

        /// <summary>Now and then a chicken nearby clucks, or a goblin nearby growls.</summary>
        void Creatures()
        {
            if (Time.time < nextCreature) return;
            nextCreature = Time.time + Random.Range(4f, 9f);
            Vector3 ear = Ear;
            Chicken chicken = null; float best = 20f * 20f;
            foreach (var c in Chicken.All)
            {
                if (c == null) continue;
                float d = (c.transform.position - ear).sqrMagnitude;
                if (d < best && Random.value < 0.5f) { best = d; chicken = c; }
            }
            if (chicken != null) Sfx.ChickenCluck(chicken.transform.position + Vector3.up * 0.3f);

            Goblin goblin = null; best = 14f * 14f;
            foreach (var g in Goblin.All)
            {
                if (g == null) continue;
                float d = (g.transform.position - ear).sqrMagnitude;
                if (d < best) { best = d; goblin = g; }
            }
            if (goblin != null && Random.value < 0.6f) Sfx.GoblinGrowl(goblin.transform.position + Vector3.up);
        }

        void Footsteps()
        {
            var player = gm.Player;
            var world = gm.World;
            float dt = Time.deltaTime;
            if (player == null || world == null || dt <= 0f) return;
            Vector3 p = player.transform.position;
            if (!haveLast || (p - lastPos).sqrMagnitude > 25f)   // first frame, or a teleport
            {
                lastPos = p; haveLast = true; stepDist = 0f; airTime = 0f; minVy = 0f; wasGround = true;
                return;
            }
            Vector3 d = p - lastPos;
            lastPos = p;
            float vy = d.y / dt;

            int bx = Mathf.FloorToInt(p.x), bz = Mathf.FloorToInt(p.z);
            int footY = Mathf.FloorToInt(p.y + 0.1f);
            bool inWater = world.GetBlock(bx, footY, bz) == BlockType.Water;
            int underY = Mathf.FloorToInt(p.y - 0.05f);
            BlockType below = world.GetBlock(bx, underY, bz);
            bool onGround = BlockInfo.IsSolid(below) && p.y - (underY + 1) < 0.06f;

            if (inWater && !wasWater && vy < -2f) PlayId(SfxId.Splash, Mathf.Clamp01(-vy / 10f) * 0.6f + 0.3f);
            wasWater = inWater;

            if (!onGround)
            {
                airTime += dt;
                if (vy < minVy) minVy = vy;
                if (wasGround && vy > 2f && !inWater && !player.DevMode) PlayId(SfxId.Jump, 0.35f);
            }
            else
            {
                if (airTime > 0.12f && minVy < -6f && !inWater)
                {
                    bool hard = minVy < -12f;
                    PlayId(hard ? SfxId.LandHard : SfxId.Land, hard ? 0.9f : 0.55f);
                }
                airTime = 0f; minVy = 0f;
            }
            wasGround = onGround;

            float horizontal = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            if (inWater)
            {
                stepDist += horizontal;
                if (stepDist >= 1.6f && horizontal / dt > 0.8f)
                {
                    stepDist = 0f;
                    PlayMat(SfxMat.Water, SfxKind.Step, p, 0.3f);
                }
            }
            else if (onGround)
            {
                stepDist += horizontal;
                if (stepDist >= 2.05f)
                {
                    stepDist -= 2.05f;
                    footAlt = !footAlt;
                    PlayMat(Sfx.MaterialOf(below), SfxKind.Step, p, 0.45f, footAlt ? 1f : 0.93f);
                }
            }
            else stepDist = Mathf.Min(stepDist, 1f);
        }

        // ---------------------------------------------------------------- machines

        static int LoopFor(BlockEntity e)
        {
            switch (e.Type)
            {
                case BlockType.ClayKiln:
                case BlockType.BlastFurnace: return e.Fuel > 0f ? (int)SoundLib.LoopKind.Furnace : -1;
                case BlockType.Generator: return e.Fuel > 0f ? (int)SoundLib.LoopKind.Generator : -1;
                case BlockType.ElectricFurnace: return e.Progress > 0f ? (int)SoundLib.LoopKind.Electric : -1;
                case BlockType.ItemPump:
                case BlockType.FluidPump: return e.Running ? (int)SoundLib.LoopKind.Pump : -1;
                default: return -1;
            }
        }

        readonly List<KeyValuePair<float, BlockEntity>> near = new List<KeyValuePair<float, BlockEntity>>();

        void MachineLoops()
        {
            if (Machines.Instance == null) { StopAllLoops(); return; }
            if (loopClips == null) loopClips = new AudioClip[8];
            Vector3 ear = Ear;
            near.Clear();
            foreach (var e in Machines.Instance.AllEntities)
            {
                if (LoopFor(e) < 0) continue;
                float d = (new Vector3(e.Pos.x + 0.5f, e.Pos.y + 0.5f, e.Pos.z + 0.5f) - ear).sqrMagnitude;
                if (d < LoopRange * LoopRange) near.Add(new KeyValuePair<float, BlockEntity>(d, e));
            }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));

            for (int i = 0; i < LoopSlots; i++) loopUsed[i] = false;
            for (int k = 0; k < near.Count && k < LoopSlots; k++)
            {
                var e = near[k].Value;
                int kind = LoopFor(e);
                int slot = -1;
                for (int i = 0; i < LoopSlots; i++)   // keep a machine on the source it already uses
                    if (!loopUsed[i] && loopSources[i].isPlaying && loopKeys[i] == e.Pos) { slot = i; break; }
                if (slot < 0)
                    for (int i = 0; i < LoopSlots; i++) if (!loopUsed[i] && !loopSources[i].isPlaying) { slot = i; break; }
                if (slot < 0)
                    for (int i = 0; i < LoopSlots; i++) if (!loopUsed[i]) { slot = i; break; }
                if (slot < 0) break;
                loopUsed[slot] = true;
                var src = loopSources[slot];
                var clip = loopClips[kind] ?? (loopClips[kind] = SoundLib.MakeLoop((SoundLib.LoopKind)kind));
                src.volume = (kind == (int)SoundLib.LoopKind.Furnace ? 0.55f : 0.4f) * GameSettings.SfxVolume;
                src.transform.position = new Vector3(e.Pos.x + 0.5f, e.Pos.y + 0.5f, e.Pos.z + 0.5f);
                if (src.clip != clip || loopKeys[slot] != e.Pos || !src.isPlaying)
                {
                    src.clip = clip;
                    src.time = Random.value * 0.9f;   // two machines of one kind should not hum in step
                    src.Play();
                }
                loopKeys[slot] = e.Pos;
            }
            for (int i = 0; i < LoopSlots; i++)
                if (!loopUsed[i] && loopSources[i].isPlaying) loopSources[i].Stop();
        }

        void StopAllLoops()
        {
            if (loopSources == null) return;
            foreach (var s in loopSources) if (s.isPlaying) s.Stop();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }

    /// <summary>The one-line calls the rest of the game uses. They do nothing if the sound manager is not there.</summary>
    public static class Sfx
    {
        public static SfxMat MaterialOf(BlockType t)
        {
            switch (t)
            {
                case BlockType.Grass: return SfxMat.Grass;
                case BlockType.Dirt:
                case BlockType.Clay: return SfxMat.Dirt;
                case BlockType.Sand: return SfxMat.Sand;
                case BlockType.Snow: return SfxMat.Snow;
                case BlockType.Glass: return SfxMat.Glass;
                case BlockType.Water: return SfxMat.Water;
                case BlockType.Log:
                case BlockType.RubberLog:
                case BlockType.Planks:
                case BlockType.CraftingTable:
                case BlockType.Crate:
                case BlockType.TreeTapBlock:
                case BlockType.Torch: return SfxMat.Wood;
                case BlockType.Leaves:
                case BlockType.LeavesLight:
                case BlockType.PineNeedles:
                case BlockType.SaplingOak:
                case BlockType.SaplingPine:
                case BlockType.SaplingRubber: return SfxMat.Leaves;
                case BlockType.Generator:
                case BlockType.ElectricFurnace:
                case BlockType.BlastFurnace:
                case BlockType.SolarPanel:
                case BlockType.BatteryBox:
                case BlockType.Grinder:
                case BlockType.ItemPump:
                case BlockType.CopperWire:
                case BlockType.InsulatedCopperWire:
                case BlockType.TransportPipe:
                case BlockType.FluidPipe:
                case BlockType.FluidTank:
                case BlockType.FluidPump:
                case BlockType.Lantern: return SfxMat.Metal;
                default: return SfxMat.Stone;
            }
        }

        static SoundManager M => SoundManager.Instance;

        public static void Mining(BlockType t, Vector3Int cell, float progress) => M?.Mining(t, cell, progress);
        public static void Break(BlockType t, Vector3 pos) => M?.PlayMat(MaterialOf(t), SfxKind.Break, pos, 1f);
        public static void Place(BlockType t, Vector3 pos) => M?.PlayMat(MaterialOf(t), SfxKind.Place, pos, 0.85f, 0.92f);
        public static void TreeFall(Vector3 pos) => M?.PlayIdAt(SfxId.TreeFall, pos, 1f);
        public static void Pickup() => M?.PlayId(SfxId.Pickup, 0.55f, Random.Range(0.9f, 1.25f));
        public static void Click() => M?.PlayId(SfxId.Click, 0.4f);
        public static void HotbarTick() => M?.PlayId(SfxId.HotbarTick, 0.35f);
        public static void InvOpen() => M?.PlayId(SfxId.InvOpen, 0.6f);
        public static void InvClose() => M?.PlayId(SfxId.InvClose, 0.5f);
        public static void Eat() => M?.PlayId(SfxId.Eat, 0.7f);
        public static void Drink() => M?.PlayId(SfxId.Drink, 0.6f);
        public static void Hurt() => M?.PlayId(SfxId.Hurt, 0.9f);
        public static void Death() => M?.PlayId(SfxId.Death, 1f);
        public static void ToolBreak() => M?.PlayId(SfxId.ToolBreak, 0.9f);
        public static void Craft() => M?.PlayId(SfxId.Craft, 0.6f);
        public static void GoblinHurt(Vector3 pos) => M?.PlayIdAt(SfxId.GoblinHurt, pos, 0.9f);
        public static void GoblinDie(Vector3 pos) => M?.PlayIdAt(SfxId.GoblinDie, pos, 1f);
        public static void GoblinGrowl(Vector3 pos) => M?.PlayIdAt(SfxId.GoblinGrowl, pos, 0.8f);
        public static void ChickenCluck(Vector3 pos) => M?.PlayIdAt(SfxId.ChickenCluck, pos, 0.6f);
        public static void ChickenHurt(Vector3 pos) => M?.PlayIdAt(SfxId.ChickenHurt, pos, 0.8f);
    }
}
