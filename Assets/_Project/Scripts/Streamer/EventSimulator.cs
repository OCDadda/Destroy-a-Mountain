using System.Collections.Generic;
using DestroyAMountain.Core;

namespace DestroyAMountain.Streamer
{
    /// <summary>
    /// Generates fake viewer events for testing rules without a live (panel buttons, tests). Names are obviously fake.
    /// </summary>
    public sealed class EventSimulator
    {
        private static readonly string[] Names = { "TestViewer", "PickaxeFan", "RockLover", "MountainMod", "DigDug", "Pebble", "Avalanche", "Granite" };
        private static readonly string[] Commands = { "!boom", "!build", "!hi", "!freeze", "hello" };
        private readonly DeterministicRandom _rng;
        private long _next;

        public EventSimulator(ulong seed = 12345) { _rng = new DeterministicRandom(seed); }

        public StreamerEvent Gift(double value, int count = 1, string user = null) =>
            Make(StreamerEventType.Gift, user, e =>
            {
                e.Value = value;
                e.Count = count;
                e.GiftName = value < 10 ? "rose" : value < 100 ? "heart" : value < 1000 ? "crown" : value < 10000 ? "rocket" : "galaxy";
            });

        public StreamerEvent Likes(int count, string user = null) => Make(StreamerEventType.Like, user, e => e.Count = count);
        public StreamerEvent Follow(string user = null) => Make(StreamerEventType.Follow, user, null);
        public StreamerEvent Subscribe(string user = null) => Make(StreamerEventType.Subscribe, user, null);
        public StreamerEvent Share(string user = null) => Make(StreamerEventType.Share, user, null);
        public StreamerEvent Raid(int viewers, string user = null) => Make(StreamerEventType.Raid, user, e => e.Count = viewers);
        public StreamerEvent Comment(string text, string user = null) => Make(StreamerEventType.Comment, user, e => e.Text = text);

        /// <summary>A mixed burst: mostly small gifts and likes, some comments, rare big gifts.</summary>
        public List<StreamerEvent> Flood(int count)
        {
            var list = new List<StreamerEvent>(count);
            for (int i = 0; i < count; i++)
            {
                double r = _rng.NextDouble();
                if (r < 0.45) list.Add(Gift(1, 1 + _rng.Range(0, 5)));
                else if (r < 0.75) list.Add(Likes(1 + _rng.Range(0, 30)));
                else if (r < 0.90) list.Add(Comment(Commands[_rng.Range(0, Commands.Length)]));
                else if (r < 0.97) list.Add(Gift(10 + _rng.Range(0, 90)));
                else if (r < 0.995) list.Add(Follow());
                else list.Add(Gift(1000 + _rng.Range(0, 30000)));
            }
            return list;
        }

        private StreamerEvent Make(StreamerEventType type, string user, System.Action<StreamerEvent> fill)
        {
            _next++;
            string name = user ?? Names[_rng.Range(0, Names.Length)] + (_rng.Range(0, 50) + 1);
            var e = new StreamerEvent
            {
                EventId = "sim-" + _next,
                Platform = "simulator",
                Type = type,
                UserId = "sim:" + name,
                UserName = name,
            };
            fill?.Invoke(e);
            e.Sanitize(out _);
            return e;
        }
    }
}
