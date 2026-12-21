using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ToolsActions.Hosting;
using ToolsActions.Hosting.Theming;
using static ToolsActions.Hosting.Theming.UiFactory;

namespace DuelGame
{
    public sealed partial class DuelSession
    {
        public void Open()
        {
            WindowHost.OpenWindow("duel-game", () => new DuelWindow(settings, Save), log);
        }
    }

    internal sealed class DuelWindow : ThemedWindow
    {
        private readonly CheckBox enabled = new CheckBox { Content = "Enable duels" };
        private readonly CheckBox bot = new CheckBox { Content = "Send as bot" };
        private readonly CheckBox fallback = new CheckBox { Content = "Allow broadcaster fallback" };
        private readonly TextBox timeout = new TextBox { Width = 80, MaxLength = 4 };
        private readonly Dictionary<string, TextBox> messages = new Dictionary<string, TextBox>();
        private readonly TextBlock feedback = StatusText();

        internal DuelWindow(DuelSettings current, Action<DuelSettings> save)
        {
            Title = "Duel Game";
            Width = 720;
            Height = 740;
            MinWidth = 490;
            MinHeight = 400;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var root = new DockPanel { Margin = new Thickness(20) };
            Content = root;
            var heading = SectionTitle("Duel Game");
            heading.FontSize = 22;
            heading.Margin = new Thickness(0, 0, 0, 12);
            DockPanel.SetDock(heading, Dock.Top);
            root.Children.Add(heading);

            var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var apply = PrimaryButton("Save settings");
            var reset = SecondaryButton("Restore defaults");
            reset.Margin = new Thickness(0, 0, 12, 0);
            DockPanel.SetDock(apply, Dock.Right);
            DockPanel.SetDock(reset, Dock.Left);
            footer.Children.Add(apply);
            footer.Children.Add(reset);
            footer.Children.Add(feedback);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            var body = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
            root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var options = new StackPanel();
            var switches = new WrapPanel();
            foreach (var option in new[] { enabled, bot, fallback })
            {
                option.Margin = new Thickness(0, 0, 18, 12);
                switches.Children.Add(option);
            }
            options.Children.Add(switches);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(FieldLabel("Challenge timeout (seconds)", new Thickness(0, 0, 12, 0)));
            row.Children.Add(timeout);
            options.Children.Add(row);
            options.Children.Add(MutedText("Disabling duels cancels pending challenges. Win counts are kept.",
                new Thickness(0, 10, 0, 0)));
            body.Children.Add(Card(options));
            body.Children.Add(SectionTitle("Chat messages", new Thickness(0, 18, 0, 4)));
            body.Children.Add(Subtitle("Use the placeholders shown below each message. Leave a field empty to silence it."));
            AddField(body, "Challenge", "Challenge sent");
            AddField(body, "Result", "Duel result");
            AddField(body, "Rejected", "Challenge declined");
            AddField(body, "Expired", "Challenge expired");
            AddField(body, "MissingTarget", "Missing or invalid opponent");
            AddField(body, "SelfDuel", "Challenging yourself");
            AddField(body, "AlreadyChallenged", "Challenger already in a duel");
            AddField(body, "TargetBusy", "Opponent already in a duel");
            AddField(body, "NoAccept", "Nothing to accept");
            AddField(body, "NoReject", "Nothing to reject");

            LoadFields(current);
            reset.Click += (s, e) =>
            {
                LoadFields(DuelSettings.Defaults());
                SetStatus(feedback, "Defaults loaded. Save to apply.", StatusTone.Warning);
            };
            apply.Click += (s, e) =>
            {
                try
                {
                    save(new DuelSettings
                    {
                        Enabled = enabled.IsChecked == true,
                        UseBot = bot.IsChecked == true,
                        Fallback = fallback.IsChecked == true,
                        TimeoutSeconds = int.TryParse(timeout.Text, out int seconds) ? seconds : 0,
                        Messages = messages.ToDictionary(pair => pair.Key, pair => pair.Value.Text.Trim())
                    });
                    SetStatus(feedback, "Saved", StatusTone.Success);
                }
                catch (Exception ex) { SetStatus(feedback, ex.Message, StatusTone.Error); }
            };
        }

        private void AddField(StackPanel body, string key, string label)
        {
            var box = new TextBox { TextWrapping = TextWrapping.Wrap, MaxLength = 500 };
            messages.Add(key, box);
            body.Children.Add(FieldLabel(label, new Thickness(0, 14, 0, 4)));
            body.Children.Add(box);
            var hints = DuelSettings.Fields[key].Select((name, index) => "{" + index + "} " + name);
            body.Children.Add(MutedText(string.Join("     ", hints), new Thickness(0, 3, 0, 0)));
        }

        private void LoadFields(DuelSettings settings)
        {
            enabled.IsChecked = settings.Enabled;
            bot.IsChecked = settings.UseBot;
            fallback.IsChecked = settings.Fallback;
            timeout.Text = settings.TimeoutSeconds.ToString();
            foreach (var field in messages) field.Value.Text = settings.Messages[field.Key];
        }
    }
}
