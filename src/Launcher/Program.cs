using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;

namespace Flamingo64
{
    public static class Program
    {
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
