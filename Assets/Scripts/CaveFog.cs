using UnityEngine;

namespace Autonomia
{
    // Scope the existing linear fog to the player's render. Weather and the sky
    // retain their own settings even when a second camera renders this frame.
    [DefaultExecutionOrder(900)]
    public sealed class CaveFog : MonoBehaviour
    {
        public const float Clear = 7f, Far = 36f;
        static readonly Color Slate = new Color(0.036f, 0.050f, 0.068f);
        Camera view;
        WorldInfo world;
        float amount, target, nextProbe;
        float start, end;
        Color colour;
        bool applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() => new GameObject("Cave fog").AddComponent<CaveFog>();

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
        }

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

        public static float Fade(float current, float goal, float dt) =>
            Mathf.MoveTowards(current, goal, dt / 1.5f);

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame) { world = null; amount = target = 0; return; }
            if (world != gm.CurrentWorld || view == null)
            {
                world = gm.CurrentWorld;
                view = gm.Player.CameraPivot.GetComponentInChildren<Camera>();
                nextProbe = amount = 0;
                if (view == null) return;
            }
            if (Time.time >= nextProbe)
            {
                target = Shelter(gm.World, view.transform.position);
                nextProbe = Time.time + 0.10f;
            }
            amount = Fade(amount, target, Time.deltaTime);
        }

        void Before(Camera cam)
        {
            if (cam != view || applied || amount <= 0 || !RenderSettings.fog) return;
            colour = RenderSettings.fogColor;
            start = RenderSettings.fogStartDistance;
            end = RenderSettings.fogEndDistance;
            applied = true;
            Blend(amount);
        }

        public static void Blend(float weight)
        {
            // Darken the haze before bringing it close, to avoid a bright sky-coloured veil.
            float t = Mathf.SmoothStep(0,1,weight);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, Slate, Mathf.SmoothStep(0,1,weight * 2.5f));
            RenderSettings.fogStartDistance = Mathf.Lerp(RenderSettings.fogStartDistance, Clear, 1f - (1f-t)*(1f-t)*(1f-t));
            RenderSettings.fogEndDistance = 1f / Mathf.Lerp(1f / RenderSettings.fogEndDistance, 1f / Far, t);
        }

        void After(Camera cam) { if (cam == view) Restore(); }

        void Restore()
        {
            if (!applied) return;
            RenderSettings.fogColor = colour;
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
            applied = false;
        }
    }
}
