using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace Flamingo64
{
    public static class Program
    {
        static Mutex _instance;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string className, string windowName);
        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);

        [STAThread]
        public static void Main(string[] args)
        {
            bool demo = false;
            string screenshot = null;
            string page = "home";
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--demo", StringComparison.OrdinalIgnoreCase)) demo = true;
                else if (arg.StartsWith("--screenshot", StringComparison.OrdinalIgnoreCase))
                {
                    int eq = arg.IndexOf('=');
                    if (eq > 0) screenshot = arg.Substring(eq + 1);
                }
                else if (arg.StartsWith("--page=", StringComparison.OrdinalIgnoreCase))
                {
                    page = arg.Substring(7);
                }
            }

            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                try
                {
                    Paths.Ensure();
                    File.AppendAllText(Path.Combine(Paths.Logs, "crash.log"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + e.ExceptionObject + Environment.NewLine);
                }
                catch { }
            };

            // Una sola instancia: dos launcher a la vez extraen el mismo paquete y
            // escriben settings.ini/launcher.ini a la vez.
            bool created = false;
            if (!demo && string.IsNullOrEmpty(screenshot))
            {
                _instance = new Mutex(true, "Local\\Flamingo64-Launcher", out created);
                if (!created)
                {
                    IntPtr running = FindWindow(null, "Flamingo64 · Launcher");
                    if (running != IntPtr.Zero)
                    {
                        ShowWindow(running, 9); // SW_RESTORE
                        SetForegroundWindow(running);
                    }
                    MessageBox.Show("Flamingo64 ya está abierto.", "Flamingo64", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
            }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;

            try
            {
                MainWindow window = new MainWindow(demo);
                if (!string.IsNullOrEmpty(screenshot))
                {
                    window.SaveScreenshot(screenshot, page);
                    app.Shutdown();
                    return;
                }
                app.Run(window);
            }
            catch (Exception ex)
            {
                try
                {
                    Paths.Ensure();
                    File.AppendAllText(Path.Combine(Paths.Logs, "crash.log"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + ex + Environment.NewLine);
                }
                catch { }
                MessageBox.Show("Flamingo64 no pudo iniciarse.\n\n" + ex.Message +
                    "\n\nEl detalle está en " + Path.Combine(Paths.Logs, "crash.log"),
                    "Flamingo64", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
