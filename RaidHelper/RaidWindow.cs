using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
        private readonly Button following = SecondaryButton("Following");
        private readonly Button followers = SecondaryButton("Followers");
        private readonly Button raiders = SecondaryButton("Past raiders");
        private readonly Button refresh = SecondaryButton("Refresh");
        private readonly Button search = SecondaryButton("Search live");
        private readonly Button raid = PrimaryButton("Start raid");
        private readonly TextBox query = new TextBox { MaxLength = 100, ToolTip = "Twitch channel name" };
        private readonly ListBox suggestions = new ListBox { DisplayMemberPath = "Name", MaxHeight = 225 };
        private readonly Popup popup = new Popup { Placement = PlacementMode.Bottom };
        private CancellationTokenSource lookup;
        private readonly TextBlock status = StatusText();
        private readonly TextBlock source = StatusText();
        private sealed class DirectoryState
        {
            public List<Channel> Channels;
            public string Error;
            public bool Loading;
        }

        private readonly DirectoryState followed = new DirectoryState();
        private readonly DirectoryState audience = new DirectoryState();
        private DirectoryState ActiveDirectory => current == following ? followed : audience;
        private List<Channel> matches;
        private Button current;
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
            current = following;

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
            popup.PlacementTarget = query;
            popup.Child = suggestions;
            input.Children.Add(popup);
            input.Children.Add(query);
            header.Children.Add(input);
            var views = new StackPanel { Orientation = Orientation.Horizontal };
            following.Margin = new Thickness(0, 0, 8, 0);
            followers.Margin = new Thickness(0, 0, 8, 0);
            views.Children.Add(following);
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

            foreach (var tab in new[] { following, followers, raiders })
                tab.Click += async (s, e) => await LoadView(tab);
            refresh.Click += async (s, e) =>
            {
                if (current == search) await Search();
                else await LoadView(current, true);
            };
            search.Click += async (s, e) => await Search();
            query.TextChanged += async (s, e) =>
            {
                if (query.IsKeyboardFocused) await Search(true);
            };
            query.PreviewKeyDown += QueryKeyDown;
            query.LostKeyboardFocus += (s, e) => DismissSuggestions();
            Deactivated += (s, e) => DismissSuggestions();
            suggestions.PreviewMouseLeftButtonDown += (s, e) =>
            {
                var row = ItemsControl.ContainerFromElement(suggestions, e.OriginalSource as DependencyObject) as ListBoxItem;
                if (!(row?.Content is Channel channel)) return;
                e.Handled = true;
                Complete(channel);
            };
            grid.SelectionChanged += (s, e) => UpdateSelection();
            grid.PreviewMouseRightButtonDown += RightClick;
            raid.Click += async (s, e) => await StartRaid(grid.SelectedItem as Channel);
            Loaded += async (s, e) => await LoadView(following);
            Closed += (s, e) => { popup.IsOpen = false; lifetime.Cancel(); };
        }

        private static DockPanel Line(UIElement right, UIElement left)
        {
            var panel = new DockPanel();
            DockPanel.SetDock(right, Dock.Right);
            panel.Children.Add(right);
            panel.Children.Add(left);
            return panel;
        }

        private async Task LoadView(Button view, bool reload = false)
        {
            DismissSuggestions();
            var state = view == following ? followed : audience;
            if (state.Loading || (!reload && state.Channels != null))
            {
                ShowList(view);
                return;
            }
            state.Loading = true;
            state.Channels = null;
            state.Error = null;
            source.Text = history.UsesStreamTools ? "StreamTools history (read-only)" : "Raid Helper history";
            ShowList(view);
            try
            {
                var cancel = lifetime.Token;
                state.Channels = await Task.Run(() => twitch.Directory(history.Read(), cancel, state == followed), cancel);
            }
            catch (Exception ex) { state.Error = ex.Message; }
            finally
            {
                state.Loading = false;
                if (!lifetime.IsCancellationRequested && current != search && state == ActiveDirectory) ShowList(current);
            }
        }

        private void DismissSuggestions()
        {
            popup.IsOpen = false;
            lookup?.Cancel();
        }

        private async void QueryKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                if (popup.IsOpen && suggestions.SelectedItem is Channel channel) Complete(channel);
                else await Search();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                DismissSuggestions();
            }
            else if (popup.IsOpen && (e.Key == Key.Down || e.Key == Key.Up))
            {
                e.Handled = true;
                int next = suggestions.SelectedIndex + (e.Key == Key.Down ? 1 : -1);
                suggestions.SelectedIndex = Math.Max(0, Math.Min(next, suggestions.Items.Count - 1));
                suggestions.ScrollIntoView(suggestions.SelectedItem);
            }
        }

        private void Complete(Channel channel)
        {
            DismissSuggestions();
            matches = suggestions.ItemsSource.Cast<Channel>().ToList();
            searchError = null;
            ShowList(search);
            grid.SelectedItem = channel;
            grid.ScrollIntoView(channel);
            grid.Focus();
            query.Text = channel.Name;
        }

        private async Task Search(bool suggest = false)
        {
            DismissSuggestions();
            var term = query.Text.Trim().TrimStart('@');
            if (term.Length == 0 || (suggest && term.Length < 2)) return;
            if (!suggest)
            {
                grid.SelectedItem = null;
                SetStatus(status, "Searching Twitch...");
            }
            using (var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token))
            {
                lookup = request;
                try
                {
                    if (suggest) await Task.Delay(400, request.Token);
                    request.Token.ThrowIfCancellationRequested();
                    var results = await twitch.Search(term, request.Token, suggest);
                    request.Token.ThrowIfCancellationRequested();
                    if (suggest)
                    {
                        suggestions.ItemsSource = results;
                        suggestions.SelectedIndex = -1;
                        popup.Width = query.ActualWidth;
                        popup.IsOpen = results.Count > 0;
                    }
                    else
                    {
                        matches = results;
                        searchError = null;
                        ShowList(search);
                    }
                }
                catch (OperationCanceledException) when (request.IsCancellationRequested)
                {
                    if (!suggest && lookup == request && !lifetime.IsCancellationRequested) UpdateSelection();
                }
                catch (Exception ex)
                {
                    if (request.IsCancellationRequested) return;
                    if (suggest) SetStatus(status, ex.Message, StatusTone.Error);
                    else
                    {
                        matches = null;
                        searchError = ex.Message;
                        ShowList(search);
                    }
                }
                finally
                {
                    if (lookup == request) lookup = null;
                }
            }
        }

        private void ShowList(Button view)
        {
            current = view;
            foreach (var button in new[] { following, followers, raiders, search })
                button.SetResourceReference(StyleProperty, button == view ? ThemeKeys.PrimaryButtonStyle : ThemeKeys.SecondaryButtonStyle);
            var searching = view == search;
            refresh.IsEnabled = searching || !ActiveDirectory.Loading;
            grid.Columns[2].Visibility = grid.Columns[3].Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
            grid.SelectedItem = null;
            grid.ItemsSource = searching ? matches : view == following ? followed.Channels :
                audience.Channels?.Where(c => c.Follower == (view == followers)).ToList();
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
            var error = current == search ? searchError : ActiveDirectory.Error;
            if (error != null) SetStatus(status, error, StatusTone.Error);
            else if (grid.ItemsSource == null) SetStatus(status, "Loading channels and live status...");
            else if (grid.Items.Count == 0) SetStatus(status, current == search ? "No live channels found." :
                current == following ? "You aren't following any channels." :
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
            DismissSuggestions();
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
