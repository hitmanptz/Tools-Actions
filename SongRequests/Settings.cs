using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace SongRequests
{
    internal sealed class Settings
    {
        public bool Enabled { get; set; }
        public string ProtectedToken { get; set; }
        public Dictionary<string, string> Messages { get; set; }

        internal static Settings Defaults()
        {
            using (var stream = typeof(Settings).Assembly.GetManifestResourceStream("SongRequests.Defaults.json"))
            using (var reader = new StreamReader(stream))
                return JsonConvert.DeserializeObject<Settings>(reader.ReadToEnd());
        }

        internal static Settings Load(string path)
        {
            var result = Defaults();
            if (File.Exists(path)) JsonConvert.PopulateObject(File.ReadAllText(path), result);
            result.Validate();
            return result;
        }

        internal void Save(string path)
        {
            Validate();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonConvert.SerializeObject(this, Formatting.Indented));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        private void Validate()
        {
            if (Messages == null) throw new InvalidDataException("Missing message templates.");
            foreach (var pair in Messages)
            {
                var text = pair.Value;
                if (text == null || text.Length > 500 || text.Contains("\n") || text.Contains("\r"))
                    throw new InvalidDataException(pair.Key + ": use a single line of up to 500 characters.");
                text = text.Replace("{user}", "");
                if (pair.Key == "Queued" || pair.Key == "NowPlaying")
                    text = text.Replace("{title}", "").Replace("{artist}", "");
                if (text.Contains("{") || text.Contains("}"))
                    throw new InvalidDataException(pair.Key + ": check the available placeholders.");
            }
        }

        internal string Render(string key, string user, Track track = null)
        {
            return Regex.Replace(Messages[key], @"\{(title|artist|user)\}", match =>
            {
                switch (match.Groups[1].Value)
                {
                    case "title": return track.Title;
                    case "artist": return track.Artist;
                    default: return user ?? "";
                }
            });
        }
    }
}
