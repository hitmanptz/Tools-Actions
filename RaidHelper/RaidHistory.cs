using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace RaidHelper
{
    internal sealed class RaidEvent
    {
        public string UserId { get; set; }
        public string Name { get; set; }
        public string Direction { get; set; }
        public long Viewers { get; set; }
        public DateTimeOffset At { get; set; }

        internal void Validate()
        {
            if (string.IsNullOrEmpty(UserId) || UserId.Any(c => c < '0' || c > '9') ||
                string.IsNullOrWhiteSpace(Name) || (Direction != "incoming" && Direction != "outgoing") ||
                Viewers < 0 || At == default(DateTimeOffset))
                throw new InvalidDataException("Invalid raid event. Check the Twitch trigger arguments or raid history.");
        }
    }

    internal sealed class RaidHistory
    {
        private static readonly object Gate = new object();
        private readonly string root;
        private readonly string local;

        internal RaidHistory(string root)
        {
            this.root = root;
            local = Path.Combine(root, "Data", "raid_helper_history.json");
        }

        internal bool UsesStreamTools =>
            File.Exists(Path.Combine(root, "dlls", "StreamTools.dll")) ||
            File.Exists(Path.Combine(root, "StreamTools.dll")) ||
            AppDomain.CurrentDomain.GetAssemblies().Any(a =>
                string.Equals(a.GetName().Name, "StreamTools", StringComparison.OrdinalIgnoreCase));

        internal List<RaidEvent> Read()
        {
            lock (Gate)
                return Load(UsesStreamTools ? Path.Combine(root, "Data", "raid_history.json") : local);
        }

        private static List<RaidEvent> Load(string path)
        {
            if (!File.Exists(path)) return new List<RaidEvent>();
            using (var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(file))
            {
                var events = JsonConvert.DeserializeObject<List<RaidEvent>>(reader.ReadToEnd());
                if (events == null || events.Contains(null))
                    throw new InvalidDataException("Invalid history: " + Path.GetFileName(path));
                foreach (var item in events) item.Validate();
                return events;
            }
        }

        internal void Record(bool outgoing, Func<string, string> arg, DateTimeOffset now)
        {
            lock (Gate)
            {
                if (UsesStreamTools || IsTrue(arg("isTest")) || IsTrue(arg("isFromSharedChatGuest"))) return;
                var id = arg(outgoing ? "raidUserId" : "userId");
                var name = arg(outgoing ? "raidUser" : "user");
                if (string.IsNullOrWhiteSpace(name)) name = arg(outgoing ? "raidUserName" : "userName");
                if (!long.TryParse(arg("viewers"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long viewers))
                    throw new InvalidDataException("Missing or invalid raid viewer count.");
                var item = new RaidEvent
                {
                    UserId = id, Name = string.IsNullOrWhiteSpace(name) ? id : name,
                    Direction = outgoing ? "outgoing" : "incoming", Viewers = viewers, At = now
                };
                item.Validate();
                var events = Load(local);
                if (events.Any(e => e.UserId == id && e.Direction == item.Direction && e.Viewers == viewers &&
                    Math.Abs((now - e.At).TotalSeconds) <= 10)) return;

                events.Add(item);
                Directory.CreateDirectory(Path.GetDirectoryName(local));
                var temp = local + ".tmp";
                File.WriteAllText(temp, JsonConvert.SerializeObject(events, Formatting.Indented));
                if (File.Exists(local)) File.Replace(temp, local, local + ".bak");
                else File.Move(temp, local);
            }
        }

        private static bool IsTrue(string value) => bool.TryParse(value, out var result) && result;
    }
}
