using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace AdvancedTimers
{
    [Flags, JsonConverter(typeof(StringEnumConverter))]
    public enum Service { None = 0, Twitch = 1, Kick = 2, YouTube = 4 }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum Delivery { Message, Announcement, Action }

    public sealed class ChatTimer
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; }
        public int Interval { get; set; } = 10;
        public bool Enabled { get; set; } = true;
        public Service Services { get; set; }
        public bool IgnoreMinimum { get; set; }
        public Delivery Mode { get; set; }
        public string Message { get; set; }
        public Guid? ActionId { get; set; }

        [JsonIgnore] public string State => Enabled ? "On" : "Off";
        [JsonIgnore] public string Frequency => Interval + " min";
        internal ChatTimer Copy() => (ChatTimer)MemberwiseClone();

        internal void Validate()
        {
            if (Id == Guid.Empty || string.IsNullOrWhiteSpace(Name))
                throw new InvalidDataException("Give the timer a name.");
            if (Interval < 1 || Interval > 60)
                throw new InvalidDataException("Use an interval of 1 to 60 minutes.");
            if (Services == Service.None || (Services & ~(Service.Twitch | Service.Kick | Service.YouTube)) != 0)
                throw new InvalidDataException("Select at least one service.");
            if (!Enum.IsDefined(typeof(Delivery), Mode))
                throw new InvalidDataException("Choose a delivery method.");
            if (Mode == Delivery.Action)
            {
                if (ActionId.GetValueOrDefault() == Guid.Empty)
                    throw new InvalidDataException("Select an existing action.");
            }
            else if (string.IsNullOrWhiteSpace(Message))
                throw new InvalidDataException("Enter a chat message.");
            if (Mode == Delivery.Announcement && !Services.HasFlag(Service.Twitch))
                throw new InvalidDataException("Announcements require Twitch.");
        }
    }

    internal sealed class Configuration
    {
        internal static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
        public int MinimumMessages { get; set; } = 2;
        public List<ChatTimer> Timers { get; set; } = new List<ChatTimer>();

        private void Validate()
        {
            if (MinimumMessages < 0)
                throw new InvalidDataException("The viewer message minimum cannot be negative.");
            if (Timers == null || Timers.Contains(null) || Timers.Select(t => t.Id).Distinct().Count() != Timers.Count)
                throw new InvalidDataException("Invalid or duplicate timer entries.");
            foreach (var timer in Timers) timer.Validate();
        }

        internal static Configuration Load(string path)
        {
            if (!File.Exists(path)) return new Configuration();
            var settings = JsonConvert.DeserializeObject<Configuration>(File.ReadAllText(path))
                ?? throw new InvalidDataException("Empty timer configuration.");
            settings.Validate();
            return settings;
        }

        internal void Save(string path)
        {
            Validate();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(this, Formatting.Indented));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
    }
}
