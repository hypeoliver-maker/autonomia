using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public sealed partial class Machines
    {
        public const float PumpW = 400f;
        const float BlocksPerSecond = 2.5f;
        readonly HashSet<Vector3Int> pipes = new HashSet<Vector3Int>();
        readonly Dictionary<BlockEntity, SpriteRenderer> cargo = new Dictionary<BlockEntity, SpriteRenderer>();
        readonly Dictionary<ushort, Sprite> sprites = new Dictionary<ushort, Sprite>();
        PipeRouting routing;

        void ClearTransport()
        {
            pipes.Clear();
            foreach (var visual in cargo.Values)
                if (visual != null) Destroy(visual.gameObject);
            cargo.Clear();
        }

        void RemoveCargoVisual(BlockEntity e)
        {
            if (cargo.Remove(e, out var visual) && visual != null) Destroy(visual.gameObject);
        }

        void HideCargo(BlockEntity e)
        {
            if (!cargo.TryGetValue(e, out var visual)) return;
            if (visual != null) visual.enabled = false;
        }

        // Recheck the whole path on edits or after loading. Never hold a reference to a destination slot.
        bool ValidRoute(BlockEntity pump, ushort id)
        {
            var path = pump.Route;
            if (path == null || path.Length < 3 || path[0] != pump.Pos) return false;
            for (int i = 1; i < path.Length - 1; i++)
                if (!pipes.Contains(path[i])) return false;
            return entities.TryGetValue(path[path.Length - 1], out var dest) && PipeRouting.Input(dest, id) >= 0;
        }

        bool PreparePump(BlockEntity pump, float dt)
        {
            if ((pump.Retry -= dt) > 0) return false;
            routing ??= new PipeRouting(Sides, entities, pipes);
            var stack = pump.Slots[0];
            if (stack.IsEmpty)
            {
                pump.Progress = 0f;
                HideCargo(pump);
                if (routing.FindSource(pump.Pos, out _, out _, out pump.Route)) return true;
            }
            else
            {
                if (ValidRoute(pump, stack.id)) return true;
                pump.Progress = 0f;
                HideCargo(pump);
                pump.Route = routing.Find(pump.Pos, stack.id);
                if (pump.Route != null) return true;
            }
            pump.Retry = 0.5f;
            return false;
        }

        void MoveCargo(BlockEntity pump, float dt)
        {
            ref var item = ref pump.Slots[0];
            if (item.IsEmpty)
            {
                // Earlier pumps may have taken the last item or filled the destination this tick.
                if (!routing.FindSource(pump.Pos, out var source, out int i, out pump.Route)) return;
                item = source.Slots[i];
                item.count = 1;
                if (--source.Slots[i].count == 0) source.Slots[i] = default;
            }

            var path = pump.Route;
            pump.Progress += BlocksPerSecond * dt;
            if (pump.Progress < path.Length - 1) return;
            if (entities.TryGetValue(path[path.Length - 1], out var dest))
            {
                int i = PipeRouting.Input(dest, item.id);
                if (i >= 0)
                {
                    if (dest.Slots[i].IsEmpty) dest.Slots[i] = item;
                    else dest.Slots[i].count++;
                    item = default;
                }
            }
            pump.Route = null;
            pump.Progress = 0;
            HideCargo(pump);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame) return;
            var eye = gm.Player.CameraPivot;
            foreach (var net in networks)
            foreach (var pump in net.Members)
            {
                if (pump.Type != BlockType.ItemPump) continue;
                var path = pump.Route;
                if (path == null || path.Length < 3 || pump.Slots.Length == 0 || pump.Slots[0].IsEmpty) { HideCargo(pump); continue; }
                int i = Mathf.Clamp((int)pump.Progress, 0, path.Length - 2);
                var pos = Vector3.Lerp(path[i], path[i + 1], pump.Progress - i) + Vector3.one * 0.5f;
                if ((pos - eye.position).sqrMagnitude > 64f * 64f) { HideCargo(pump); continue; }
                ushort id = pump.Slots[0].id;
                if (!sprites.TryGetValue(id, out var sprite))
                {
                    if (!ItemIcons.TryGet(id, out var uv)) continue;
                    var tex = ItemIcons.Atlas;
                    var rect = new Rect(uv.x * tex.width, uv.y * tex.height, ItemIcons.Cell, ItemIcons.Cell);
                    sprites[id] = sprite = Sprite.Create(tex, rect, Vector2.one * 0.5f, ItemIcons.Cell / 0.31f);
                }
                if (!cargo.TryGetValue(pump, out var visual))
                {
                    visual = new GameObject("Pipe cargo").AddComponent<SpriteRenderer>();
                    visual.transform.SetParent(transform, false);
                    cargo.Add(pump, visual);
                }
                visual.enabled = true;
                visual.sprite = sprite;
                visual.transform.SetPositionAndRotation(pos, eye.rotation);
            }
        }

        void OnDestroy()
        {
            foreach (var sprite in sprites.Values) if (sprite != null) Destroy(sprite);
        }
    }
}
