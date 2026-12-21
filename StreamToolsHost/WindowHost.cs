using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using ToolsActions.Hosting.Theming;

namespace ToolsActions.Hosting
{
    public static class WindowHost
    {
        private static readonly Dictionary<string, Session> Sessions =
            new Dictionary<string, Session>(StringComparer.OrdinalIgnoreCase);

        public static ThemeEngine Theme => ThemeEngine.Instance;

        /// <summary>Creates a tool's window on an STA thread or activates its existing window.</summary>
        public static void OpenWindow(string toolId, Func<Window> createWindow, Action<string> logError)
        {
            if (string.IsNullOrWhiteSpace(toolId))
                throw new ArgumentException("A tool ID is required.", nameof(toolId));
            if (createWindow == null)
                throw new ArgumentNullException(nameof(createWindow));
            if (logError == null)
                throw new ArgumentNullException(nameof(logError));

            toolId = toolId.Trim();
            lock (Sessions)
            {
                if (Sessions.TryGetValue(toolId, out var existing))
                {
                    existing.Activate();
                    return;
                }

                var session = new Session(toolId, logError);
                var thread = new Thread(() => session.Run(createWindow))
                {
                    IsBackground = true,
                    Name = "StreamToolsHost: " + toolId
                };
                thread.SetApartmentState(ApartmentState.STA);
                Sessions.Add(toolId, session);
                try
                {
                    thread.Start();
                }
                catch
                {
                    Sessions.Remove(toolId);
                    throw;
                }
            }
        }

        private sealed class Session
        {
            private readonly string id;
            private readonly Action<string> logError;
            private Window window;

            public Session(string id, Action<string> logError)
            {
                this.id = id;
                this.logError = logError;
            }

            public void Activate()
            {
                if (window == null) return; // The factory is still running.
                window.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!window.IsLoaded) return;
                    if (!window.IsVisible) window.Show();
                    if (window.WindowState == WindowState.Minimized)
                        window.WindowState = WindowState.Normal;
                    window.Activate();
                }));
            }

            public void Run(Func<Window> createWindow)
            {
                var dispatcher = Dispatcher.CurrentDispatcher;
                try
                {
                    var created = createWindow();
                    if (created == null || created.Dispatcher != dispatcher || created.IsLoaded)
                        throw new InvalidOperationException("The factory must construct a new, unshown window on the host thread.");

                    created.Closed += (sender, args) =>
                    {
                        Release();
                        dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                    };
                    Theme.Attach(created);
                    lock (Sessions)
                        window = created;
                    created.Show();
                    Dispatcher.Run();
                }
                catch (Exception ex)
                {
                    logError("[" + id + "] " + ex);
                }
                finally
                {
                    Release();
                    if (!dispatcher.HasShutdownStarted)
                        dispatcher.InvokeShutdown();
                }
            }

            private void Release()
            {
                lock (Sessions)
                {
                    // A new session may have started while the previous dispatcher shut down.
                    if (Sessions.TryGetValue(id, out var current) && current == this)
                        Sessions.Remove(id);
                }
            }
        }
    }
}
