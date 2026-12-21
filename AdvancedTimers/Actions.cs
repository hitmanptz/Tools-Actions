using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AdvancedTimers
{
    public sealed class ActionChoice
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name;

        // GetActions exposes identity and state, but not the sub-action tree.
        internal string Warning(string path)
        {
            try
            {
                using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new JsonTextReader(new StreamReader(stream)))
                {
                    var root = JToken.ReadFrom(reader);
                    var actions = root as JArray ?? root["actions"] as JArray ?? root.SelectToken("data.actions") as JArray;
                    var match = actions?.OfType<JObject>().FirstOrDefault(a =>
                        Guid.TryParse((string)a["id"], out var id) && id == Id);
                    if (match != null)
                        return HasSend(match["subActions"]) ? null :
                            "No enabled Send Message or Announcement sub-action found. This timer sends no message itself.";
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (JsonException) { }
            return "Cannot verify this action in actions.json. Check its Send Message sub-actions before enabling.";
        }

        private static bool HasSend(JToken token)
        {
            if (token is JArray array) return array.Any(HasSend);
            if (!(token is JObject item) || string.Equals((string)item["enabled"], "false", StringComparison.OrdinalIgnoreCase))
                return false;

            switch ((string)item["type"])
            {
                case "10":    // Twitch message
                case "23":    // Twitch announcement
                case "4001":  // YouTube message
                case "35001": // Kick message
                    return true;
            }
            return item.Properties().Any(p => p.Value is JContainer && HasSend(p.Value));
        }
    }
}
