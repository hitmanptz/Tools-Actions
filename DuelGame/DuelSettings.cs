using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace DuelGame
{
    internal sealed class DuelSettings
    {
        internal static readonly Dictionary<string, string[]> Fields = new Dictionary<string, string[]>
        {
            ["Challenge"] = new[] { "challenger", "target", "seconds" },
            ["Result"] = new[] { "winner", "loser", "wins against loser" },
            ["Rejected"] = new[] { "rejecter", "challenger" },
            ["Expired"] = new[] { "challenger", "target" },
            ["MissingTarget"] = new[] { "challenger" },
            ["SelfDuel"] = new[] { "challenger" },
            ["AlreadyChallenged"] = new[] { "challenger" },
            ["TargetBusy"] = new[] { "challenger", "target" },
            ["NoAccept"] = new[] { "user" },
            ["NoReject"] = new[] { "user" }
        };

        public bool Enabled { get; set; }
        public int TimeoutSeconds { get; set; }
        public bool UseBot { get; set; }
        public bool Fallback { get; set; }
        public Dictionary<string, string> Messages { get; set; }

        internal static DuelSettings Defaults()
        {
            using (var stream = typeof(DuelSettings).Assembly.GetManifestResourceStream("DuelGame.Defaults.json"))
            using (var reader = new StreamReader(stream))
                return JsonConvert.DeserializeObject<DuelSettings>(reader.ReadToEnd());
        }

        internal static DuelSettings Load(string path)
        {
            var settings = Defaults();
            // Overlay saved settings so new message types get defaults after an upgrade.
            if (File.Exists(path)) JsonConvert.PopulateObject(File.ReadAllText(path), settings);
            settings.Validate();
            return settings;
        }

        internal void Save(string path)
        {
            Validate();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(this, Formatting.Indented));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }

        private void Validate()
        {
            if (TimeoutSeconds < 1 || TimeoutSeconds > 3600)
                throw new InvalidDataException("Enter a timeout from 1 to 3600 seconds.");
            foreach (var field in Fields)
            {
                if (Messages == null || !Messages.TryGetValue(field.Key, out var text) || text == null)
                    throw new InvalidDataException("Missing message: " + field.Key);
                if (text.Contains("\r") || text.Contains("\n") ||
                    !Regex.IsMatch(text, @"\A(?:[^{}]|\{\{|\}\}|\{[0-9]\})*\z"))
                    throw new InvalidDataException(field.Key + ": use a single line and the listed placeholders.");
                try { Format(field.Key, field.Value); }
                catch (FormatException)
                {
                    throw new InvalidDataException(field.Key + ": use only the listed placeholder numbers.");
                }
            }
        }

        internal string Format(string key, params object[] args) =>
            string.Format(CultureInfo.InvariantCulture, Messages[key], args);
    }
}
