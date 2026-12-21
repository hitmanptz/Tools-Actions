using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using ToolsActions.Hosting.Theming;
using static ToolsActions.Hosting.Theming.UiFactory;

namespace RaidHelper
{
    internal sealed class RaidWindow : ThemedWindow
    {
        private readonly TwitchClient twitch;
        private readonly RaidHistory history;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly DockPanel root = new DockPanel { Margin = new Thickness(22) };
        private readonly DataGrid grid = CreateDataGrid();
        private readonly Button followers = SecondaryButton("Followers");
        private readonly Button raiders = SecondaryButton("Past raiders");
        private readonly Button refresh = SecondaryButton("Refresh");
        private readonly Button search = SecondaryButton("Search live");
        private readonly Button raid = PrimaryButton("Start raid");
        private readonly TextBox query = new TextBox { MaxLength = 100, ToolTip = "Twitch channel name" };
        private readonly TextBlock status = StatusText();
        private readonly TextBlock source = StatusText();
        private List<Channel> directory;
        private List<Channel> matches;
        private Button current;
        private string directoryError;
        private string searchError;
        private bool starting;

        internal RaidWindow(TwitchClient twitch, RaidHistory history)
        {
            this.twitch = twitch;
            this.history = history;
            Title = "Raid Helper";
            Width = 800;
            Height = 620;
            MinWidth = 650;
            MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            current = followers;

            Content = root;
            var header = new StackPanel();
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);
            var heading = SectionTitle("Raid Helper");
            heading.FontSize = 22;
            header.Children.Add(Line(source, heading));
            var input = new DockPanel { Margin = new Thickness(0, 18, 0, 14) };
            input.Children.Add(FieldLabel("Twitch channel", new Thickness(0, 0, 12, 0)));
            search.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(search, Dock.Right);
            input.Children.Add(search);
            input.Children.Add(query);
            header.Children.Add(input);
            var views = new StackPanel { Orientation = Orientation.Horizontal };
            followers.Margin = new Thickness(0, 0, 8, 0);
            views.Children.Add(followers);
            views.Children.Add(raiders);
            header.Children.Add(Line(refresh, views));

