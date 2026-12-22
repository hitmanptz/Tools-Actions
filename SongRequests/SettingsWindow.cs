using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ToolsActions.Hosting;
using ToolsActions.Hosting.Theming;
using static ToolsActions.Hosting.Theming.UiFactory;

namespace SongRequests
{
    public sealed partial class SongService
    {
        public SongService(Action<string> log)
            : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "song_requests.json"),
                token => Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token),
                    null, DataProtectionScope.CurrentUser)),
                data => Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(data),
                    null, DataProtectionScope.CurrentUser)), log)
        {
        }

        public void Open() =>
            WindowHost.OpenWindow("song-requests", () => new SettingsWindow(settings, Save), log);
    }

    internal sealed class SettingsWindow : ThemedWindow
    {
        private readonly Dictionary<string, TextBox> fields = new Dictionary<string, TextBox>();

        internal SettingsWindow(Settings current, Action<Settings, string, bool> save)
        {
            Title = "Song Requests for Cider";
            Width = 700;
            Height = 720;
            MinWidth = 500;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var root = new DockPanel { Margin = new Thickness(20) };
            Content = root;
            var enabled = new CheckBox { Content = "Enable song requests (!sr)", IsChecked = current.Enabled };
            var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            DockPanel.SetDock(enabled, Dock.Right);
            heading.Children.Add(enabled);
            heading.Children.Add(SectionTitle("Song Requests"));
            DockPanel.SetDock(heading, Dock.Top);
            root.Children.Add(heading);

            var feedback = StatusText();
            var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            var apply = PrimaryButton("Save settings");
            var reset = SecondaryButton("Reset messages");
            reset.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(apply, Dock.Right);
            DockPanel.SetDock(reset, Dock.Left);
            footer.Children.Add(apply);
            footer.Children.Add(reset);
            footer.Children.Add(feedback);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            var body = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var credentials = new StackPanel();
            credentials.Children.Add(SectionTitle("Cider API token"));
            credentials.Children.Add(StatusText("Use Playback, Library and Queue permissions. Saved for this Windows account."));
            var password = new PasswordBox { Margin = new Thickness(0, 10, 0, 6), Padding = new Thickness(6) };
            var hint = StatusText();
            var remove = new CheckBox { Content = "Remove saved token", Margin = new Thickness(0, 8, 0, 0) };
            remove.Checked += (s, e) => { password.Clear(); password.IsEnabled = false; };
            remove.Unchecked += (s, e) => password.IsEnabled = true;
            credentials.Children.Add(password);
            credentials.Children.Add(hint);
            credentials.Children.Add(remove);
            body.Children.Add(Card(credentials));
            Action<Settings> refresh = value =>
            {
                password.Clear();
                remove.IsChecked = false;
                remove.IsEnabled = !string.IsNullOrEmpty(value.ProtectedToken);
                hint.Text = remove.IsEnabled ? "Token saved. Leave blank to keep it, or paste a replacement."
                    : "No token saved. Paste your token above and save.";
            };
            refresh(current);
            body.Children.Add(SectionTitle("Chat messages", new Thickness(0, 16, 0, 6)));
            body.Children.Add(StatusText("Use {user} for the viewer. Leave a reply blank to mute it. Turning requests off keeps !song available."));
            Add(body, current, "NowPlaying", "!song  /  Current track   {title}  {artist}");
            Add(body, current, "Queued", "!sr  /  Added to queue   {title}  {artist}");
            Add(body, current, "OrderUnconfirmed", "Added but queue order not confirmed");
            Add(body, current, "Open", "!srstatus  /  Requests open");
            Add(body, current, "Closed", "!sr and !srstatus  /  Requests closed");
            Add(body, current, "Usage", "Usage and invalid input");
            Add(body, current, "NoMatch", "No Apple Music match");
            Add(body, current, "AppleLink", "Invalid Apple Music link");
            Add(body, current, "SpotifyLink", "Invalid Spotify link");
            Add(body, current, "SpotifyUnavailable", "Spotify metadata unavailable");
            Add(body, current, "NotConfigured", "Token not configured");
            Add(body, current, "AccessDenied", "Cider access denied");
            Add(body, current, "Failed", "Request failed");
            reset.Click += (s, e) =>
            {
                var defaults = Settings.Defaults();
                foreach (var field in fields) field.Value.Text = defaults.Messages[field.Key];
                SetStatus(feedback, "Defaults loaded. Save to apply.", StatusTone.Warning);
            };
            apply.Click += (s, e) =>
            {
                try
                {
                    var next = new Settings
                    {
                        Enabled = enabled.IsChecked == true,
                        Messages = fields.ToDictionary(f => f.Key, f => f.Value.Text.Trim())
                    };
                    save(next, password.Password, remove.IsChecked == true);
                    refresh(next);
                    SetStatus(feedback, "Settings saved.", StatusTone.Success);
                }
                catch (Exception ex) { SetStatus(feedback, ex.Message, StatusTone.Error); }
            };
        }

        private void Add(StackPanel body, Settings current, string key, string label)
        {
            var box = new TextBox { Text = current.Messages[key], TextWrapping = TextWrapping.Wrap, MaxLength = 500 };
            fields.Add(key, box);
            body.Children.Add(FieldLabel(label, new Thickness(0, 14, 0, 4)));
            body.Children.Add(box);
        }
    }
}
