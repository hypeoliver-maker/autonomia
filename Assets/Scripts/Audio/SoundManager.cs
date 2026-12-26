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

        const int Variants = SoundLib.Variants;
        const int PoolSize = 24;
        const int LoopSlots = 6;
        const float LoopRange = 22f;

        GameManager gm;
        AudioSource[] pool;
        int next;
        const int MaterialCount = (int)SfxMat.Planks + 1;
        readonly AudioClip[][] matClips = new AudioClip[MaterialCount * 4][];
        readonly float[] nextContact = new float[4];
        float nextPickup;
        readonly int[] matLast = new int[MaterialCount * 4];
        static readonly int EventCount = System.Enum.GetValues(typeof(SfxId)).Length;
        readonly AudioClip[][] idClips = new AudioClip[EventCount][];
        readonly float[] levels = new float[PoolSize];
        readonly SoundGroup[] kinds = new SoundGroup[PoolSize];
        static readonly int Groups = System.Enum.GetValues(typeof(SoundGroup)).Length;
        readonly float[] lastVolumes = new float[Groups];
        Goblin speaker;
        AudioSource taunt;
        float nextTaunt;
        readonly System.Random voiceChance = new System.Random();
        readonly int[] idLast = new int[EventCount];
        int warmIndex;

        // machine loops
        AudioClip[] loopClips;
        AudioSource[] loopSources;
        readonly Vector3Int[] loopKeys = new Vector3Int[LoopSlots];
        readonly bool[] loopUsed = new bool[LoopSlots];
        float nextLoopCheck;

        // footsteps
        Vector3 lastPos;
        bool haveLast, wasWater, footAlt;
        AudioSource soles, chewing;
        float soleLevel;
        int foodSlot;
        const float EatLevel = .46f;
        float stepDist, airTime, minVy;

        // mining
        Vector3Int lastMineCell = new Vector3Int(int.MinValue, 0, 0);
        float lastMineTime = -1f, nextMineTime;

        void Awake()
        {
            Instance = this;
            gm = GetComponent<GameManager>();
            gameObject.AddComponent<Ambience>();   // wind, cave echo, drips
            gameObject.AddComponent<MusicPlayer>();   // the music of the place you are in
            var voice = new GameObject("Goblin voice");
            voice.transform.SetParent(transform,false);
            taunt = MakeSource(voice,false);
            taunt.minDistance = 4.5f;
            var feet = new GameObject("Foot contact");
            feet.transform.SetParent(transform, false);
            soles = MakeSource(feet, false);
            chewing = MakeSource(gameObject, false);
            chewing.spatialBlend = 0f;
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
            int matTotal = matClips.Length * Variants, idTotal = EventCount * Variants;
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

        /// <summary>Which volume slider an event listens to.</summary>
        static SoundGroup GroupOf(SfxId id)
        {
            switch (id)
            {
                case SfxId.GoblinHurt: case SfxId.GoblinDie: case SfxId.GoblinGrowl: case SfxId.WarriorLaugh: case SfxId.CrossbowSnicker:
                case SfxId.ChickenCluck: case SfxId.ChickenHurt: return SoundGroup.Creatures;
                case SfxId.Forge: case SfxId.MachineComplete: return SoundGroup.Machines;
                case SfxId.Click: case SfxId.Pickup: case SfxId.Gather: case SfxId.Craft: return SoundGroup.Interface;
                default: return SoundGroup.Player;
            }
        }

        void Play(AudioClip clip, Vector3 pos, float volume, float pitch, bool spatial, SoundGroup group)
        {
            if (clip == null || pool == null || GameSettings.Volume(group) <= 0f) return;
            int attempts = pool.Length;
            while (pool[next].isPlaying)
            {
                if (--attempts == 0) return;
                next = (next + 1) % pool.Length;
            }
            var s = pool[next];
            levels[next] = Mathf.Clamp01(volume);
            kinds[next] = group;
            next = (next + 1) % pool.Length;
            s.transform.position = pos;
            s.spatialBlend = spatial ? 1f : 0f;
            s.pitch = pitch;
            s.volume = Mathf.Clamp01(volume) * GameSettings.Volume(group);
            s.clip = clip;
            s.Play();
        }

        /// <summary>A one-off clip at a place (Ambience: drips, falling stones).</summary>
        public void PlayClipAt(AudioClip clip, Vector3 pos, float volume, float pitch, SoundGroup group = SoundGroup.Weather) => Play(clip, pos, volume, pitch, true, group);

        /// <summary>A one-off clip only you hear, not at a place (Skills/LevelUps.cs).</summary>
        public void PlayClip(AudioClip clip, float volume, SoundGroup group = SoundGroup.Interface) => Play(clip, transform.position, volume, 1f, false, group);

        Vector3 Ear => Camera.main != null ? Camera.main.transform.position : transform.position;

        public void PlayMat(SfxMat m, SfxKind k, Vector3 pos, float volume, float pitch = 1f)
        {
            // Coalesce the many blocks removed in one drill stroke or tree fall.
            float now = Time.unscaledTime;
            if (now < nextContact[(int)k]) return;
            if (k == SfxKind.Step)
            {
                FootContact(Pick(m, k), pos, volume, pitch);
                return;
            }
            nextContact[(int)k] = now + (k == SfxKind.Break ? .105f : .085f);
            Play(Pick(m, k), pos, volume * Random.Range(.87f,1f), pitch * Random.Range(.956f,1.034f), true, SoundGroup.Player);
        }

        // Steps and landings share a single source and the same stride cooldown.
        void FootContact(AudioClip clip, Vector3 pos, float volume, float pitch = 1f)
        {
            float now = Time.unscaledTime;
            if (clip == null || now < nextContact[(int)SfxKind.Step] || GameSettings.Volume(SoundGroup.Player) <= 0f) return;
            nextContact[(int)SfxKind.Step] = now + .21f;
            soleLevel = volume * Random.Range(.87f, 1f);
            soles.transform.position = pos;
            soles.clip = clip;
            soles.pitch = pitch * Random.Range(.956f, 1.034f);
            soles.volume = soleLevel * GameSettings.Volume(SoundGroup.Player);
            soles.Play();
        }

        // Food is consumed on click. The three chews are a single interruptible clip.
        public void Eat()
        {
            if (gm == null || !gm.InGame || GameSettings.Volume(SoundGroup.Player) <= 0f) return;
            foodSlot = gm.Inventory.Selected;
            chewing.Stop();
            chewing.clip = Pick(SfxId.Eat);
            chewing.pitch = Random.Range(.96f, 1.04f);
            chewing.volume = EatLevel * GameSettings.Volume(SoundGroup.Player);
            chewing.Play();
        }

        public void PlayId(SfxId id, float volume, float pitch = 1f)
        {
            if (id == SfxId.Pickup || id == SfxId.Gather)
            {
                if (Time.unscaledTime < nextPickup) return;
                nextPickup = Time.unscaledTime + .12f;
            }
            Play(Pick(id), Ear, volume * Random.Range(.93f,1f), pitch * Random.Range(.97f,1.03f), false, GroupOf(id));
        }

        public void PlayIdAt(SfxId id, Vector3 pos, float volume, float pitch = 1f) =>
            Play(Pick(id), pos, volume, pitch * Random.Range(0.96f, 1.04f), true, GroupOf(id));

        /// <summary>Called every frame while a block is being broken: leave the final impact to the break event.</summary>
        public void Mining(BlockType type, Vector3Int cell, float progress)
        {
            float now = Time.time;
            if (progress >= .9f || now - lastMineTime < .13f || cell == lastMineCell && now < nextMineTime) return;
            lastMineCell = cell;
            lastMineTime = now;
            nextMineTime = now + Random.Range(.31f,.37f);
            PlayMat(Sfx.MaterialOf(type), SfxKind.Hit, cell + Vector3.one * .5f, .62f, .96f + .06f*progress);
        }

        /// <summary>A tool lands on rock or worked wood (BlockInteraction.Blow): a little higher as the block gives way.</summary>
        public void MineHit(SfxMat m, Vector3Int cell, float progress) => PlayMat(m, SfxKind.Hit, cell + Vector3.one * .5f, MineFeel.HitLevel, .97f + .05f * progress);

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            Prewarm();
            float volume = GameSettings.Volume(SoundGroup.Player);
            bool moved = false;
            for (int g = 0; g < Groups; g++) { float v = GameSettings.Volume((SoundGroup)g); moved |= v != lastVolumes[g]; lastVolumes[g] = v; }
            if (moved)
            {
                for (int i=0;i<pool.Length;i++) pool[i].volume = levels[i]*lastVolumes[(int)kinds[i]];
                soles.volume = soleLevel * volume;
                chewing.volume = EatLevel * volume;
                nextLoopCheck = 0;
            }
            if (chewing.isPlaying && (gm == null || !gm.InGame || gm.Paused || gm.Dead ||
                gm.InventoryOpen || gm.Inventory.Selected != foodSlot || volume <= 0f))
                chewing.Stop();
            if (gm == null || !gm.InGame || gm.Paused)
            {
                haveLast = false;
                if (soles.isPlaying) soles.Stop();
                if (taunt.isPlaying) taunt.Stop();
                StopAllLoops();
                nextLoopCheck = 0;
                return;
            }
            if (taunt.isPlaying)
            {
                if (speaker == null || speaker.Health <= 0) taunt.Stop();
                else
                {
                    taunt.transform.position = speaker.transform.position + Vector3.up*1.36f;
                    taunt.volume = .68f*GameSettings.Volume(SoundGroup.Creatures);
                }
            }
            Footsteps();
            Creatures();
            if (Time.time >= nextLoopCheck) { nextLoopCheck = Time.time + 0.3f; MachineLoops(); }
        }

        float nextCreature;

        // A shared cooldown keeps a pack from talking over itself. The goblin
        // also waits before rolling again if it briefly loses sight of you.
        public void Spotted(Goblin goblin)
        {
            if (goblin == null || Time.time < nextTaunt || taunt.isPlaying || GameSettings.Volume(SoundGroup.Creatures) <= 0f) return;
            if (voiceChance.NextDouble() > .56) return;
            var id = goblin.Archer ? SfxId.CrossbowSnicker :
                goblin.Kind == GoblinKind.Warrior ? SfxId.WarriorLaugh : SfxId.GoblinGrowl;
            speaker = goblin;
            nextTaunt = Time.time + 8f;
            taunt.transform.position = goblin.transform.position + Vector3.up*1.36f;
            taunt.volume = .68f*GameSettings.Volume(SoundGroup.Creatures);
            taunt.clip = Pick(id);
            taunt.pitch = Random.Range(.94f,1.04f);
            taunt.Play();
        }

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
            if (chicken != null && !taunt.isPlaying) Sfx.ChickenCluck(chicken.transform.position + Vector3.up * .3f);
        }

        static SfxId LandingSound(SfxMat surface, float speed)
        {
            switch (surface)
            {
                case SfxMat.Grass:
                case SfxMat.Leaves: return SfxId.LandGrass;
                case SfxMat.Dirt:
                case SfxMat.Sand:
                case SfxMat.Clay:
                case SfxMat.Snow: return SfxId.LandDirt;
                default: return speed > 12f ? SfxId.LandHard : SfxId.Land;
            }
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
                lastPos = p; haveLast = true; stepDist = 0f; airTime = 0f; minVy = 0f;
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
            bool onPiece = below == BlockType.HomeShape;   // stairs, slabs: their top is not at the top of the cell
            below = Home.Like(below, new Vector3Int(bx, underY, bz));
            // MoveY rests the player 0.001 blocks above the surface. The block
            // lookup alone can report ground up to 0.05 blocks before contact.
            bool onGround = BlockInfo.IsSolid(below) && (Mathf.Abs(p.y - (underY + HalfBlocks.Fill(below))) < .002f || onPiece && Mathf.Abs(p.y * 8f - Mathf.Round(p.y * 8f)) < .02f);
            bool halfStep = onGround && d.y > 0f && d.y < HalfBlocks.Height + .01f;   // walked up a half block, a stair or a slab: a stride, not a jump

            if (inWater && !wasWater)
            {
                // The original Drink clips are short water contacts (see RenderEffects.py).
                if (vy < -2f) PlayId(SfxId.Splash, Mathf.Clamp01(-vy / 10f) * 0.6f + 0.3f);
                else PlayId(SfxId.Drink, .28f);
                stepDist = 0f;
            }
            wasWater = inWater;

            if (inWater)
            {
                airTime = minVy = 0f;
            }
            else if (!onGround || vy > 2f && !halfStep)
            {
                airTime += dt;
                minVy = Mathf.Min(minVy, vy);
                stepDist = 0f;
                return;
            }
            else if (airTime > 0f)
            {
                // Touchdown replaces the stride, including the last frame of horizontal travel.
                float speed = -Mathf.Min(minVy, vy);
                if (airTime > .12f && speed > 3f && !player.DevMode)
                {
                    float level = Mathf.Lerp(.16f, .34f, Mathf.InverseLerp(4f, 16f, speed));
                    FootContact(Pick(LandingSound(Sfx.MaterialOf(below), speed)), p, level);
                }
                airTime = minVy = stepDist = 0f;
                return;
            }

            float horizontal = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            if (inWater)
            {
                stepDist += horizontal;
                if (stepDist >= 1.6f && horizontal / dt > 0.8f)
                {
                    stepDist = 0f;
                    PlayMat(SfxMat.Water, SfxKind.Step, p, .24f);
                }
            }
            else
            {
                if (horizontal / dt < .35f) { stepDist = 0f; return; }
                stepDist += horizontal;
                float stride = Mathf.Clamp(1.48f + .095f * horizontal / dt, 1.55f, 2.22f);
                if (stepDist >= stride)
                {
                    stepDist %= stride;
                    footAlt = !footAlt;
                    PlayMat(Sfx.MaterialOf(below), SfxKind.Step, p, .38f, footAlt ? 1f : .966f);
                    // Wading through a tuft or a crop: leaves brush past as well.
                    if (BlockInfo.IsPlant(world.GetBlock(bx, underY + 1, bz))) Play(Pick(SfxMat.Leaves, SfxKind.Step), p, .16f, Random.Range(1.05f, 1.2f), true, SoundGroup.Player);
                }
            }
        }

        // ---------------------------------------------------------------- machines

        /// <summary>Machines that hum while they work. The quarry and the fluid pump tell friends about it with their looks.</summary>
        public static bool Hums(BlockType t)
        {
            switch (t)
            {
                case BlockType.ClayKiln:
                case BlockType.BlastFurnace: case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5:
                case BlockType.ResearchTable: case BlockType.ServerRack:
                case BlockType.Generator:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor:
                case BlockType.ElectricFurnace:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace:
                case BlockType.ItemPump: return true;
                default: return Machines.IsAutoFarm(t) || Machines.IsChargingTable(t);
            }
        }

        /// <summary>The hum a machine makes now (SoundLib.LoopKind), or -1. On a joined friend's game the host says so (MachinesNet).</summary>
        public static int LoopFor(BlockEntity e)
        {
            if (Net.IsClient && Hums(e.Type)) return e.Hum;
            switch (e.Type)
            {
                case BlockType.ClayKiln: return e.Fuel > 0f ? (int)SoundLib.LoopKind.Furnace : -1;
                case BlockType.Generator:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor: return e.Fuel > 0f ? (int)SoundLib.LoopKind.Generator : -1;
                case BlockType.ElectricFurnace:
                case BlockType.BlastFurnace: case BlockType.AutoCraftingTable: case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace: return e.Progress > 0f ? (int)SoundLib.LoopKind.Electric : -1;
                case BlockType.ServerRack: case BlockType.ResearchTable: return e.Running ? (int)SoundLib.LoopKind.Electric : -1;
                case BlockType.Quarry: case BlockType.TitaniumQuarry:
                case BlockType.AdvancedQuarry: return e.Quarry != null && e.Quarry.Moving ? (int)SoundLib.LoopKind.Drill : -1;
                case BlockType.ChargingTable:
                case BlockType.IndustrialChargingTable:
                case BlockType.TitaniumChargingTable: case BlockType.AdvancedChargingTable: return e.Running ? (int)SoundLib.LoopKind.Electric : -1;
                case BlockType.ItemPump:
                case BlockType.TitaniumExtractor: case BlockType.RubberExtractor:
                case BlockType.FluidPump: return e.Running ? (int)SoundLib.LoopKind.Pump : -1;
                case BlockType.AutoFarm:
                case BlockType.IndustrialAutoFarm:
                case BlockType.AdvancedAutoFarm: return e.Running ? (int)SoundLib.LoopKind.Pump : -1;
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
            foreach (var e in Machines.Instance.With(Machines.Job.Hums))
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
                src.volume = (kind == (int)SoundLib.LoopKind.Furnace ? .31f : .23f)
                    * GameSettings.Volume(SoundGroup.Machines) / Mathf.Sqrt(Mathf.Min(near.Count,LoopSlots));
                src.transform.position = new Vector3(e.Pos.x + 0.5f, e.Pos.y + 0.5f, e.Pos.z + 0.5f);
                if (src.clip != clip || loopKeys[slot] != e.Pos || !src.isPlaying)
                {
                    src.clip = clip;
                    src.time = Random.value * clip.length * .96f;   // two machines of one kind should not hum in step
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
            t = HalfBlocks.FullOf(t);
            if (t == BlockType.StonePebble) return SfxMat.SoftStone;
            if (BlockInfo.IsOre(t)) return SfxMat.Ore;
            if (BlockInfo.IsWoodPiece(t) || t == BlockType.LooseStick) return SfxMat.Wood;
            if (BlockInfo.IsBerryBush(t) || t == BlockType.TallGrass || t == BlockType.Flower || Crops.IsCrop(t)) return SfxMat.Leaves;
            if (Machines.IsAutoFarm(t)) return SfxMat.Metal;
            switch (t)   // newer blocks that used to sound like stone
            {
                case BlockType.DeadTrunk: case BlockType.FallenLogX: case BlockType.FallenLogZ: return SfxMat.Wood;
                case BlockType.Reeds: case BlockType.Wildflowers: case BlockType.Cactus: case BlockType.CaveMushroom: return SfxMat.Leaves;
                case BlockType.Ice: return SfxMat.Glass;
                case BlockType.IronCrate: case BlockType.BronzeCrate: case BlockType.TitaniumCrate: case BlockType.GoldCrate: case BlockType.IndustrialBatteryBox: case BlockType.Macerator:
                case BlockType.TitaniumSmasher: case BlockType.IngotSmasher: case BlockType.IndustrialSolarPanel: case BlockType.Beacon: case BlockType.BeaconLit: case BlockType.GroundPump:
                case BlockType.PumpPipe: case BlockType.ChunkTotem: case BlockType.GridMonitor: case BlockType.Crank:
                case BlockType.RocketPad: case BlockType.Rocket: case BlockType.RocketHull: return SfxMat.Metal;
            }
            switch (t)
            {
                case BlockType.MoonRock:
                case BlockType.SoftStone: return SfxMat.SoftStone;
                case BlockType.Grass: return SfxMat.Grass;
                case BlockType.TilledSoil:
                case BlockType.Dirt: return SfxMat.Dirt;
                case BlockType.Clay: return SfxMat.Clay;
                case BlockType.MoonDust:
                case BlockType.Sand: return SfxMat.Sand;
                case BlockType.Snow: return SfxMat.Snow;
                case BlockType.Glass: return SfxMat.Glass;
                case BlockType.Water: return SfxMat.Water;
                case BlockType.Log:
                case BlockType.PineLog:
                case BlockType.RubberLog:
                case BlockType.Planks:
                case BlockType.CraftingTable:
                case BlockType.LargeCraftingTable:
                case BlockType.AutoCraftingTable: case BlockType.HugeCraftingTable: case BlockType.JungleLog:
                case BlockType.Crate:
                case BlockType.TreeTapBlock:
                case BlockType.Torch: return SfxMat.Wood;
                case BlockType.Leaves:
                case BlockType.LeavesLight:
                case BlockType.PineNeedles: case BlockType.RubberLeaves: case BlockType.JungleLeaves: case BlockType.JungleVine: case BlockType.JungleFern: case BlockType.JungleMoss:
                case BlockType.SaplingOak:
                case BlockType.SaplingPine:
                case BlockType.SaplingRubber: return SfxMat.Leaves;
                case BlockType.AutoCraftingTable4: case BlockType.AutoCraftingTable5: case BlockType.ResearchTable: case BlockType.ServerRack:
                case BlockType.ArmorWorkbench: case BlockType.TitaniumQuarry:
                case BlockType.TitaniumGenerator: case BlockType.GasolineGenerator: case BlockType.UraniumReactor:
                case BlockType.TitaniumFurnace: case BlockType.IndustrialElectricFurnace:
                case BlockType.TitaniumMacerator: case BlockType.IndustrialMacerator:
                case BlockType.TitaniumBatteryBox: case BlockType.AdvancedIndustrialBatteryBox:
                case BlockType.TitaniumSolarPanel: case BlockType.AdvancedIndustrialSolarPanel:
                case BlockType.TitaniumCable: case BlockType.GoldCable:
                case BlockType.TitaniumRefinery: case BlockType.Refinery:
                case BlockType.AutoTreeTap:
                case BlockType.TitaniumExtractor: case BlockType.RubberExtractor:
                case BlockType.Generator:
                case BlockType.ElectricFurnace:
                case BlockType.BlastFurnace:
                case BlockType.SolarPanel:
                case BlockType.BatteryBox:
                case BlockType.Grinder:
                case BlockType.Anvil:
                case BlockType.Quarry:
                case BlockType.AdvancedQuarry:
                case BlockType.Windmill:
                case BlockType.ChargingTable:
                case BlockType.IndustrialChargingTable:
                case BlockType.TitaniumChargingTable: case BlockType.AdvancedChargingTable:
                case BlockType.ItemPump:
                case BlockType.CopperWire:
                case BlockType.InsulatedCopperWire:
                case BlockType.TransportPipe:
                case BlockType.ValvePipe: case BlockType.SortingPipe: case BlockType.GoldPipe: case BlockType.TeleportPipe: case BlockType.TeleportCable:
                case BlockType.FluidPipe:
                case BlockType.FluidTank:
                case BlockType.FluidPump:
                case BlockType.Lantern: return SfxMat.Metal;
                default: return SfxMat.Stone;
            }
        }

        static SoundManager M => SoundManager.Instance;

        public static void Mining(BlockType t, Vector3Int cell, float progress) => M?.Mining(Home.Like(t, cell), cell, progress);
        public static void Break(BlockType t, Vector3 pos) => M?.PlayMat(StruckAs(Home.Like(t, Vector3Int.FloorToInt(pos))), SfxKind.Break, pos, 1f);
        /// <summary>A tool lands on rock or worked wood.</summary>
        public static void MineHit(BlockType like, Vector3Int cell, float progress) { M?.MineHit(StruckAs(like), cell, progress); Heard = like; Hits++; }
        /// <summary>Rock or wood this tool cannot break: a dull clink, or a knock of the bare hand. No crack, no chip.</summary>
        public static void WrongTool(Vector3Int cell, bool tool)
        {
            M?.PlayIdAt(tool ? SfxId.Clink : SfxId.Knock, cell + Vector3.one * .5f, tool ? MineFeel.ClinkLevel : MineFeel.KnockLevel, Random.Range(.97f, 1.03f));
            Clinks++;
        }
        /// <summary>Worked wood sounds hollow when it is hit or broken; trees keep their chopping sounds.</summary>
        public static SfxMat StruckAs(BlockType like) => MineFeel.KindOf(like) == MineKind.Wood && !MineFeel.IsTrunk(like) ? SfxMat.Planks : MaterialOf(like);
        /// <summary>Tests: blows heard, clinks heard, and what was hit last.</summary>
        internal static int Hits, Clinks; internal static BlockType Heard;
        public static void Place(BlockType t, Vector3 pos) => M?.PlayMat(MaterialOf(Home.Like(t, Vector3Int.FloorToInt(pos))), SfxKind.Place, pos, 0.85f, 0.92f);
        public static void TreeFall(Vector3 pos) => M?.PlayIdAt(SfxId.TreeFall, pos, 1f);
        public static void Forge(Vector3 pos, bool finished) =>
            M?.PlayIdAt(SfxId.Forge,pos,finished ? .86f : .72f,finished ? 1.03f : .95f);
        public static void Pickup() => Own(SfxId.Pickup);
        /// <summary>A drop that flew to you: the same as picking it up, much softer, because it comes with every block.</summary>
        public static void Gather() => Own(SfxId.Gather);
        public static void Click() => M?.PlayId(SfxId.Click,.27f);
        public static void Eat() => Own(SfxId.Eat);
        public static void Drink() => Own(SfxId.Drink);
        public static void Hurt() => M?.PlayId(SfxId.Hurt, 0.9f);
        public static void Death() => M?.PlayId(SfxId.Death, 1f);
        public static void ToolBreak() => Own(SfxId.ToolBreak);

        /// <summary>A sound only the player who did it hears. While the host acts for a friend, it goes to that friend.</summary>
        static void Own(SfxId id)
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.ActingRemote) NetServer.Instance?.SendSound(gm.Acting, id);
            else PlayOwn(id);
        }

        public static void PlayOwn(SfxId id)
        {
            switch (id)
            {
                case SfxId.Pickup: M?.PlayId(id, .32f, Random.Range(.97f, 1.03f)); break;
                case SfxId.Gather: M?.PlayId(id, .16f, Random.Range(.97f, 1.03f)); break;
                case SfxId.Eat: M?.Eat(); break;
                case SfxId.Drink: M?.PlayId(id, 0.6f); break;
                case SfxId.ToolBreak: M?.PlayId(id, 0.9f); break;
                case SfxId.MachineComplete: Lucky(); break;
            }
        }
        public static void Dash() => M?.PlayId(SfxId.Whoosh, 0.7f);
        /// <summary>A blow that hit a raised sword: a short dull clang.</summary>
        public static void SwordBlock() => M?.PlayId(SfxId.Forge, 0.5f, 1.2f);
        /// <summary>A blow that a step dodge made miss.</summary>
        public static void Dodged() => M?.PlayId(SfxId.Forge, 0.35f, 1.9f);
        public static void Sizzle() => M?.PlayClip(HitSound.Sizzle(), 0.55f, SoundGroup.Player);
        /// <summary>A goblin draws back for a blow: a short grunt, deep for an elite.</summary>
        public static void GoblinWindup(Vector3 at, GoblinKind kind) => M?.PlayIdAt(SfxId.GoblinGrowl, at, kind == GoblinKind.Brute ? 0.9f : 0.55f, kind == GoblinKind.Brute ? 0.55f : kind == GoblinKind.Elite ? 0.8f : 1.3f);
        /// <summary>A weapon coming down.</summary>
        public static void Swish(Vector3 at) => M?.PlayIdAt(SfxId.Whoosh, at, 0.8f);
        public static void Craft() => M?.PlayId(SfxId.Craft, 0.6f);
        /// <summary>A craft came out double (Engineer).</summary>
        /// <summary>Gold on the dwarf's counter.</summary>
        public static void Coins() { M?.PlayId(SfxId.MachineComplete, 0.4f, 1.7f); M?.PlayId(SfxId.Pickup, 0.5f, 0.8f); }
        /// <summary>A research project is finished.</summary>
        public static void Researched() { M?.PlayId(SfxId.MachineComplete, 0.6f, 0.8f); M?.PlayId(SfxId.MachineComplete, 0.5f, 1.2f); }
        public static void Lucky() => M?.PlayId(SfxId.MachineComplete, 0.45f, 1.25f);
        /// <summary>A hit bounced off you (Brawler): a short high clang.</summary>
        public static void Blocked() => M?.PlayId(SfxId.Forge, 0.6f, 1.55f);
        public static void MachineComplete(Vector3Int pos)
        {
            Vector3 at = pos + Vector3.one * 0.5f;
            MachineCompleteAt(at);
            NetServer.Instance?.MachineComplete(at);
        }
        public static void MachineCompleteAt(Vector3 at) => M?.PlayIdAt(SfxId.MachineComplete, at, 0.65f);
        public static void GoblinHurt(Vector3 pos) => M?.PlayIdAt(SfxId.GoblinHurt, pos, .55f);
        /// <summary>An alien's laser (Audio/NatureSounds.cs).</summary>
        public static void Laser(Vector3 pos) => M?.PlayClipAt(NatureSounds.Laser(), pos, 0.55f, Random.Range(0.92f, 1.08f), SoundGroup.Player);
        public static void GoblinDie(Vector3 pos) => M?.PlayIdAt(SfxId.GoblinDie, pos, .72f);
        public static void GoblinGrowl(Vector3 pos) => M?.PlayIdAt(SfxId.GoblinGrowl, pos, 0.8f);
        /// <summary>Goblins talking by the fire: quiet, so you hear a camp before you see it.</summary>
        public static void GoblinMutter(Vector3 pos) => M?.PlayIdAt(Random.value < .5f ? SfxId.CrossbowSnicker : SfxId.WarriorLaugh, pos, .3f);
        public static void ChickenCluck(Vector3 pos) => M?.PlayIdAt(SfxId.ChickenCluck, pos, .38f);
        public static void ChickenHurt(Vector3 pos) => M?.PlayIdAt(SfxId.ChickenHurt, pos, 0.8f);
        /// <summary>Goats, pigs, deer and foxes borrow the goblin's and chicken's cries at another pitch until they get their own.</summary>
        public static void AnimalHurt(AnimalKind kind, Vector3 pos)
        {
            switch (kind)
            {
                case AnimalKind.Goat: M?.PlayIdAt(SfxId.GoblinHurt, pos, .5f, 1.45f); break;
                case AnimalKind.Pig: M?.PlayIdAt(SfxId.GoblinHurt, pos, .55f, 1.15f); break;
                case AnimalKind.Deer: M?.PlayIdAt(SfxId.ChickenHurt, pos, .7f, .5f); break;
                case AnimalKind.Rabbit: M?.PlayIdAt(SfxId.ChickenHurt, pos, .5f, 1.6f); break;
                default: M?.PlayIdAt(SfxId.ChickenHurt, pos, .7f, .75f); break;
            }
        }
    }
}
