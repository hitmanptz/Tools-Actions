using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;

namespace SongRequests
{
    public sealed partial class SongService
    {
        private readonly string path;
        private readonly Func<string, string> protect;
        private readonly Func<string, string> unprotect;
        private readonly Action<string> log;
        private readonly HttpClient http;
        private volatile Settings settings;
        private readonly List<string> pending = new List<string>();
        private readonly object requestOrder = new object();
        private long issued;
        private long serving;

        internal SongService(string path, Func<string, string> protect, Func<string, string> unprotect,
            Action<string> log, HttpClient http = null)
        {
            this.path = path;
            this.protect = protect;
            this.unprotect = unprotect;
            this.log = log;
            this.http = http;
            settings = Settings.Load(path);
        }

        internal void Save(Settings draft, string replacement, bool clear)
        {
            var token = (replacement ?? "").Trim();
            if (token.Contains("\r") || token.Contains("\n"))
                throw new ArgumentException("Paste the token on one line.");
            draft.ProtectedToken = clear ? null : token.Length == 0 ? settings.ProtectedToken : protect(token);
            draft.Save(path);
            // Publish a complete snapshot only after the file has been saved successfully.
            settings = draft;
        }

        private Cider Connect(Settings current)
        {
            if (string.IsNullOrEmpty(current.ProtectedToken)) throw new Cider.Notice("NotConfigured");
            return new Cider(unprotect(current.ProtectedToken), http);
        }

        public string Status(string user)
        {
            var current = settings;
            if (!current.Enabled) return current.Render("Closed", user);
            return current.Render(string.IsNullOrEmpty(current.ProtectedToken) ? "NotConfigured" : "Open", user);
        }

        public string Request(string input, string user)
        {
            var current = settings;
            if (!current.Enabled) return current.Render("Closed", user);
            if (string.IsNullOrWhiteSpace(input)) return current.Render("Usage", user);
            // Take a turn before resolving links so slow Spotify lookups cannot
            // be overtaken by later Apple Music requests. !song never waits here.
            long ticket = Interlocked.Increment(ref issued) - 1;
            lock (requestOrder)
                while (ticket != serving) Monitor.Wait(requestOrder);
            try
            {
                current = settings;
                if (!current.Enabled) return current.Render("Closed", user);
                var song = Connect(current).Queue(input, pending);
                return current.Render("Queued", user, song);
            }
            catch (Cider.Notice notice)
            {
                log("Request: " + notice.Message + (notice.Detail == null ? "" : " - " + notice.Detail));
                return current.Render(notice.Message, user);
            }
            catch (Exception ex)
            {
                log("Request: " + ex.GetType().Name);
                return current.Render("Failed", user);
            }
            finally
            {
                lock (requestOrder)
                {
                    serving++;
                    Monitor.PulseAll(requestOrder);
                }
            }
        }

        public string NowPlaying(string user, out string title, out string artist)
        {
            title = artist = null;
            var current = settings;
            try
            {
                var track = Connect(current).NowPlaying();
                if (track == null) return null;
                title = track.Title;
                artist = track.Artist;
                return current.Render("NowPlaying", user, track);
            }
            catch (Exception ex)
            {
                log("Now playing: " + (ex is Cider.Notice ? ex.Message : ex.GetType().Name));
                return null;
            }
        }
    }
}
