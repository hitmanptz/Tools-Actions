using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ToolsActions.Hosting.Theming;
using static ToolsActions.Hosting.Theming.UiFactory;

namespace AdvancedTimers
{
    internal sealed class TimersWindow : ThemedWindow
    {
        private readonly TimerService service;
        private readonly DataGrid list = CreateDataGrid();
        private readonly TextBox minimum = new TextBox { Width = 72 };
        private readonly TextBlock feedback = StatusText();

        internal TimersWindow(TimerService service)
        {
            this.service = service;
            Title = "Advanced Timers";
            Width = 880;
            Height = 590;
            MinWidth = 750;
            MinHeight = 460;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var root = new DockPanel { Margin = new Thickness(22) };
            Content = root;
            var heading = SectionTitle("Advanced Timers");
            heading.FontSize = 22;
            var add = PrimaryButton("+ New timer");
            add.Click += (s, e) => Edit(null);
            var header = new DockPanel();
            DockPanel.SetDock(add, Dock.Right);
            header.Children.Add(add);
            header.Children.Add(heading);
            DockTop(root, header);

            var live = StatusText(service.Status);
            live.Margin = new Thickness(0, 6, 0, 18);
            DockTop(root, live);
            var refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            refresh.Tick += (s, e) => live.Text = service.Status;
            Closed += (s, e) => refresh.Stop();
            refresh.Start();

            minimum.Text = service.Settings.MinimumMessages.ToString();
            var apply = SecondaryButton("Apply");
            apply.Click += (s, e) =>
            {
                if (!int.TryParse(minimum.Text, out int count) || count < 0)
                {
                    SetStatus(feedback, "Enter a non-negative whole number.", StatusTone.Error);
                    return;
                }
                Save(new Configuration { MinimumMessages = count, Timers = service.Settings.Timers });
            };
            var rules = new StackPanel { Orientation = Orientation.Horizontal };
            rules.Children.Add(FieldLabel("Viewer messages between bot posts", new Thickness(0, 0, 14, 0)));
            rules.Children.Add(minimum);
            apply.Margin = new Thickness(8, 0, 14, 0);
            rules.Children.Add(apply);
            rules.Children.Add(FieldLabel("Per service. Set to 0 to disable."));
            DockTop(root, Card(rules, margin: new Thickness(0, 0, 0, 16)));

            var edit = SecondaryButton("Edit");
            var toggle = SecondaryButton("Disable");
            var delete = DangerButton("Delete");
            var controls = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var button in new[] { edit, toggle, delete })
            {
                button.IsEnabled = false;
                button.Margin = new Thickness(0, 0, 8, 0);
                controls.Children.Add(button);
            }
            var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            footer.Children.Add(controls);
            footer.Children.Add(feedback);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);

            list.Columns.Add(TextColumn("Timer", "Name", new DataGridLength(2, DataGridLengthUnitType.Star)));
            list.Columns.Add(TextColumn("Interval", "Frequency", new DataGridLength(95)));
            list.Columns.Add(TextColumn("Services", "Services", new DataGridLength(200)));
            list.Columns.Add(TextColumn("Delivery", "Mode", new DataGridLength(145)));
            list.Columns.Add(TextColumn("State", "State", new DataGridLength(75)));
            list.ItemsSource = service.Settings.Timers;
            root.Children.Add(list);
            list.SelectionChanged += (s, e) =>
            {
                var selected = list.SelectedItem as ChatTimer;
                edit.IsEnabled = toggle.IsEnabled = delete.IsEnabled = selected != null;
                toggle.Content = selected?.Enabled == true ? "Disable" : "Enable";
            };
            edit.Click += (s, e) => Edit((ChatTimer)list.SelectedItem);
            toggle.Click += (s, e) =>
            {
                var current = (ChatTimer)list.SelectedItem;
                var changed = current.Copy();
                changed.Enabled = !current.Enabled;
                Replace(current, changed);
            };
            delete.Click += (s, e) =>
            {
                var current = (ChatTimer)list.SelectedItem;
                if (MessageBox.Show(this, "Delete " + current.Name + "?", Title, MessageBoxButton.YesNo,
                    MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    Replace(current, null);
            };
            SetStatus(feedback, "Live services only. Timers start on the hour and share one slot per minute.");
        }

        private static void DockTop(DockPanel root, UIElement element)
        {
            DockPanel.SetDock(element, Dock.Top);
            root.Children.Add(element);
        }

        private void Edit(ChatTimer current)
        {
            var editor = new TimerEditor(service, current, draft => Replace(current, draft)) { Owner = this };
            editor.ShowDialog();
        }

        private bool Replace(ChatTimer current, ChatTimer replacement)
        {
            var items = service.Settings.Timers.ToList();
            if (current == null) items.Add(replacement);
            else if (replacement == null) items.Remove(current);
            else items[items.IndexOf(current)] = replacement;
            if (!Save(new Configuration { MinimumMessages = service.Settings.MinimumMessages, Timers = items }))
                return false;
            list.SelectedItem = replacement;
            return true;
        }

        private bool Save(Configuration next)
        {
            try
            {
                service.Save(next);
                list.ItemsSource = next.Timers;
                SetStatus(feedback, "Saved", StatusTone.Success);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Could not save timers", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }
    }
}
