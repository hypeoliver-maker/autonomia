using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// A player figure on a screen: its own camera takes a picture of it, far away from the world, and the screen draws that
    /// picture (character and class screens, inventory). Call Draw every frame it should be seen; it stops by itself.
    /// Drag to turn the figure.
    /// </summary>
    public sealed class FigureStage : MonoBehaviour
    {
        const int Layer = 31;   // nothing else uses it; the player's own camera leaves it out
        static FigureStage stage;

        /// <summary>How far the figure is turned (degrees; the front is 0) and how close the camera is: 0 all of it, 1 the face.</summary>
        public static float Turn = 24f, Zoom;
        static float turn, zoom;

        Camera cam;
        PlayerFigure figure;
        RenderTexture picture;
        int seen = -10, dragId;
        PlayerFigure.Motion motion;

        static FigureStage Instance()
        {
            if (stage != null) return stage;
            var go = new GameObject("Figure stage") { layer = Layer };
            go.transform.position = new Vector3(0f, -400f, 0f);
            stage = go.AddComponent<FigureStage>();
            stage.cam = new GameObject("Figure camera") { layer = Layer }.AddComponent<Camera>();
            stage.cam.transform.SetParent(go.transform, false);
            stage.cam.enabled = false;
            stage.cam.cullingMask = 1 << Layer;
            stage.cam.clearFlags = CameraClearFlags.SolidColor;
            stage.cam.backgroundColor = new Color(0.05f, 0.09f, 0.14f, 0f);
            stage.cam.nearClipPlane = 0.1f; stage.cam.farClipPlane = 20f;
            stage.cam.fieldOfView = 24f;
            stage.cam.allowHDR = false;
            return stage;
        }

        /// <summary>Back to the front, at once.</summary>
        public static void Reset() { turn = Turn = 24f; zoom = Zoom = 0f; }

        /// <summary>Draws the player in this part of the screen (from OnGUI). grab: dragging turns it. fall: the share of the height the feet stand above the bottom.</summary>
        public static void Draw(Rect r, Appearance look, PlayerClass cls, ushort[] equip = null, ushort held = 0, bool grab = true)
        {
            var s = Instance();
            if (grab) s.Grab(r);
            if (Event.current.type != EventType.Repaint || r.width < 4f || r.height < 4f) return;
            if (Camera.main != null) Camera.main.cullingMask &= ~(1 << Layer);
            if (s.figure == null) s.figure = PlayerFigure.Create("Figure", s.transform, look, cls, true);
            s.figure.gameObject.SetActive(true);
            s.figure.Dress(look, cls);
            s.figure.Wear(equip);
            s.figure.Hold(held);
            int w = Mathf.Clamp(Mathf.RoundToInt(r.width), 16, 2048), h = Mathf.Clamp(Mathf.RoundToInt(r.height), 16, 2048);
            if (s.picture == null || s.picture.width != w || s.picture.height != h)
            {
                if (s.picture != null) { s.cam.targetTexture = null; s.picture.Release(); Destroy(s.picture); }
                s.picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8, name = "Figure" };
                s.cam.targetTexture = s.picture;
                s.Shoot();
            }
            s.seen = Time.frameCount;
            GUI.DrawTexture(r, s.picture, ScaleMode.StretchToFill, true);
        }

        /// <summary>One friendly swing of the arm (a class was picked).</summary>
        public static void Swing() { if (stage != null && stage.figure != null) stage.figure.Swing(0.5f); }

        void Grab(Rect r)
        {
            dragId = GUIUtility.GetControlID("FigureStage".GetHashCode(), FocusType.Passive);
            var e = Event.current;
            switch (e.GetTypeForControl(dragId))
            {
                case EventType.MouseDown: if (e.button == 0 && r.Contains(e.mousePosition)) { GUIUtility.hotControl = dragId; e.Use(); } break;
                case EventType.MouseDrag: if (GUIUtility.hotControl == dragId) { Turn -= e.delta.x * 0.55f; e.Use(); } break;
                case EventType.MouseUp: if (GUIUtility.hotControl == dragId) { GUIUtility.hotControl = 0; e.Use(); } break;
                case EventType.ScrollWheel: if (r.Contains(e.mousePosition)) { Zoom = Mathf.Clamp01(Zoom - e.delta.y * 0.12f); e.Use(); } break;
            }
        }

        void LateUpdate()
        {
            if (figure == null) return;
            if (Time.frameCount - seen > 2)
            {
                if (figure.gameObject.activeSelf) figure.gameObject.SetActive(false);
                if (Time.frameCount - seen > 600) { Destroy(gameObject); stage = null; }   // long gone: give the memory back
                return;
            }
            float dt = Time.unscaledDeltaTime;
            figure.Animate(motion, Mathf.Min(dt, 0.05f));
            turn = Mathf.Lerp(turn, Turn, 1f - Mathf.Exp(-14f * dt));
            zoom = Mathf.Lerp(zoom, Zoom, 1f - Mathf.Exp(-8f * dt));
            Shoot();
        }

        void Shoot()
        {
            if (picture == null || figure == null) return;
            figure.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            float aspect = picture.width / (float)picture.height;
            // Far enough that the whole figure (2.0 high, 1.05 wide) or the head (0.8) with the shoulders under it fits.
            float t = Mathf.SmoothStep(0f, 1f, zoom);
            float high = Mathf.Lerp(2.06f, 0.86f, t), wide = Mathf.Lerp(1.10f, 0.74f, t), mid = Mathf.Lerp(0.96f, 1.42f, t);
            float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float back = Mathf.Max(high * 0.5f / half, wide * 0.5f / (half * aspect)) + 0.3f;
            cam.transform.localPosition = new Vector3(0f, mid + back * 0.05f, back);
            cam.transform.LookAt(transform.position + new Vector3(0f, mid, 0f));
            bool fog = RenderSettings.fog;
            cam.Render();
            RenderSettings.fog = fog;
        }

        void OnDestroy()
        {
            if (picture != null) { picture.Release(); Destroy(picture); }
            if (stage == this) stage = null;
        }
    }
}
