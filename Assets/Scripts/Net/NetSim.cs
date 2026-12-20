using System;
using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Lag test: makes this game's connection behave like a slow internet line, to try multiplayer without friends far
    /// away. Every message this game sends or receives waits DelayMs (plus up to JitterMs), and LossPercent of them are
    /// lost: an unreliable one (positions) is simply gone, a reliable one arrives a round trip later (as if resent), and
    /// reliable ones keep their order. Turn it on in the pause menu while in a session (Lag test), or start the game with
    /// "-netsim 80,2" (delay ms, loss %, optional jitter ms). On one game it slows both directions of that game's link.
    /// </summary>
    public static class NetSim
    {
        public static int DelayMs, JitterMs;
        public static float LossPercent;
        public static bool On => DelayMs > 0 || LossPercent > 0f;

        struct Item { public double due; public long order; public Action run; }

        static readonly List<Item> queue = new List<Item>();
        static double lastOutDue, lastInDue;
        static long order;
        static readonly System.Random rng = new System.Random();

        /// <summary>The presets the pause menu steps through.</summary>
        static readonly (int delay, float loss, int jitter)[] Presets = { (0, 0f, 0), (80, 2f, 10), (200, 5f, 30) };

        public static string Label => !On ? "Lag test: off" : $"Lag test: {DelayMs} ms, {LossPercent:0.#}% lost";

        public static void Cycle()
        {
            int i = 0;
            for (int k = 0; k < Presets.Length; k++) if (Presets[k].delay == DelayMs && Mathf.Approximately(Presets[k].loss, LossPercent)) i = k;
            var p = Presets[(i + 1) % Presets.Length];
            Set(p.delay, p.loss, p.jitter);
        }

        public static void Set(int delayMs, float lossPercent, int jitterMs)
        {
            DelayMs = Mathf.Max(0, delayMs);
            LossPercent = Mathf.Clamp(lossPercent, 0f, 50f);
            JitterMs = Mathf.Max(0, jitterMs);
            if (On) Debug.Log("[Net] " + Label + (JitterMs > 0 ? $" (+ up to {JitterMs} ms)" : ""));
            else FlushAll();
        }

        /// <summary>"-netsim 80,2" or "-netsim 80,2,10" on the command line.</summary>
        public static void ReadCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != "-netsim") continue;
                var f = args[i + 1].Split(',');
                int.TryParse(f[0], out int delay);
                float loss = 0f;
                if (f.Length > 1) float.TryParse(f[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out loss);
                int jitter = delay / 8;
                if (f.Length > 2) int.TryParse(f[2], out jitter);
                Set(delay, loss, jitter);
            }
        }

        /// <summary>Sends now, or later (or never) while the lag test is on.</summary>
        public static void Out(Action send, bool reliable) => Enqueue(send, reliable, ref lastOutDue);

        /// <summary>Handles a received message now, or later (or never) while the lag test is on.</summary>
        public static void In(Action handle, bool reliable) => Enqueue(handle, reliable, ref lastInDue);

        static void Enqueue(Action run, bool reliable, ref double lastDue)
        {
            if (!On) { run(); return; }
            bool lost = rng.NextDouble() * 100.0 < LossPercent;
            if (lost && !reliable) return;
            double delay = (DelayMs + rng.Next(0, JitterMs + 1)) / 1000.0;
            if (lost) delay += 2.0 * DelayMs / 1000.0 + 0.03;   // resent after a round trip
            double due = Time.realtimeSinceStartupAsDouble + delay;
            if (reliable) { due = Math.Max(due, lastDue); lastDue = due; }
            queue.Add(new Item { due = due, order = order++, run = run });
        }

        /// <summary>Runs what is due (NetSession calls this every frame).</summary>
        public static void Flush()
        {
            if (queue.Count == 0) return;
            double now = Time.realtimeSinceStartupAsDouble;
            List<Item> ready = null;
            for (int i = queue.Count - 1; i >= 0; i--)
                if (queue[i].due <= now) { (ready ??= new List<Item>()).Add(queue[i]); queue.RemoveAt(i); }
            if (ready == null) return;
            ready.Sort((a, b) => a.due != b.due ? a.due.CompareTo(b.due) : a.order.CompareTo(b.order));
            foreach (var it in ready) Run(it.run);
        }

        static void FlushAll()
        {
            var all = new List<Item>(queue);
            queue.Clear();
            all.Sort((a, b) => a.order.CompareTo(b.order));
            foreach (var it in all) Run(it.run);
        }

        /// <summary>Forgets everything waiting (the session ended).</summary>
        public static void Clear() { queue.Clear(); lastOutDue = lastInDue = 0; }

        static void Run(Action a)
        {
            try { a(); }
            catch (Exception e) { Debug.LogWarning("[Net] delayed message failed: " + e.Message); }
        }
    }
}