            raid.Margin = new Thickness(16, 0, 0, 0);
            raid.IsEnabled = false;
            var footer = Line(raid, status);
            DockPanel.SetDock(footer, Dock.Bottom);
            root.Children.Add(footer);
            grid.Margin = new Thickness(0, 14, 0, 14);
            grid.Columns.Add(TextColumn("Channel", "Name", new DataGridLength(1, DataGridLengthUnitType.Star)));
            var state = TextColumn("Status", "Status", new DataGridLength(108));
            var style = new Style(typeof(TextBlock));
            var live = new DataTrigger { Binding = new Binding("Live"), Value = true };
            live.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension(ThemeKeys.SuccessBrush)));
            live.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
            style.Triggers.Add(live);
            state.ElementStyle = style;
            grid.Columns.Add(state);
            grid.Columns.Add(TextColumn("Raids sent", "Sent", new DataGridLength(116)));
            grid.Columns.Add(TextColumn("Raids received", "Received", new DataGridLength(144)));
            root.Children.Add(grid);

            followers.Click += (s, e) => ShowList(followers);
            raiders.Click += (s, e) => ShowList(raiders);
            refresh.Click += async (s, e) => await RefreshDirectory();
            search.Click += async (s, e) => await Search();
            query.KeyDown += async (s, e) =>
            {
                if (e.Key == Key.Enter && search.IsEnabled) await Search();
            };
            grid.SelectionChanged += (s, e) => UpdateSelection();
            grid.PreviewMouseRightButtonDown += RightClick;
            raid.Click += async (s, e) => await StartRaid(grid.SelectedItem as Channel);
            Loaded += async (s, e) => await RefreshDirectory();
            Closed += (s, e) => lifetime.Cancel();
        }

        private static DockPanel Line(UIElement right, UIElement left)
        {
            var panel = new DockPanel();
            DockPanel.SetDock(right, Dock.Right);
            panel.Children.Add(right);
            panel.Children.Add(left);
            return panel;
        }

        private async Task RefreshDirectory()
        {
            refresh.IsEnabled = false;
            directory = null;
            directoryError = null;
            source.Text = history.UsesStreamTools ? "StreamTools history (read-only)" : "Raid Helper history";
            ShowList(current == raiders ? raiders : followers);
            try
            {
                var cancel = lifetime.Token;
                directory = await Task.Run(() => twitch.Directory(history.Read(), cancel), cancel);
            }
            catch (Exception ex) { directoryError = ex.Message; }
            finally
            {
                refresh.IsEnabled = true;
                if (!lifetime.IsCancellationRequested && current != search) ShowList(current);
            }
        }

        private async Task Search()
        {
            var term = query.Text.Trim().TrimStart('@');
            if (term.Length == 0) { query.Focus(); return; }
            search.IsEnabled = false;
            matches = null;
            searchError = null;
            ShowList(search);
            try { matches = await twitch.Search(term, lifetime.Token); }
            catch (Exception ex) { searchError = ex.Message; }
            finally
            {
                search.IsEnabled = true;
                if (!lifetime.IsCancellationRequested && current == search) ShowList(search);
            }
        }

        private void ShowList(Button view)
        {
            current = view;
            foreach (var button in new[] { followers, raiders, search })
                button.SetResourceReference(StyleProperty, button == view ? ThemeKeys.PrimaryButtonStyle : ThemeKeys.SecondaryButtonStyle);
            var searching = view == search;
            grid.Columns[2].Visibility = grid.Columns[3].Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
            grid.SelectedItem = null;
            grid.ItemsSource = searching ? matches : directory?.Where(c => c.Follower == (view == followers)).ToList();
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            if (starting) return;
            var selected = grid.SelectedItem as Channel;
            raid.IsEnabled = selected?.Live == true;
            if (selected != null)
            {
                SetStatus(status, selected.Name + (selected.Live ? " is live." : " is offline."));
                return;
            }
            var error = current == search ? searchError : directoryError;
            if (error != null) SetStatus(status, error, StatusTone.Error);
            else if (grid.ItemsSource == null) SetStatus(status, current == search ? "Searching Twitch..." : "Loading followers and live status...");
            else if (grid.Items.Count == 0) SetStatus(status, current == search ? "No live channels found." :
                current == followers ? "No followers found." : "No past raiders outside your followers.");
            else SetStatus(status, grid.Items.Count + " channels. Select a live channel to raid.");
        }

        private void RightClick(object sender, MouseButtonEventArgs e)
        {
            var row = ItemsControl.ContainerFromElement(grid, e.OriginalSource as DependencyObject) as DataGridRow;
            if (starting || !(row?.Item is Channel channel)) return;
            e.Handled = true;
            grid.SelectedItem = channel;
            var item = new MenuItem { Header = "Raid " + channel.Name, IsEnabled = channel.Live };
            item.Click += async (s, args) => await StartRaid(channel);
            var menu = new ContextMenu { PlacementTarget = row };
            menu.Items.Add(item);
            menu.IsOpen = true;
        }

        private async Task StartRaid(Channel channel)
        {
            if (starting || channel?.Live != true) return;
            starting = true;
            raid.IsEnabled = false;
            root.IsEnabled = false;
            SetStatus(status, "Checking " + channel.Name + " on Twitch...");
            try
            {
                await twitch.Raid(channel, lifetime.Token);
                if (!lifetime.IsCancellationRequested) Close();
            }
            catch (Exception ex)
            {
                if (lifetime.IsCancellationRequested) return;
                starting = false;
                root.IsEnabled = true;
                grid.SelectedItem = null;
                SetStatus(status, ex.Message, StatusTone.Error);
            }
        }
    }
}
