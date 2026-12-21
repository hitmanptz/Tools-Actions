using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ToolsActions.Hosting.Theming;
using static ToolsActions.Hosting.Theming.UiFactory;

namespace AdvancedTimers
{
    internal sealed class TimerEditor : ThemedWindow
    {
        private readonly StackPanel fields = new StackPanel();
        private readonly TextBlock notice = StatusText();
        private readonly ComboBox actions = new ComboBox { IsTextSearchEnabled = true };
        private readonly ComboBox mode = new ComboBox { ItemsSource = Enum.GetValues(typeof(Delivery)) };
        private readonly TextBox message = new TextBox { Height = 86, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        internal TimerEditor(TimerService service, ChatTimer current, Func<ChatTimer, bool> save)
        {
            var draft = current?.Copy() ?? new ChatTimer();
            Title = current == null ? "New timer" : "Edit timer";
            Width = 480;
            Height = 620;
            MinWidth = 410;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new DockPanel { Margin = new Thickness(20) };
            Content = root;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0) };
            var cancel = SecondaryButton("Cancel");
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 8, 0);
            var submit = PrimaryButton("Save timer");
            buttons.Children.Add(cancel);
            buttons.Children.Add(submit);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            DockPanel.SetDock(notice, Dock.Bottom);
            root.Children.Add(notice);
            root.Children.Add(new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

            var name = new TextBox { Text = draft.Name };
            var interval = new TextBox { Text = draft.Interval.ToString() };
            var enabled = new CheckBox { Content = "Enabled", IsChecked = draft.Enabled };
            var bypass = new CheckBox { Content = "Ignore viewer message minimum", IsChecked = draft.IgnoreMinimum,
                Margin = new Thickness(0, 12, 0, 16) };
            Field("Timer name", name);
            Field("Interval in minutes (1-60)", interval);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var platforms = Schedule.Platforms.Select(p => new CheckBox
            {
                Content = p.ToString(), Tag = p, IsChecked = draft.Services.HasFlag(p), Margin = new Thickness(0, 0, 16, 0)
            }).ToList();
            foreach (var box in platforms) row.Children.Add(box);
            Field("Services", row);
            Field("Delivery", mode);
            message.Text = draft.Message;
            fields.Children.Add(message);
            fields.Children.Add(actions);
            enabled.Margin = new Thickness(0, 16, 0, 0);
            fields.Children.Add(enabled);
            fields.Children.Add(bypass);

            mode.SelectionChanged += (s, e) =>
            {
                var selected = (Delivery)mode.SelectedItem;
                bool useAction = selected == Delivery.Action;
                actions.Visibility = useAction ? Visibility.Visible : Visibility.Collapsed;
                message.Visibility = useAction ? Visibility.Collapsed : Visibility.Visible;
                SetStatus(notice, selected == Delivery.Announcement
                    ? "Twitch announces. Kick and YouTube receive regular messages." : "");
                if (!useAction) return;
                try
                {
                    var choices = service.Actions();
                    actions.ItemsSource = choices;
                    actions.SelectedItem = choices.FirstOrDefault(a => a.Id == draft.ActionId);
                    if (actions.SelectedItem == null)
                        SetStatus(notice, "Select an enabled Streamer.bot action. The timer will not post a message.", StatusTone.Warning);
                }
                catch (Exception ex) { SetStatus(notice, ex.Message, StatusTone.Error); }
            };
            actions.SelectionChanged += (s, e) =>
            {
                if (actions.SelectedItem is ActionChoice choice)
                {
                    var warning = choice.Warning(Path.Combine(Configuration.Folder, "actions.json"));
                    SetStatus(notice, warning ?? "Runs once. The action handles delivery using %timerPlatforms%.",
                        warning == null ? StatusTone.Normal : StatusTone.Warning);
                }
            };
            mode.SelectedItem = draft.Mode;
            submit.Click += (s, e) =>
            {
                try
                {
                    draft.Name = name.Text.Trim();
                    draft.Interval = int.TryParse(interval.Text, out int minutes) ? minutes : 0;
                    draft.Enabled = enabled.IsChecked == true;
                    draft.IgnoreMinimum = bypass.IsChecked == true;
                    draft.Services = Service.None;
                    foreach (var box in platforms.Where(b => b.IsChecked == true))
                        draft.Services |= (Service)box.Tag;
                    draft.Mode = (Delivery)mode.SelectedItem;
                    draft.Message = draft.Mode == Delivery.Action ? null : message.Text.Trim();
                    draft.ActionId = draft.Mode == Delivery.Action ? (actions.SelectedItem as ActionChoice)?.Id : null;
                    draft.Validate();
                    if (draft.ActionId.HasValue && !service.Actions().Any(a => a.Id == draft.ActionId))
                        throw new InvalidDataException("The action is missing or disabled. Reopen the editor to refresh.");
                    if (save(draft)) DialogResult = true;
                }
                catch (Exception ex) { SetStatus(notice, ex.Message, StatusTone.Error); }
            };
        }

        private void Field(string label, UIElement control)
        {
            fields.Children.Add(FieldLabel(label, new Thickness(0, 0, 0, 5)));
            fields.Children.Add(control);
            fields.Children.Add(new Border { Height = 14 });
        }
    }
}
