using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The two-layer fog of the tier 2 caves (the regular stone): how much of it the player is in. The look itself is
    /// in Resources/CaveFog.cginc. It is switched on only while the player's own camera renders, so weather, the map and
    /// the title screen keep their own settings. No fog in tier 1 (soft stone) or tier 3 (hard stone), or under open sky.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class CaveFog : MonoBehaviour
    {
        /// <summary>The colour of the thick fog, the same as CAVE_THICK_COLOUR in CaveFog.cginc.</summary>
        public static readonly Color Thick = new Color(0.262f, 0.332f, 0.388f, 1f);

        const float FadeSeconds = 1.5f;
        static readonly int Amount = Shader.PropertyToID("_CaveFog");

        Camera view;
        WorldInfo world;
        float amount, target, nextProbe;
        Vector3 lastEye;
        Color background;
        bool applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() => new GameObject("Cave fog").AddComponent<CaveFog>();

        /// <summary>How foggy the player's view is right now, 0 to 1.</summary>
        public static float Current { get; private set; }

        void OnEnable()
        {
            Camera.onPreCull += Before;
            Camera.onPostRender += After;
        }

        void OnDisable()
        {
            Camera.onPreCull -= Before;
            Camera.onPostRender -= After;
            Restore();
            Current = 0f;
        }

        /// <summary>1 inside the regular stone layer, fading to 0 across its borders with the soft and the hard stone.</summary>
        public static float TierTwo(float y, int hardTop, int softBottom)
        {
            float below = Mathf.InverseLerp(-1f, 5f, softBottom - y);   // full a few blocks down into the regular stone
            float above = Mathf.InverseLerp(-1f, 4f, y - hardTop);      // and gone again as the hard stone starts
            return Mathf.SmoothStep(0f, 1f, below) * Mathf.SmoothStep(0f, 1f, above);
        }

        /// <summary>1 with rock overhead, 0 under open sky (a quarry or a shaft seen from below stays clear).</summary>
        public static float Shelter(VoxelWorld w, Vector3 eye)
        {
            int x = Mathf.FloorToInt(eye.x), z = Mathf.FloorToInt(eye.z);
            if ((uint)x >= WorldSettings.SizeBlocks || (uint)z >= WorldSettings.SizeBlocks) return 0;
            int cx = x / Chunk.S, cz = z / Chunk.S;
            if (!w.IsLoaded(cx,cz)) return 0;
            int ground = w.GetChunk(cx,cz).GroundAt(x % Chunk.S,z % Chunk.S);
            float depth = Mathf.InverseLerp(2, 11, ground - eye.y);
            if (depth <= 0) return 0;
            // An open shaft should still see daylight. Sample a small footprint
            // so that a single hole in the ceiling doesn't clear the whole cave.
            int roof = 0;
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int y = Mathf.FloorToInt(eye.y)+1; y <= ground; y++)
                {
                    if (!w.TryGetBlock(x+dx,y,z+dz,out var b)) break;
                    if (!BlockInfo.IsSolid(b)) continue;
                    roof++;
                    break;
                }
            }
            return Mathf.SmoothStep(0,1,depth) * Mathf.SmoothStep(0,1,roof / 7f);
        }

        /// <summary>The fog a player with their eyes at this point should see.</summary>
        public static float At(VoxelWorld w, Vector3 eye)
        {
            if (w.Generator == null) return 0f;
            w.Generator.StoneLayers(Mathf.FloorToInt(eye.x), Mathf.FloorToInt(eye.z), out int hardTop, out int softBottom);
            float tier = TierTwo(eye.y, hardTop, softBottom);
            return tier <= 0f ? 0f : tier * Shelter(w, eye);
        }

        public static float Fade(float current, float goal, float dt) =>
            Mathf.MoveTowards(current, goal, dt / FadeSeconds);

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame) { world = null; amount = target = Current = 0; return; }
            if (world != gm.CurrentWorld || view == null)
            {
                world = gm.CurrentWorld;
                view = gm.Player.CameraPivot.GetComponentInChildren<Camera>();
                nextProbe = amount = 0;
                if (view == null) return;
            }
            var eye = view.transform.position;
            bool jumped = (eye - lastEye).sqrMagnitude > 400f;   // teleport or respawn: no leftover fog at the new place
            lastEye = eye;
            if (jumped || Time.time >= nextProbe)
            {
                target = At(gm.World, eye);
                nextProbe = Time.time + 0.10f;
            }
            if (jumped) amount = Mathf.Min(amount, target);
            amount = Fade(amount, target, Time.deltaTime);
            Current = amount;
        }

        void Before(Camera cam)
        {
            if (cam != view || applied || amount <= 0f && LightSystem.Dark <= 0f) return;
            background = cam.backgroundColor;
            float a = Mathf.SmoothStep(0f, 1f, amount);
            cam.backgroundColor = Color.Lerp(Color.Lerp(background, Thick, a), Color.black, LightSystem.Dark);   // gaps behind the world are fog too, not sky
            Shader.SetGlobalFloat(Amount, a);
            applied = true;
        }

        void After(Camera cam) { if (cam == view) Restore(); }

        void Restore()
        {
            if (!applied) return;
            if (view != null) view.backgroundColor = background;
            Shader.SetGlobalFloat(Amount, 0f);
            applied = false;
        }
    }
}
