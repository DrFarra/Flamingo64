using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace Flamingo64
{
    public static class Paths
    {
        public static string Home
        {
            get
            {
                string over = Environment.GetEnvironmentVariable("FLAMINGO64_HOME");
                if (!string.IsNullOrEmpty(over)) return over;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Flamingo64");
            }
        }

        public static string Foxhound { get { return Path.Combine(Home, "Foxhound"); } }
        public static string FoxhoundExe { get { return Path.Combine(Foxhound, "Foxhound.exe"); } }
        public static string VictoryExe { get { return Path.Combine(Foxhound, "victory.exe"); } }
        public static string ProfileToml { get { return Path.Combine(Foxhound, "profile.toml"); } }
        public static string PipelinesBin { get { return Path.Combine(Foxhound, "pipelines.bin"); } }
        public static string BcpackTables { get { return Path.Combine(Foxhound, "bcpack-tables.bin"); } }
        public static string Streamline { get { return Path.Combine(Foxhound, "streamline"); } }
        public static string StreamlineX64 { get { return Path.Combine(Streamline, "bin", "x64"); } }
        public static string Interposer { get { return Path.Combine(StreamlineX64, "sl.interposer.dll"); } }
        public static string D3D12 { get { return Path.Combine(Foxhound, "D3D12"); } }
        public static string Logs { get { return Path.Combine(Home, "logs"); } }
        public static string Downloads { get { return Path.Combine(Home, "downloads"); } }
        public static string SettingsFile { get { return Path.Combine(Home, "settings.ini"); } }
        public static string PayloadMarker { get { return Path.Combine(Home, ".payload"); } }

        public static string FoxhoundIni
        {
            get
            {
                string over = Environment.GetEnvironmentVariable("FLAMINGO64_FOXHOUND_INI");
                if (!string.IsNullOrEmpty(over)) return over;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "foxhound", "launcher.ini");
            }
        }

        public static void Ensure()
        {
            Directory.CreateDirectory(Home);
            Directory.CreateDirectory(Logs);
            Directory.CreateDirectory(Downloads);
        }
    }

    public static class Log
    {
        static readonly object Gate = new object();
        public static readonly List<string> Lines = new List<string>();
        public static event Action<string, string> Added;

        public static string FilePath
        {
            get { return Path.Combine(Paths.Logs, "launcher-" + DateTime.Now.ToString("yyyyMMdd") + ".log"); }
        }

        public static void Info(string message) { Write("info", message); }
        public static void Warn(string message) { Write("warn", message); }
        public static void Error(string message) { Write("error", message); }

        public static void Write(string level, string message)
        {
            string stamp = DateTime.Now.ToString("HH:mm:ss");
            lock (Gate)
            {
                Lines.Add(level + "|" + stamp + "  " + message);
                if (Lines.Count > 4000) Lines.RemoveRange(0, Lines.Count - 4000);
                try
                {
                    Paths.Ensure();
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " + message + Environment.NewLine, new UTF8Encoding(false));
                }
                catch { }
            }
            Action<string, string> handler = Added;
            if (handler != null)
            {
                try { handler(level, stamp + "  " + message); } catch { }
            }
        }
    }

    public class LauncherSettings
    {
        public string GameDir = "";
        public string Preset = "c";
        public string Resolution = "1440";
        public string Dlss = "off";
        public string Fps = "title";
        public string Textures = "auto";
        public string PcMemory = "save";
        public string CacheDir = "";
        public bool FpsCounter = false;
        public bool Stats = false;
        public bool MemoryTiled = false;
        public bool MemoryMap = false;
        public bool AutoPrepare = true;
        public bool Prepared = false;
        public string PreparedStamp = "";
        public string LastProfileHash = "";
        public bool PageFileDeclined = false;

        public string EffectiveCacheDir
        {
            get { return string.IsNullOrEmpty(CacheDir) ? Path.Combine(Paths.Home, "Cache") : CacheDir; }
        }

        public string ShaderStamp
        {
            get { return "rt=off;water=light;ambient=0.8;tex=" + Textures; }
        }

        public static LauncherSettings Load()
        {
            LauncherSettings s = new LauncherSettings();
            try
            {
                if (!File.Exists(Paths.SettingsFile)) return s;
                foreach (string raw in File.ReadAllLines(Paths.SettingsFile, Encoding.UTF8))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq);
                    string val = Unescape(raw.Substring(eq + 1));
                    switch (key)
                    {
                        case "game_dir": s.GameDir = val; break;
                        case "preset": s.Preset = val; break;
                        case "resolution": s.Resolution = val; break;
                        case "dlss": s.Dlss = val; break;
                        case "fps": s.Fps = val; break;
                        case "textures": s.Textures = val; break;
                        case "pc_memory": s.PcMemory = val; break;
                        case "cache_dir": s.CacheDir = val; break;
                        case "fps_counter": s.FpsCounter = val == "1"; break;
                        case "stats": s.Stats = val == "1"; break;
                        case "memory_tiled": s.MemoryTiled = val == "1"; break;
                        case "memory_map": s.MemoryMap = val == "1"; break;
                        case "auto_prepare": s.AutoPrepare = val != "0"; break;
                        case "prepared": s.Prepared = val == "1"; break;
                        case "prepared_stamp": s.PreparedStamp = val; break;
                        case "last_profile_hash": s.LastProfileHash = val; break;
                        case "pagefile_declined": s.PageFileDeclined = val == "1"; break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("No se pudieron leer los ajustes: " + e.Message);
            }
            if (s.Prepared && s.PreparedStamp != s.ShaderStamp) s.Prepared = false;
            return s;
        }

        public void Save()
        {
            try
            {
                Paths.Ensure();
                SortedDictionary<string, string> map = new SortedDictionary<string, string>(StringComparer.Ordinal);
                map["game_dir"] = GameDir;
                map["preset"] = Preset;
                map["resolution"] = Resolution;
                map["dlss"] = Dlss;
                map["fps"] = Fps;
                map["textures"] = Textures;
                map["pc_memory"] = PcMemory;
                map["cache_dir"] = CacheDir;
                map["fps_counter"] = FpsCounter ? "1" : "0";
                map["stats"] = Stats ? "1" : "0";
                map["memory_tiled"] = MemoryTiled ? "1" : "0";
                map["memory_map"] = MemoryMap ? "1" : "0";
                map["auto_prepare"] = AutoPrepare ? "1" : "0";
                map["prepared"] = Prepared ? "1" : "0";
                map["prepared_stamp"] = PreparedStamp;
                map["last_profile_hash"] = LastProfileHash;
                map["pagefile_declined"] = PageFileDeclined ? "1" : "0";
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, string> p in map) lines.Add(p.Key + "=" + Escape(p.Value));
                File.WriteAllLines(Paths.SettingsFile, lines.ToArray(), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Log.Warn("No se pudieron guardar los ajustes: " + e.Message);
            }
        }

        public static string Escape(string v)
        {
            return (v ?? "").Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n");
        }

        public static string Unescape(string v)
        {
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i] == '\\' && i + 1 < v.Length)
                {
                    i++;
                    b.Append(v[i] == 'n' ? '\n' : v[i]);
                }
                else b.Append(v[i]);
            }
            return b.ToString();
        }
    }

    public class SysInfo
    {
        public string WindowsName = "Windows";
        public string WindowsSub = "";
        public string WindowsBuild = "";
        public bool IsWin11;
        public bool IsWin10;
        public string CpuName = "—";
        public int Cores;
        public int Threads;
        public string GpuName = "—";
        public string GpuDriver = "";
        public string GpuDriverDate = "";
        public double GpuVramGb;
        public bool Nvidia;
        public bool Amd;
        public bool Intel;
        public bool Rtx50;
        public double RamGb;
        public double CommitGb;
        public double PageFileGb;
        public string PageFileText = "Sin datos";
        public bool PageFileAutomatic;
        public bool PageFileOnSsd;
        public string PageFileDrive = "C:";
        // Modo seguro oficial: 16 GB de RAM + 40 GB de page file.
        public bool PageFileSafe { get { return CommitGb >= 52.0; } }
        // Modo 16 GB + 4 GB: el mínimo para intentar el juego con las páginas
        // físicas en archivo y las ventanas por tiles. Es experimental.
        public bool PageFileSmall { get { return RamGb > 0 && RamGb <= 20.0 && PageFileGb > 0 && PageFileGb <= 6.0; } }
        public bool PageFileSmallOk { get { return PageFileSmall && CommitGb >= 19.5; } }
        public bool PageFileOk { get { return CommitGb >= 19.5; } }
        public string GameDrive = "C:";
        public double GameFreeGb;
        public string HomeDrive = "C:";
        public double HomeFreeGb;
        public string GpuWarning = "";
        public bool GpuBlocked;

        [StructLayout(LayoutKind.Sequential)]
        class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        public static SysInfo Detect()
        {
            SysInfo s = new SysInfo();
            s.ReadWindows();
            s.ReadMemory();
            s.ReadCpu();
            s.ReadGpu();
            s.ReadPageFile();
            s.ReadDisks();
            s.BuildWarnings();
            return s;
        }

        void ReadWindows()
        {
            try
            {
                object name = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName", "");
                object display = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "");
                object build = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "");
                object ubr = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", 0);
                WindowsBuild = Convert.ToString(build, CultureInfo.InvariantCulture);
                int b = 0;
                int.TryParse(WindowsBuild, out b);
                IsWin11 = b >= 22000;
                IsWin10 = !IsWin11;
                string baseName = Convert.ToString(name, CultureInfo.InvariantCulture);
                if (IsWin11 && baseName.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                    baseName = baseName.Replace("Windows 10", "Windows 11");
                WindowsName = baseName;
                WindowsSub = "Build " + WindowsBuild + (ubr != null ? "." + Convert.ToString(ubr, CultureInfo.InvariantCulture) : "") +
                             " · " + Convert.ToString(display, CultureInfo.InvariantCulture) +
                             (Environment.Is64BitOperatingSystem ? " · 64 bits" : " · 32 bits");
            }
            catch (Exception e) { Log.Warn("Windows: " + e.Message); }
        }

        void ReadMemory()
        {
            try
            {
                MEMORYSTATUSEX m = new MEMORYSTATUSEX();
                m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(m))
                {
                    RamGb = m.ullTotalPhys / 1073741824.0;
                    CommitGb = m.ullTotalPageFile / 1073741824.0;
                }
            }
            catch (Exception e) { Log.Warn("Memoria: " + e.Message); }
        }

        void ReadCpu()
        {
            try
            {
                object name = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "");
                CpuName = Convert.ToString(name, CultureInfo.InvariantCulture).Trim();
                Threads = Environment.ProcessorCount;
                try
                {
                    using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
                    {
                        foreach (ManagementObject o in q.Get())
                        {
                            Cores = Convert.ToInt32(o["NumberOfCores"], CultureInfo.InvariantCulture);
                            int logical = Convert.ToInt32(o["NumberOfLogicalProcessors"], CultureInfo.InvariantCulture);
                            if (logical > 0) Threads = logical;
                            break;
                        }
                    }
                }
                catch { }
                if (string.IsNullOrEmpty(CpuName)) CpuName = "Procesador x64";
            }
            catch (Exception e) { Log.Warn("CPU: " + e.Message); }
        }

        void ReadGpu()
        {
            try
            {
                string smi = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe");
                if (!File.Exists(smi)) smi = @"C:\Program Files\NVIDIA Corporation\NVSMI\nvidia-smi.exe";
                bool got = false;
                if (File.Exists(smi))
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(smi, "--query-gpu=name,memory.total,driver_version --format=csv,noheader,nounits");
                        psi.UseShellExecute = false;
                        psi.CreateNoWindow = true;
                        psi.RedirectStandardOutput = true;
                        psi.RedirectStandardError = true;
                        using (Process p = Process.Start(psi))
                        {
                            string output = p.StandardOutput.ReadToEnd();
                            p.WaitForExit(5000);
                            string first = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                            if (!string.IsNullOrEmpty(first))
                            {
                                string[] parts = first.Split(',');
                                if (parts.Length >= 2)
                                {
                                    GpuName = parts[0].Trim();
                                    double mb;
                                    if (double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out mb))
                                        GpuVramGb = mb / 1024.0;
                                    if (parts.Length >= 3) GpuDriver = parts[2].Trim();
                                    got = true;
                                }
                            }
                        }
                    }
                    catch { }
                }
                if (!got)
                {
                    using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT Name, DriverVersion, DriverDate, AdapterRAM FROM Win32_VideoController"))
                    {
                        foreach (ManagementObject o in q.Get())
                        {
                            string name = Convert.ToString(o["Name"], CultureInfo.InvariantCulture);
                            if (string.IsNullOrEmpty(name)) continue;
                            if (name.IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            if (name.IndexOf("Remote", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            GpuName = name;
                            GpuDriver = Convert.ToString(o["DriverVersion"], CultureInfo.InvariantCulture);
                            object date = o["DriverDate"];
                            if (date != null)
                            {
                                try { GpuDriverDate = ManagementDateTimeConverter.ToDateTime(date.ToString()).ToString("yyyy-MM-dd"); }
                                catch { }
                            }
                            try
                            {
                                double bytes = Convert.ToDouble(o["AdapterRAM"], CultureInfo.InvariantCulture);
                                if (bytes > 0) GpuVramGb = bytes / 1073741824.0;
                            }
                            catch { }
                            break;
                        }
                    }
                }
                Nvidia = GpuName.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 || GpuName.IndexOf("GeForce", StringComparison.OrdinalIgnoreCase) >= 0;
                Amd = GpuName.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0 || GpuName.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0;
                Intel = GpuName.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;
                Rtx50 = Regex.IsMatch(GpuName, @"RTX\s*50\d\d", RegexOptions.IgnoreCase);
            }
            catch (Exception e) { Log.Warn("GPU: " + e.Message); }
        }

        void ReadPageFile()
        {
            try
            {
                double allocated = 0;
                int count = 0;
                string where = "";
                using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT Name, AllocatedBaseSize FROM Win32_PageFileUsage"))
                {
                    foreach (ManagementObject o in q.Get())
                    {
                        double mb = 0;
                        try { mb = Convert.ToDouble(o["AllocatedBaseSize"], CultureInfo.InvariantCulture); } catch { }
                        allocated += mb / 1024.0;
                        where = Convert.ToString(o["Name"], CultureInfo.InvariantCulture);
                        count++;
                    }
                }
                PageFileGb = allocated;
                if (count > 0)
                {
                    PageFileText = string.Format(CultureInfo.InvariantCulture, "{0:0.#} GB · {1}", allocated, where);
                    try { PageFileDrive = Path.GetPathRoot(where); } catch { }
                    if (!string.IsNullOrEmpty(PageFileDrive))
                        PageFileOnSsd = PageFile.MediaTypeOfDrive(PageFileDrive) == 4;
                }
                else PageFileText = "Sin page file";

                try
                {
                    using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT AutomaticManagedPagefile FROM Win32_ComputerSystem"))
                    {
                        foreach (ManagementObject o in q.Get())
                        {
                            PageFileAutomatic = Convert.ToBoolean(o["AutomaticManagedPagefile"], CultureInfo.InvariantCulture);
                            break;
                        }
                    }
                }
                catch { }

                if (PageFileAutomatic) PageFileText = string.Format(CultureInfo.InvariantCulture, "{0:0.#} GB · gestionado por Windows", allocated);
            }
            catch (Exception e) { Log.Warn("Page file: " + e.Message); }
        }

        void ReadDisks()
        {
            try
            {
                HomeDrive = Path.GetPathRoot(Paths.Home);
                DriveInfo home = new DriveInfo(HomeDrive);
                HomeFreeGb = home.AvailableFreeSpace / 1073741824.0;
                GameDrive = HomeDrive;
                GameFreeGb = HomeFreeGb;
            }
            catch { }
        }

        public void SetGameDrive(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir)) return;
                string root = Path.GetPathRoot(dir);
                if (string.IsNullOrEmpty(root)) return;
                GameDrive = root;
                DriveInfo d = new DriveInfo(root);
                GameFreeGb = d.AvailableFreeSpace / 1073741824.0;
            }
            catch { }
        }

        void BuildWarnings()
        {
            if (Intel && GpuName.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) < 0)
            {
                GpuWarning = "Esta GPU es Intel integrada y no llega a Shader Model 6.6. Foxhound necesita una RTX 20/30/40/50, una Radeon RX 6000+ o una Intel Arc.";
                GpuBlocked = true;
            }
            else if (Nvidia && Rtx50 && !string.IsNullOrEmpty(GpuDriver))
            {
                double driver = 0;
                double.TryParse(GpuDriver.Split('.')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out driver);
                if (driver > 0 && driver < 570)
                    GpuWarning = "El driver NVIDIA " + GpuDriver + " es anterior a 570. Actualiza el driver para que la RTX 50 exponga Shader Model 6.6 y DLSS 4.";
            }
            else if (GpuVramGb > 0 && GpuVramGb < 7.5)
                GpuWarning = "La GPU tiene menos de 8 GB de VRAM. Usa el preset Series S y DLSS Performance.";
        }
    }

    public class GameInfo
    {
        public string Dir = "";
        public string Exe = "";
        public string ConfigPath = "";
        public bool ExeOk;
        public bool ConfigOk;
        public bool RpfOk;
        public bool SizeOk;
        public int RpfCount;
        public long TotalBytes;
        public string Title = "Grand Theft Auto VI";
        public string TitleId = "";
        public string Version = "";
        public string DeviceFamily = "";

        public bool Valid { get { return ExeOk && ConfigOk && RpfOk; } }

        public static GameInfo Inspect(string dir)
        {
            GameInfo g = new GameInfo();
            if (string.IsNullOrEmpty(dir)) return g;
            try
            {
                if (File.Exists(dir)) dir = Path.GetDirectoryName(dir);
                if (!Directory.Exists(dir)) return g;
                g.Dir = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar);
                g.Exe = Path.Combine(g.Dir, "game_scarlett_master.exe");
                if (!File.Exists(g.Exe))
                {
                    try
                    {
                        string best = null;
                        long bestSize = 0;
                        foreach (string f in Directory.GetFiles(g.Dir, "*.exe", SearchOption.TopDirectoryOnly))
                        {
                            long len = new FileInfo(f).Length;
                            if (len > bestSize && len > 10L * 1024 * 1024) { best = f; bestSize = len; }
                        }
                        if (best != null) g.Exe = best;
                    }
                    catch { }
                }
                g.ExeOk = File.Exists(g.Exe);
                g.ConfigPath = Path.Combine(g.Dir, "MicrosoftGame.Config");
                g.ConfigOk = File.Exists(g.ConfigPath);
                if (g.ConfigOk)
                {
                    try
                    {
                        XmlDocument doc = new XmlDocument();
                        doc.Load(g.ConfigPath);
                        XmlNode game = doc.SelectSingleNode("/Game");
                        if (game != null)
                        {
                            XmlNode titleId = game.SelectSingleNode("TitleId");
                            if (titleId != null) g.TitleId = titleId.InnerText.Trim();
                            XmlNode identity = game.SelectSingleNode("Identity");
                            if (identity != null && identity.Attributes["Version"] != null) g.Version = identity.Attributes["Version"].Value;
                            XmlNode exec = game.SelectSingleNode("ExecutableList/Executable");
                            if (exec != null && exec.Attributes["TargetDeviceFamily"] != null) g.DeviceFamily = exec.Attributes["TargetDeviceFamily"].Value;
                            XmlNode visuals = game.SelectSingleNode("ShellVisuals");
                            if (visuals != null && visuals.Attributes["DefaultDisplayName"] != null) g.Title = visuals.Attributes["DefaultDisplayName"].Value;
                        }
                    }
                    catch (Exception e) { Log.Warn("MicrosoftGame.Config: " + e.Message); }
                }
                try
                {
                    FileInfo[] rpfs = new DirectoryInfo(g.Dir).GetFiles("*.rpf", SearchOption.TopDirectoryOnly);
                    g.RpfCount = rpfs.Length;
                    long total = 0;
                    foreach (FileInfo f in rpfs) total += f.Length;
                    g.TotalBytes = total;
                    g.RpfOk = rpfs.Length >= 5;
                    g.SizeOk = total >= 100L * 1024 * 1024 * 1024;
                }
                catch (Exception e) { Log.Warn("RPF: " + e.Message); }
            }
            catch (Exception e) { Log.Warn("Juego: " + e.Message); }
            return g;
        }

        public static string FindGame(IProgress<string> progress, CancellationToken ct)
        {
            List<string> roots = new List<string>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    roots.Add(d.RootDirectory.FullName);
                    string[] names = new string[] { "Games", "Juegos", "XboxGames", "GTAVI", "GTA VI", "Grand Theft Auto VI" };
                    foreach (string n in names) roots.Add(Path.Combine(d.RootDirectory.FullName, n));
                }
            }
            catch { }
            string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            roots.Add(Path.Combine(user, "Downloads"));
            roots.Add(Path.Combine(user, "Desktop"));
            roots.Add(Path.Combine(user, "Documents"));
            roots.Add(Path.Combine(user, "Games"));
            roots.Add(Path.GetDirectoryName(Paths.Home));

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                if (progress != null) progress.Report("Revisando " + root);
                Queue<string> queue = new Queue<string>();
                Dictionary<string, int> depth = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                queue.Enqueue(root);
                depth[root] = 0;
                int visited = 0;
                while (queue.Count > 0)
                {
                    if (ct.IsCancellationRequested) return null;
                    string dir = queue.Dequeue();
                    if (!seen.Add(dir)) continue;
                    visited++;
                    if (visited > 12000) break;
                    if ((visited % 200) == 0 && progress != null) progress.Report("Revisando " + dir);
                    try
                    {
                        if (File.Exists(Path.Combine(dir, "game_scarlett_master.exe"))) return dir;
                    }
                    catch { }
                    int d0;
                    depth.TryGetValue(dir, out d0);
                    if (d0 >= 3) continue;
                    try
                    {
                        foreach (string sub in Directory.EnumerateDirectories(dir))
                        {
                            string name = Path.GetFileName(sub);
                            if (name.StartsWith("$", StringComparison.Ordinal)) continue;
                            if (name.Equals("Windows", StringComparison.OrdinalIgnoreCase)) continue;
                            if (name.Equals("Program Files", StringComparison.OrdinalIgnoreCase)) continue;
                            if (name.Equals("Program Files (x86)", StringComparison.OrdinalIgnoreCase)) continue;
                            if (name.Equals("ProgramData", StringComparison.OrdinalIgnoreCase)) continue;
                            if (name.Equals("AppData", StringComparison.OrdinalIgnoreCase)) continue;
                            if (name.Equals("node_modules", StringComparison.OrdinalIgnoreCase)) continue;
                            if (name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase)) continue;
                            if (name.Equals("WindowsApps", StringComparison.OrdinalIgnoreCase)) continue;
                            depth[sub] = d0 + 1;
                            queue.Enqueue(sub);
                        }
                    }
                    catch { }
                }
            }
            return null;
        }
    }

    public class DownloadProgress
    {
        public long Received;
        public long Total;
        public double BytesPerSecond;
        public int Percent;
        public TimeSpan Eta;
        public string FileName = "";
    }

    public static class Downloader
    {
        static Downloader()
        {
            try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
            try { ServicePointManager.DefaultConnectionLimit = 8; } catch { }
        }

        public static void Download(string url, string destination, IProgress<DownloadProgress> progress, CancellationToken ct)
        {
            Paths.Ensure();
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            string part = destination + ".part";
            if (File.Exists(part)) File.Delete(part);
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "Flamingo64/1.0 (Windows NT 10.0; Win64; x64)";
            request.Timeout = 30000;
            request.ReadWriteTimeout = 60000;
            request.AllowAutoRedirect = true;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream input = response.GetResponseStream())
            using (FileStream output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 131072))
            {
                long total = response.ContentLength;
                long received = 0;
                Stopwatch clock = Stopwatch.StartNew();
                byte[] buffer = new byte[131072];
                int read;
                DownloadProgress last = new DownloadProgress();
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                    received += read;
                    if (clock.ElapsedMilliseconds >= 250)
                    {
                        double speed = received / Math.Max(0.001, clock.Elapsed.TotalSeconds);
                        DownloadProgress p = new DownloadProgress();
                        p.Received = received;
                        p.Total = total;
                        p.BytesPerSecond = speed;
                        p.Percent = total > 0 ? (int)Math.Min(100, received * 100 / total) : -1;
                        p.Eta = total > 0 && speed > 0 ? TimeSpan.FromSeconds((total - received) / speed) : TimeSpan.Zero;
                        p.FileName = Path.GetFileName(destination);
                        last = p;
                        if (progress != null) progress.Report(p);
                        clock.Restart();
                    }
                }
                output.Flush();
                if (progress != null)
                {
                    DownloadProgress p = new DownloadProgress();
                    p.Received = received;
                    p.Total = total > 0 ? total : received;
                    p.Percent = 100;
                    p.BytesPerSecond = last.BytesPerSecond;
                    p.FileName = Path.GetFileName(destination);
                    progress.Report(p);
                }
            }
            if (File.Exists(destination)) File.Delete(destination);
            File.Move(part, destination);
        }

        public static string Sha256(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(file))
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder b = new StringBuilder();
                foreach (byte x in hash) b.Append(x.ToString("x2", CultureInfo.InvariantCulture));
                return b.ToString();
            }
        }
    }

    public class PayloadProgress
    {
        public long Written;
        public long Total;
        public int Percent;
        public string Current = "";
    }

    public static class Payload
    {
        public const string ResourceName = "payload.zip";
        public const string Version = "2";

        public static bool Available
        {
            get
            {
                try { return Assembly.GetExecutingAssembly().GetManifestResourceInfo(ResourceName) != null; }
                catch { return false; }
            }
        }

        public static bool NeedsExtract
        {
            get
            {
                if (!Available) return false;
                if (!File.Exists(Paths.FoxhoundExe)) return true;
                if (!File.Exists(Paths.VictoryExe)) return true;
                if (!File.Exists(Paths.ProfileToml)) return true;
                if (!File.Exists(Paths.BcpackTables)) return true;
                if (!File.Exists(Paths.Interposer)) return true;
                try
                {
                    if (!File.Exists(Paths.PayloadMarker)) return true;
                    return File.ReadAllText(Paths.PayloadMarker).Trim() != Version;
                }
                catch { return true; }
            }
        }

        public static void Extract(IProgress<PayloadProgress> progress, CancellationToken ct)
        {
            if (!Available) return;
            Paths.Ensure();
            string temp = Path.Combine(Path.GetTempPath(), "flamingo64-payload-" + Guid.NewGuid().ToString("N") + ".zip");
            Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
            if (resource == null) throw new InvalidOperationException("El paquete incluido no se pudo abrir.");
            try
            {
                using (resource)
                {
                    if (resource.CanSeek)
                    {
                        ExtractStream(resource, progress, ct);
                    }
                    else
                    {
                        using (FileStream fs = File.Create(temp)) resource.CopyTo(fs);
                        using (FileStream fs = File.OpenRead(temp)) ExtractStream(fs, progress, ct);
                    }
                }
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            }
            File.WriteAllText(Paths.PayloadMarker, Version, new UTF8Encoding(false));
        }

        static void ExtractStream(Stream stream, IProgress<PayloadProgress> progress, CancellationToken ct)
        {
            using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                long total = 0;
                foreach (ZipArchiveEntry e in zip.Entries) total += e.Length;
                long written = 0;
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    string target = Path.GetFullPath(Path.Combine(Paths.Home, relative));
                    string root = Path.GetFullPath(Paths.Home).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Ruta no segura en el paquete: " + entry.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using (Stream input = entry.Open())
                    using (FileStream output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[131072];
                        int read;
                        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            ct.ThrowIfCancellationRequested();
                            output.Write(buffer, 0, read);
                            written += read;
                            if (progress != null && total > 0 && (written % (1024 * 1024)) < 131072)
                            {
                                PayloadProgress p = new PayloadProgress();
                                p.Written = written;
                                p.Total = total;
                                p.Percent = (int)Math.Min(100, written * 100 / total);
                                p.Current = entry.FullName;
                                progress.Report(p);
                            }
                        }
                    }
                }
                if (progress != null)
                {
                    PayloadProgress p = new PayloadProgress();
                    p.Written = total;
                    p.Total = total;
                    p.Percent = 100;
                    p.Current = "Listo";
                    progress.Report(p);
                }
            }
        }
    }

    public static class Components
    {
        public const string FoxhoundUrl = "https://github.com/readmet3xt-lab/foxhound/releases/download/v0.8.3.5/foxhound-windows-x64.zip";
        public const string FoxhoundSha = "ee8459b799fb3400f403bb8d399684d39684f19eb61b76182994b40e52af53d4";
        public const string StreamlineUrl = "https://github.com/NVIDIA-RTX/Streamline/releases/download/v2.14.16/streamline-sdk-v2.14.16.zip";
        public const string StreamlineSha = "32041e51db0cab709a271b72a352281b690c2abbd669a827809401a5dd23956b";
        public const string KnownBuildHash = "b99f876b74d4a77f03af5f878223b27bd647b5c35a79d5decd9f716504239e93";

        public static bool FoxhoundReady { get { return File.Exists(Paths.FoxhoundExe) && File.Exists(Paths.VictoryExe); } }
        public static bool StreamlineReady { get { return File.Exists(Paths.Interposer) && File.Exists(Path.Combine(Paths.StreamlineX64, "nvngx_dlss.dll")); } }
        public static bool ProfileReady { get { return File.Exists(Paths.ProfileToml) && File.Exists(Paths.BcpackTables); } }
        public static bool PipelinesReady { get { return File.Exists(Paths.PipelinesBin); } }
        public static bool ProfileHasCanvas
        {
            get
            {
                try
                {
                    return File.Exists(Paths.ProfileToml) &&
                        File.ReadAllText(Paths.ProfileToml).IndexOf("interface_canvas", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                catch { return false; }
            }
        }
        public static bool D3D12Ready { get { return File.Exists(Path.Combine(Paths.D3D12, "D3D12Core.dll")); } }

        public static string FoxhoundVersion
        {
            get
            {
                try
                {
                    if (!File.Exists(Paths.FoxhoundExe)) return "";
                    return FileVersionInfo.GetVersionInfo(Paths.FoxhoundExe).FileVersion;
                }
                catch { return ""; }
            }
        }

        public static string StreamlineVersion
        {
            get
            {
                try
                {
                    if (!File.Exists(Paths.Interposer)) return "";
                    return FileVersionInfo.GetVersionInfo(Paths.Interposer).FileVersion;
                }
                catch { return ""; }
            }
        }

        public static void InstallFoxhoundZip(string zip)
        {
            string temp = Path.Combine(Path.GetTempPath(), "flamingo64-fox-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                ZipFile.ExtractToDirectory(zip, temp);
                string exe = FindFile(temp, "Foxhound.exe");
                if (exe == null) throw new InvalidDataException("El ZIP no contiene Foxhound.exe.");
                string src = Path.GetDirectoryName(exe);
                Directory.CreateDirectory(Paths.Foxhound);
                foreach (string name in new string[] { "Foxhound.exe", "victory.exe", "LICENSE", "README.txt", "THIRD_PARTY_NOTICES.md" })
                {
                    string f = Path.Combine(src, name);
                    if (File.Exists(f)) File.Copy(f, Path.Combine(Paths.Foxhound, name), true);
                }
                Log.Info("Foxhound instalado en " + Paths.Foxhound);
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
        }

        public static void InstallStreamlineZip(string zip)
        {
            string temp = Path.Combine(Path.GetTempPath(), "flamingo64-sl-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                ZipFile.ExtractToDirectory(zip, temp);
                string interposer = FindFile(temp, "sl.interposer.dll");
                if (interposer == null) throw new InvalidDataException("El ZIP no contiene sl.interposer.dll.");
                string src = Path.GetDirectoryName(interposer);
                Directory.CreateDirectory(Paths.StreamlineX64);
                foreach (string f in Directory.GetFiles(src))
                {
                    string name = Path.GetFileName(f);
                    if (name.IndexOf("license", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    File.Copy(f, Path.Combine(Paths.StreamlineX64, name), true);
                }
                string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(src)));
                foreach (string name in new string[] { "license.txt", "3rd-party-licenses.md" })
                {
                    string f = Path.Combine(root, name);
                    if (File.Exists(f)) File.Copy(f, Path.Combine(Paths.Streamline, name), true);
                }
                Log.Info("Streamline instalado en " + Paths.StreamlineX64);
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
        }

        public static string ValidateProfile(string toml)
        {
            if (!File.Exists(toml)) throw new FileNotFoundException("No se encontró profile.toml.");
            string text = File.ReadAllText(toml);
            if (text.IndexOf("format = 1", StringComparison.OrdinalIgnoreCase) < 0)
                throw new InvalidDataException("profile.toml no tiene el formato esperado (format = 1).");
            Match m = Regex.Match(text, "blake3\\s*=\\s*\"([0-9a-fA-F]{64})\"");
            if (!m.Success) throw new InvalidDataException("profile.toml no declara el hash blake3 de la build.");
            return m.Groups[1].Value.ToLowerInvariant();
        }

        public static void ValidateTables(string tables)
        {
            if (!File.Exists(tables)) throw new FileNotFoundException("No se encontró bcpack-tables.bin.");
            long len = new FileInfo(tables).Length;
            if (len < 50000 || len > 4000000)
                throw new InvalidDataException("bcpack-tables.bin tiene un tamaño inesperado (" + len + " bytes).");
        }

        public static void InstallProfile(string toml, string tables, string pipelines)
        {
            ValidateProfile(toml);
            ValidateTables(tables);
            Directory.CreateDirectory(Paths.Foxhound);
            File.Copy(toml, Paths.ProfileToml, true);
            File.Copy(tables, Paths.BcpackTables, true);
            if (!string.IsNullOrEmpty(pipelines) && File.Exists(pipelines))
            {
                File.Copy(pipelines, Paths.PipelinesBin, true);
                Log.Info("Lista de pipelines instalada: " + Paths.PipelinesBin);
            }
            else if (File.Exists(Paths.PipelinesBin))
            {
                File.Delete(Paths.PipelinesBin);
                Log.Info("Perfil sin pipelines.bin: se eliminó la lista anterior.");
            }
            Log.Info("Perfil instalado: " + Paths.ProfileToml);
        }

        public static string FindFile(string root, string name)
        {
            try
            {
                foreach (string f in Directory.GetFiles(root, name, SearchOption.AllDirectories)) return f;
            }
            catch { }
            return null;
        }

        public static void InstallD3D12()
        {
            if (!File.Exists(Paths.VictoryExe)) throw new InvalidOperationException("Falta victory.exe.");
            ProcessStartInfo psi = new ProcessStartInfo(Paths.VictoryExe, "get-d3d12");
            psi.WorkingDirectory = Paths.Foxhound;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(120000);
                Log.Info("get-d3d12: " + output.Trim());
                if (p.ExitCode != 0 || !D3D12Ready)
                    throw new InvalidOperationException("No se pudo descargar D3D12. " + output.Trim());
            }
        }
    }

    public static class FoxhoundConfig
    {
        public static void Write(LauncherSettings s, GameInfo game, double ramGb)
        {
            Dictionary<string, string> map = Read();
            map["game_exe"] = game != null && game.ExeOk ? game.Exe : "";
            map["resolution"] = s.Resolution == "1440" ? "1440" : "1080";
            map["display"] = "fullscreen";
            map["dlss"] = NormalizeDlss(s.Dlss);
            map["fsr"] = "off";
            map["fsr_mode"] = "quality";
            map["framegen"] = "0";
            map["fps"] = NormalizeFps(s.Fps);
            map["vram"] = "auto";
            map["textures"] = NormalizeTextures(s.Textures);
            map["pc_memory"] = s.PcMemory == "normal" ? "normal" : "save";
            map["priority"] = "normal";
            map["profile"] = "1";
            map["pads"] = "direct";
            map["fps_counter"] = s.FpsCounter ? "on" : "off";
            map["stats"] = s.Stats ? "on" : "off";
            map["build"] = "release";
            map["log"] = "full";
            map["ambient"] = "0.8";
            map["water"] = "light";
            map["rt"] = "off";
            map["fg_min"] = "on";
            map["settings_version"] = "2";
            map["recommended_asked"] = "1";
            map["recommended_for"] = "profile";
            map["shortcut_made"] = "1";
            map["cache_dir"] = s.EffectiveCacheDir;
            if (File.Exists(Paths.Interposer)) map["streamline_dir"] = Paths.StreamlineX64;
            else map.Remove("streamline_dir");

            // Foxhound builds victory.exe's environment from scratch and only forwards the
            // VICTORY_* lines in "extra"; variables set on Foxhound.exe itself are dropped.
            // Keep any switch the player added by hand and replace only the ones we own.
            List<string> extra = new List<string>();
            string existing = map.ContainsKey("extra") ? map["extra"] : "";
            foreach (string raw in existing.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                string name = eq > 0 ? line.Substring(0, eq).Trim() : line;
                if (!name.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase)) name = "VICTORY_" + name;
                name = name.ToUpperInvariant();
                if (name == "VICTORY_FILE_PHYSICAL" || name == "VICTORY_FILE_PHYSICAL_DIR" ||
                    name == "VICTORY_RESIDENCY_LIMITED" || name == "VICTORY_WINDOWS_TILED" ||
                    name == "VICTORY_MEMORY_MAP") continue;
                extra.Add(line);
            }
            extra.Add("VICTORY_FILE_PHYSICAL=1");
            extra.Add("VICTORY_FILE_PHYSICAL_DIR=" + Path.Combine(s.EffectiveCacheDir, "physical"));
            if (ramGb > 0 && ramGb <= 32.0) extra.Add("VICTORY_RESIDENCY_LIMITED=1");
            if (s.MemoryTiled) extra.Add("VICTORY_WINDOWS_TILED=1");
            if (s.MemoryMap) extra.Add("VICTORY_MEMORY_MAP=1");
            map["extra"] = string.Join("\n", extra.ToArray());

            Directory.CreateDirectory(Path.GetDirectoryName(Paths.FoxhoundIni));
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> p in map.OrderBy(x => x.Key, StringComparer.Ordinal))
                lines.Add(p.Key + "=" + Escape(p.Value));
            File.WriteAllLines(Paths.FoxhoundIni, lines.ToArray(), new UTF8Encoding(false));
            Log.Info("Configuración de Foxhound escrita en " + Paths.FoxhoundIni);
        }

        static string NormalizeDlss(string v)
        {
            string[] ok = new string[] { "off", "dlaa", "quality", "balanced", "performance", "ultraperformance" };
            return ok.Contains(v) ? v : "balanced";
        }

        static string NormalizeFps(string v)
        {
            string[] ok = new string[] { "title", "40", "60", "none" };
            return ok.Contains(v) ? v : "title";
        }

        static string NormalizeTextures(string v)
        {
            string[] ok = new string[] { "auto", "sharp", "ondemand" };
            return ok.Contains(v) ? v : "auto";
        }

        static string Escape(string v)
        {
            return (v ?? "").Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n");
        }

        static string Unescape(string v)
        {
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i] == '\\' && i + 1 < v.Length)
                {
                    i++;
                    b.Append(v[i] == 'n' ? '\n' : v[i]);
                }
                else b.Append(v[i]);
            }
            return b.ToString();
        }

        static Dictionary<string, string> Read()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(Paths.FoxhoundIni)) return map;
                foreach (string line in File.ReadAllLines(Paths.FoxhoundIni, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    map[line.Substring(0, eq)] = Unescape(line.Substring(eq + 1));
                }
            }
            catch { }
            return map;
        }
    }

    public static class PageFile
    {
        public const int SizeMb = 40960;
        public const int SmallSizeMb = 4096;
        public const long MinFreeBytes = 45L * 1024 * 1024 * 1024;
        public const long SmallMinFreeBytes = 8L * 1024 * 1024 * 1024;

        public static string ChooseDrive(SysInfo sys, GameInfo game)
        {
            return ChooseDrive(sys, game, MinFreeBytes);
        }

        public static string ChooseDrive(SysInfo sys, GameInfo game, long minFreeBytes)
        {
            List<string> candidates = new List<string>();
            if (!string.IsNullOrEmpty(sys.HomeDrive)) candidates.Add(sys.HomeDrive);
            if (game != null && !string.IsNullOrEmpty(sys.GameDrive)) candidates.Add(sys.GameDrive);
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                if (!candidates.Contains(d.RootDirectory.FullName)) candidates.Add(d.RootDirectory.FullName);
            }
            string best = null;
            double bestFree = 0;
            int bestRank = -1;
            foreach (string c in candidates)
            {
                try
                {
                    DriveInfo d = new DriveInfo(c);
                    if (d.AvailableFreeSpace < minFreeBytes) continue;
                    int media = MediaTypeOfDrive(c);
                    int rank = media == 4 ? 2 : 1;
                    double free = d.AvailableFreeSpace;
                    if (rank > bestRank || (rank == bestRank && free > bestFree))
                    {
                        bestRank = rank;
                        bestFree = free;
                        best = c;
                    }
                }
                catch { }
            }
            if (best != null)
            {
                string kind = bestRank == 2 ? "SSD" : "HDD o desconocido";
                Log.Info("Page file: " + best + " · " + kind + " · " +
                    (bestFree / 1073741824.0).ToString("0", CultureInfo.InvariantCulture) + " GB libres");
            }
            return best;
        }

        // 4 = SSD, 3 = HDD, 0 = no se pudo determinar.
        public static int MediaTypeOfDrive(string root)
        {
            try
            {
                if (string.IsNullOrEmpty(root)) return 0;
                string letter = root.Substring(0, 1).ToUpperInvariant();
                using (ManagementObjectSearcher q = new ManagementObjectSearcher(
                    "root\\Microsoft\\Windows\\Storage",
                    "SELECT DiskNumber FROM MSFT_Partition WHERE DriveLetter = '" + letter + "'"))
                {
                    foreach (ManagementObject p in q.Get())
                    {
                        uint disk = Convert.ToUInt32(p["DiskNumber"], CultureInfo.InvariantCulture);
                        using (ManagementObjectSearcher q2 = new ManagementObjectSearcher(
                            "root\\Microsoft\\Windows\\Storage",
                            "SELECT MediaType, BusType FROM MSFT_PhysicalDisk WHERE DeviceId = '" +
                            disk.ToString(CultureInfo.InvariantCulture) + "'"))
                        {
                            foreach (ManagementObject d in q2.Get())
                            {
                                int media = Convert.ToInt32(d["MediaType"], CultureInfo.InvariantCulture);
                                int bus = Convert.ToInt32(d["BusType"], CultureInfo.InvariantCulture);
                                if (media == 4) return 4;
                                if (media == 3) return 3;
                                if (bus == 17) return 4;
                                return media;
                            }
                        }
                    }
                }
            }
            catch { }
            return 0;
        }

        public static bool Configure(string driveRoot, out string message)
        {
            return Configure(driveRoot, SizeMb, out message);
        }

        public static bool Configure(string driveRoot, int sizeMb, out string message)
        {
            message = "";
            try
            {
                Paths.Ensure();
                DriveInfo d = new DriveInfo(driveRoot);
                long minFree = sizeMb <= 8192 ? SmallMinFreeBytes : MinFreeBytes;
                if (d.AvailableFreeSpace < minFree)
                {
                    message = "No hay " + (minFree / 1073741824L) + " GB libres en " + driveRoot + ".";
                    return false;
                }
                string drive = driveRoot.TrimEnd('\\');
                if (drive.EndsWith(":", StringComparison.Ordinal)) drive += "\\";
                string script = Path.Combine(Paths.Home, "set-pagefile.ps1");
                string result = Path.Combine(Paths.Home, "set-pagefile.result");
                try { if (File.Exists(result)) File.Delete(result); } catch { }
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("$ErrorActionPreference = 'Stop'");
                sb.AppendLine("$drive = '" + drive.Replace("'", "''") + "'");
                sb.AppendLine("$result = '" + result.Replace("'", "''") + "'");
                sb.AppendLine("try {");
                sb.AppendLine("  $cs = Get-CimInstance Win32_ComputerSystem");
                sb.AppendLine("  if ($cs.AutomaticManagedPagefile) { Set-CimInstance -InputObject $cs -Property @{AutomaticManagedPagefile=$false} }");
                sb.AppendLine("  $name = $drive + 'pagefile.sys'");
                sb.AppendLine("  $pf = Get-CimInstance Win32_PageFileSetting | Where-Object { $_.Name -ieq $name }");
                sb.AppendLine("  if ($pf) { Set-CimInstance -InputObject $pf -Property @{InitialSize=" + sizeMb + ";MaximumSize=" + sizeMb + "} }");
                sb.AppendLine("  else { New-CimInstance -ClassName Win32_PageFileSetting -Property @{Name=$name;InitialSize=" + sizeMb + ";MaximumSize=" + sizeMb + "} | Out-Null }");
                sb.AppendLine("  try { Get-CimInstance Win32_PageFileSetting | Where-Object { $_.Name -ine $name } | Remove-CimInstance -ErrorAction SilentlyContinue } catch { }");
                sb.AppendLine("  Set-Content -Path $result -Value 'OK' -Encoding ASCII");
                sb.AppendLine("} catch {");
                sb.AppendLine("  Set-Content -Path $result -Value ('ERROR: ' + $_.Exception.Message) -Encoding ASCII");
                sb.AppendLine("  exit 1");
                sb.AppendLine("}");
                File.WriteAllText(script, sb.ToString(), Encoding.ASCII);

                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + script + "\"");
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi))
                {
                    p.WaitForExit(180000);
                }
                if (File.Exists(result))
                {
                    string text = File.ReadAllText(result).Trim();
                    if (text == "OK")
                    {
                        int media = MediaTypeOfDrive(driveRoot);
                        string kind = media == 4 ? "SSD" : (media == 3 ? "HDD" : "unidad");
                        message = "Page file de " + (sizeMb / 1024) + " GB configurado en " + driveRoot + " (" + kind + "). Reinicia Windows para que se aplique.";
                        if (media == 3)
                            message += " Aviso: está en un HDD; con 16 GB conviene moverlo a un SSD para evitar tirones.";
                        Log.Info(message);
                        return true;
                    }
                    message = text;
                    return false;
                }
                message = "Windows no confirmó el cambio. Abre 'Configuración avanzada del sistema' y ajusta la memoria virtual a mano.";
                return false;
            }
            catch (Win32Exception e)
            {
                if (e.NativeErrorCode == 1223) message = "Se canceló la petición de administrador.";
                else message = "No se pudo configurar el page file: " + e.Message;
                return false;
            }
            catch (Exception e)
            {
                message = "No se pudo configurar el page file: " + e.Message;
                return false;
            }
        }
    }

    public static class ProcessRunner
    {
        public static int Run(string exe, string args, string workDir, IDictionary<string, string> env, Action<string> onLine, int timeoutMs)
        {
            return Run(exe, args, workDir, env, onLine, timeoutMs, CancellationToken.None);
        }

        public static int Run(string exe, string args, string workDir, IDictionary<string, string> env, Action<string> onLine, int timeoutMs, CancellationToken ct)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.WorkingDirectory = workDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            if (env != null)
            {
                foreach (KeyValuePair<string, string> p in env) psi.EnvironmentVariables[p.Key] = p.Value;
            }
            using (Process p = new Process())
            {
                p.StartInfo = psi;
                if (onLine != null)
                {
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) onLine(e.Data); };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) onLine(e.Data); };
                }
                p.Start();
                if (onLine != null)
                {
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                }
                if (timeoutMs > 0)
                {
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return -1;
                    }
                }
                else
                {
                    while (!p.WaitForExit(500))
                    {
                        if (ct.IsCancellationRequested)
                        {
                            try { p.Kill(); } catch { }
                            return -2;
                        }
                    }
                }
                p.WaitForExit(1000);
                return p.ExitCode;
            }
        }

        public static string Capture(string exe, string args, string workDir, int timeoutMs)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.WorkingDirectory = workDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                string error = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    return output + error;
                }
                return output + error;
            }
        }
    }

    public static class Diagnostics
    {
        public static string Build(SysInfo sys, GameInfo game, LauncherSettings s)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("Flamingo64 Launcher " + typeof(Diagnostics).Assembly.GetName().Version.ToString(3));
            b.AppendLine("Generado: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            b.AppendLine();
            if (sys != null)
            {
                b.AppendLine("== Equipo ==");
                b.AppendLine("Windows: " + sys.WindowsName + " (" + sys.WindowsSub + ")");
                b.AppendLine("CPU: " + sys.CpuName + " · " + sys.Cores + " núcleos / " + sys.Threads + " hilos");
                b.AppendLine("GPU: " + sys.GpuName + " · " + (sys.GpuVramGb > 0 ? sys.GpuVramGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB" : "VRAM ?") + " · driver " + sys.GpuDriver);
                b.AppendLine("RAM: " + sys.RamGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB · comprometible " + sys.CommitGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB");
                b.AppendLine("Page file: " + sys.PageFileText + (sys.PageFileSafe ? " · seguro" : sys.PageFileSmallOk ? " · 16+4 experimental" : sys.PageFileOk ? " · justo" : " · INSUFICIENTE"));
                b.AppendLine("Disco juego: " + sys.GameDrive + " · " + sys.GameFreeGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB libres");
                b.AppendLine("Disco launcher: " + sys.HomeDrive + " · " + sys.HomeFreeGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB libres");
                if (!string.IsNullOrEmpty(sys.GpuWarning)) b.AppendLine("Aviso GPU: " + sys.GpuWarning);
                b.AppendLine();
            }
            if (game != null)
            {
                b.AppendLine("== Juego ==");
                b.AppendLine("Carpeta: " + game.Dir);
                b.AppendLine("Ejecutable: " + game.Exe + (game.ExeOk ? " · OK" : " · FALTA"));
                b.AppendLine("Build: " + game.Title + " " + game.Version + " · TitleId " + game.TitleId + " · " + game.DeviceFamily);
                b.AppendLine("RPF: " + game.RpfCount + " · " + (game.TotalBytes / 1073741824.0).ToString("0.00", CultureInfo.InvariantCulture) + " GB");
                b.AppendLine();
            }
            b.AppendLine("== Componentes ==");
            b.AppendLine("Foxhound: " + (Components.FoxhoundReady ? "OK " + Components.FoxhoundVersion : "FALTA") + " · " + Paths.Foxhound);
            b.AppendLine("Streamline: " + (Components.StreamlineReady ? "OK " + Components.StreamlineVersion : "FALTA") + " · " + Paths.StreamlineX64);
            b.AppendLine("Perfil: " + (Components.ProfileReady ? "OK" : "FALTA") + " · " + Paths.ProfileToml);
            b.AppendLine("D3D12: " + (Components.D3D12Ready ? "OK" : "FALTA") + " · " + Paths.D3D12);
            b.AppendLine("Caché: " + s.EffectiveCacheDir);
            b.AppendLine();
            b.AppendLine("== Ajustes ==");
            b.AppendLine("Preset: " + s.Preset + " · " + s.Resolution + " · DLSS " + s.Dlss + " · FPS " + s.Fps);
            b.AppendLine("Texturas: " + s.Textures + " · pc_memory=" + s.PcMemory);
            b.AppendLine("Memoria: páginas físicas en archivo · tiles " + (s.MemoryTiled ? "on" : "off") + " · mapa " + (s.MemoryMap ? "on" : "off"));
            b.AppendLine();
            b.AppendLine("== Registro ==");
            foreach (string line in Log.Lines) b.AppendLine(line);
            return b.ToString();
        }
    }
}
