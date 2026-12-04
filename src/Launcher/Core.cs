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

    public static class Disk
    {
        // Espacio libre del disco donde cae una carpeta, o -1 si no se puede saber.
        public static double FreeGb(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir)) return -1;
                string root = Path.GetPathRoot(Path.GetFullPath(dir));
                if (string.IsNullOrEmpty(root)) return -1;
                DriveInfo d = new DriveInfo(root);
                if (!d.IsReady) return -1;
                return d.AvailableFreeSpace / 1073741824.0;
            }
            catch { return -1; }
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
            get
            {
                // El perfil decide cómo se traducen los shaders y el paquete puede traer
                // otro victory.exe: si cambia cualquiera de los dos, hay que preparar otra vez.
                // También cambian la caché el juego elegido y la resolución: una caché
                // preparada con otra copia o para 1080 no sirve para 1440.
                return "rt=off;water=light;ambient=0.8;tex=" + Textures +
                    ";res=" + Resolution +
                    ";game=" + Components.GameIdentity(GameDir) +
                    ";victory=" + Components.VictoryIdentity +
                    ";sources=" + Components.ShaderSourcesHash + ";payload=" + Payload.Version;
            }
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
                // El perfil y las texturas deciden cómo se traducen los shaders. Si
                // cambian, el sello deja de coincidir en este mismo arranque; no hay
                // que esperar a recargar los ajustes para saber que hay que preparar.
                if (Prepared && PreparedStamp != ShaderStamp) Prepared = false;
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
        public double PageFileMaxGb;
        public double PageFileFreeGb;
        public double PageFileDriveGb;
        public double PageFileCapGb;
        public string PageFileText = "Sin datos";
        public bool PageFileAutomatic;
        public bool PageFileOnSsd;
        public string PageFileDrive = "C:";
        // Lo que Windows podría dar como máximo sin tocar nada: con un page file
        // gestionado crece hasta 3x la RAM (o un octavo del disco) mientras haya
        // espacio libre. No hace falta fijar 40 GB: el archivo crece solo si el
        // juego lo pide, y las páginas físicas en archivo reducen ese uso.
        public double CommitReachGb;
        // La caché de shaders y el archivo físico de victory viven en el mismo
        // volumen que el page file por defecto: ese espacio no puede usarlo Windows
        // para crecer. Se descuenta al comprobar la memoria.
        public double CommitReachWith(double diskCostGb)
        {
            double ram = RamGb > 0 ? RamGb : 16.0;
            double free = Math.Max(0.0, PageFileFreeGb - 8.0 - Math.Max(0.0, diskCostGb));
            if (PageFileAutomatic)
            {
                double cap = PageFileCapGb > 0 ? PageFileCapGb : Math.Max(3.0 * ram, 4.0);
                return ram + Math.Min(PageFileGb + free, cap);
            }
            if (PageFileMaxGb > 0)
            {
                double grow = PageFileMaxGb > PageFileGb ? Math.Min(PageFileMaxGb, PageFileGb + free) : PageFileGb;
                return ram + grow;
            }
            return ram + PageFileGb;
        }
        public bool MemoryReady { get { return CommitReachWith(0) >= 48.0; } }
        public bool PageFileSmall { get { return PageFileGb > 0 && PageFileGb <= 6.0; } }
        public bool PageFileSmallOk { get { return PageFileSmall && CommitGb >= 19.5; } }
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

        // "C:", "C:\" y "c:\\" son la misma unidad; "?:\" (lo que guarda Windows
        // cuando gestiona el page file) no es una unidad válida.
        static string NormalizeRoot(string root)
        {
            if (string.IsNullOrEmpty(root) || root.Length < 2) return null;
            char letter = char.ToUpperInvariant(root[0]);
            if (letter < 'A' || letter > 'Z' || root[1] != ':') return null;
            try
            {
                string normalized = letter + ":\\";
                if (!Directory.Exists(normalized)) return null;
                return normalized;
            }
            catch { return null; }
        }

        void ReadPageFile()
        {
            try
            {
                double allocated = 0;
                double max = 0;
                int count = 0;
                bool managedSetting = false;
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
                try
                {
                    using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT Name, InitialSize, MaximumSize FROM Win32_PageFileSetting"))
                    {
                        foreach (ManagementObject o in q.Get())
                        {
                            double maxSize = 0;
                            try { maxSize = Convert.ToDouble(o["MaximumSize"], CultureInfo.InvariantCulture); } catch { }
                            if (maxSize > 0) max += maxSize / 1024.0;
                            else managedSetting = true;
                            if (string.IsNullOrEmpty(where)) where = Convert.ToString(o["Name"], CultureInfo.InvariantCulture);
                        }
                    }
                }
                catch { }
                PageFileGb = allocated;
                PageFileMaxGb = max;
                string root = NormalizeRoot(where);
                // Con el page file gestionado Windows guarda "?:\pagefile.sys" en el
                // registro: no es una unidad y DriveInfo falla. El archivo está en el
                // volumen del sistema, que es el que puede crecer.
                if (root == null) root = NormalizeRoot(Environment.SystemDirectory);
                if (root != null)
                {
                    PageFileDrive = root;
                    PageFileOnSsd = PageFile.MediaTypeOfDrive(root) == 4;
                }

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
                // Una entrada con máximo 0 también es "gestionado por Windows"
                // aunque el flag global esté desactivado.
                if (managedSetting) PageFileAutomatic = true;

                if (count == 0 && string.IsNullOrEmpty(where)) PageFileText = "Sin page file";
                else if (PageFileAutomatic) PageFileText = string.Format(CultureInfo.InvariantCulture, "{0:0.#} GB · gestionado por Windows", allocated);
                else
                {
                    PageFileText = string.Format(CultureInfo.InvariantCulture, "{0:0.#} GB · {1}", allocated, where);
                    if (PageFileMaxGb > PageFileGb + 0.05)
                        PageFileText += string.Format(CultureInfo.InvariantCulture, " (máx {0:0.#} GB)", PageFileMaxGb);
                }

                // Espacio libre y tamaño de la unidad del page file: Windows solo
                // puede crecer hasta ahí (y hasta 3x la RAM o un octavo del disco).
                try
                {
                    string driveRoot = NormalizeRoot(PageFileDrive);
                    if (driveRoot == null) driveRoot = NormalizeRoot(Environment.SystemDirectory);
                    if (driveRoot == null) driveRoot = NormalizeRoot(Path.GetPathRoot(Paths.Home));
                    if (driveRoot != null)
                    {
                        PageFileDrive = driveRoot;
                        DriveInfo d = new DriveInfo(driveRoot);
                        PageFileFreeGb = d.AvailableFreeSpace / 1073741824.0;
                        PageFileDriveGb = d.TotalSize / 1073741824.0;
                    }
                }
                catch { }

                double ram = RamGb > 0 ? RamGb : 16.0;
                if (PageFileAutomatic)
                {
                    PageFileCapGb = PageFileDriveGb > 0 ? Math.Min(Math.Max(3.0 * ram, 4.0), PageFileDriveGb / 8.0) : Math.Max(3.0 * ram, 4.0);
                    // Foxhound reserva 8 GiB del disco antes de contar lo que el page
                    // file puede crecer (residency.rs). Sin ese margen, el juego llena
                    // el volumen y el archivo no puede ampliarse.
                    double free = Math.Max(0.0, PageFileFreeGb - 8.0);
                    CommitReachGb = ram + Math.Min(PageFileGb + free, PageFileCapGb);
                }
                else if (PageFileMaxGb > 0)
                {
                    double free = Math.Max(0.0, PageFileFreeGb - 8.0);
                    double grow = PageFileMaxGb > PageFileGb ? Math.Min(PageFileMaxGb, PageFileGb + free) : PageFileGb;
                    CommitReachGb = ram + grow;
                }
                else CommitReachGb = ram + PageFileGb;

                Log.Info("Page file: " + PageFileText + " · alcance " + CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB");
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

        public bool Valid { get { return ExeOk && ConfigOk && RpfOk && SizeOk; } }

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
                        if (File.Exists(Path.Combine(dir, "game_scarlett_master.exe")))
                        {
                            GameInfo g = Inspect(dir);
                            if (g.Valid) return g.Dir;
                        }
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

        static bool KeepExisting(string target)
        {
            try
            {
                if (!File.Exists(target) || new FileInfo(target).Length == 0) return false;
                if (string.Equals(target, Paths.ProfileToml, StringComparison.OrdinalIgnoreCase))
                {
                    Components.ValidateProfile(target);
                    return true;
                }
                if (string.Equals(target, Paths.BcpackTables, StringComparison.OrdinalIgnoreCase))
                {
                    Components.ValidateTables(target);
                    return true;
                }
                if (string.Equals(target, Paths.PipelinesBin, StringComparison.OrdinalIgnoreCase))
                    return new FileInfo(target).Length > 0;
            }
            catch { }
            return false;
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
                    // Un perfil instalado a mano (por ejemplo el 0.8.3.5) manda: al
                    // reparar componentes no se pisa. Solo se conserva si es válido:
                    // un archivo a medias de una extracción cancelada se reemplaza por
                    // el del paquete.
                    if (KeepExisting(target)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    string tmp = target + ".flamingo-tmp";
                    try
                    {
                        using (Stream input = entry.Open())
                        using (FileStream output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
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
                        // El archivo temporal está completo: se publica de una vez.
                        if (File.Exists(target))
                        {
                            try { File.Replace(tmp, target, null); }
                            catch { File.Copy(tmp, target, true); File.Delete(tmp); }
                        }
                        else File.Move(tmp, target);
                    }
                    catch
                    {
                        try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                        throw;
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
        static string FileSha256(string path)
        {
            try
            {
                if (!File.Exists(path)) return "missing";
                using (SHA256 sha = SHA256.Create())
                using (FileStream f = File.OpenRead(path))
                    return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
            }
            catch { return "unreadable"; }
        }

        static string ShortHash(string text)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""))).Replace("-", "").Substring(0, 16);
        }

        // Lo que identifica a la copia del juego para la caché de shaders: su
        // carpeta, el ejecutable y los .rpf. Cambiar de copia (aunque sea al mismo
        // disco) invalida la preparación. Solo se leen tamaños y fechas.
        public static string GameIdentity(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir)) return "none";
                string full = Path.GetFullPath(dir);
                string exe = Path.Combine(full, "game_scarlett_master.exe");
                if (!File.Exists(exe))
                {
                    string best = null;
                    long bestLen = 0;
                    foreach (string f in Directory.GetFiles(full, "*.exe", SearchOption.TopDirectoryOnly))
                    {
                        long len = new FileInfo(f).Length;
                        if (len > bestLen && len > 10L * 1024 * 1024) { best = f; bestLen = len; }
                    }
                    exe = best;
                }
                long exeLen = 0, exeTicks = 0;
                if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                {
                    FileInfo fi = new FileInfo(exe);
                    exeLen = fi.Length;
                    exeTicks = fi.LastWriteTimeUtc.Ticks;
                }
                int count = 0;
                long total = 0, newest = 0;
                foreach (FileInfo f in new DirectoryInfo(full).GetFiles("*.rpf", SearchOption.TopDirectoryOnly))
                {
                    count++;
                    total += f.Length;
                    if (f.LastWriteTimeUtc.Ticks > newest) newest = f.LastWriteTimeUtc.Ticks;
                }
                return ShortHash(full.ToLowerInvariant() + "|" + exeLen + "|" + exeTicks + "|" + count + "|" + total + "|" + newest);
            }
            catch { return "unreadable"; }
        }

        public static string VictoryIdentity
        {
            get
            {
                try
                {
                    if (!File.Exists(Paths.VictoryExe)) return "missing";
                    FileInfo f = new FileInfo(Paths.VictoryExe);
                    return ShortHash("victory|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks);
                }
                catch { return "unreadable"; }
            }
        }

        // Lo que decide cómo se preparan los shaders: el perfil, su tabla de BCPack
        // y la lista de pipelines. Cualquiera de los tres puede cambiarlos.
        public static string ShaderSourcesHash
        {
            get
            {
                try
                {
                    string sources = "profile=" + FileSha256(Paths.ProfileToml) +
                        ";tables=" + FileSha256(Paths.BcpackTables) +
                        ";pipelines=" + FileSha256(Paths.PipelinesBin);
                    using (SHA256 sha = SHA256.Create())
                        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(sources))).Replace("-", "");
                }
                catch { return "unreadable"; }
            }
        }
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

        // victory.exe importa VCRUNTIME140.dll y VCRUNTIME140_1.dll; el propio
        // game_scarlett_master.exe y varias DLL del título importan MSVCP140.dll.
        // Windows no los trae de serie: si System32 no los tiene o los tiene más
        // viejos, se copian de la carpeta del juego (que ya los incluye) junto a
        // victory.exe. El
        // loader de Foxhound resuelve los imports del título con
        // LoadLibraryExW(..., 0), que busca en el directorio de victory.exe y
        // en System32, no en la carpeta del juego.
        public static void EnsureVcRuntime(GameInfo game)
        {
            EnsureVcRuntime(Paths.Foxhound,
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                game != null ? game.Dir : null);
        }

        static void EnsureVcRuntime(string dest, string system, string game)
        {
            string[] names = new string[] { "VCRUNTIME140.dll", "VCRUNTIME140_1.dll", "MSVCP140.dll" };
            List<string> missing = new List<string>();
            foreach (string name in names)
            {
                string inDest = Path.Combine(dest, name);
                string inSystem = string.IsNullOrEmpty(system) ? null : Path.Combine(system, name);
                string inGame = string.IsNullOrEmpty(game) ? null : Path.Combine(game, name);
                // Una copia interrumpida (0 bytes) taparía a System32 y haría
                // fallar la carga: se descarta para que se vuelva a copiar.
                try { if (File.Exists(inDest) && new FileInfo(inDest).Length == 0) File.Delete(inDest); } catch { }
                bool hasDest = File.Exists(inDest);
                bool hasSystem = inSystem != null && File.Exists(inSystem);
                bool hasGame = inGame != null && File.Exists(inGame);
                Version destV = FileVersion(inDest);
                Version systemV = FileVersion(inSystem);
                Version gameV = FileVersion(inGame);
                // Una copia ya presente junto a victory.exe manda, salvo que no
                // tenga versión o sea más vieja que la del juego.
                if (hasDest && (gameV == null || (destV != null && destV >= gameV))) continue;
                if (hasDest)
                {
                    // El directorio de victory.exe tiene prioridad sobre
                    // System32: una copia vieja o ilegible se actualiza aunque
                    // System32 sea más nuevo.
                    try
                    {
                        Directory.CreateDirectory(dest);
                        File.Copy(inGame, inDest, true);
                        Log.Info("Runtime VC++: copiado " + name + " desde " + inGame);
                    }
                    catch (IOException e)
                    {
                        // Una copia a medias no debe quedarse como buena.
                        try { if (File.Exists(inDest) && new FileInfo(inDest).Length == 0) File.Delete(inDest); } catch { }
                        if (!File.Exists(inDest)) missing.Add(name);
                        else Log.Warn("Runtime VC++: no se pudo actualizar " + name + ": " + e.Message);
                    }
                    catch (Exception e)
                    {
                        missing.Add(name);
                        Log.Warn("Runtime VC++: no se pudo copiar " + name + ": " + e.Message);
                    }
                    continue;
                }
                // La del juego es la que se probó con esta build: se copia si
                // System32 no la tiene o si la suya es más antigua (VC++ 2015
                // 14.0 junto a la 14.29 del paquete rompe los símbolos).
                bool gameNewer = hasGame && gameV != null && (systemV == null || gameV > systemV);
                if (gameNewer || (!hasSystem && hasGame))
                {
                    try
                    {
                        Directory.CreateDirectory(dest);
                        File.Copy(inGame, inDest, true);
                        Log.Info("Runtime VC++: copiado " + name + " desde " + inGame);
                    }
                    catch (IOException)
                    {
                        try { if (File.Exists(inDest) && new FileInfo(inDest).Length == 0) File.Delete(inDest); } catch { }
                        if (!File.Exists(inDest)) missing.Add(name);
                    }
                    catch (Exception e)
                    {
                        missing.Add(name);
                        Log.Warn("Runtime VC++: no se pudo copiar " + name + ": " + e.Message);
                    }
                    continue;
                }
                if (hasSystem) continue;
                missing.Add(name);
            }
            if (missing.Count == 0) return;
            throw new InvalidOperationException(
                "Falta el runtime de Visual C++ 2015-2022 x64 (" + string.Join(", ", missing.ToArray()) + "). " +
                "Sin él no arrancan victory.exe ni el juego.\n\n" +
                "Instálalo desde https://aka.ms/vs/17/release/vc_redist.x64.exe y vuelve a intentarlo. " +
                "Si el juego ya está instalado, también puedes copiar esas DLL desde su carpeta a:\n" + dest);
        }

        // Versión de archivo, o null si no se puede leer (archivo ausente, sin
        // recursos de versión o bloqueado). Sirve para no pisar una copia buena
        // con una más vieja.
        static Version FileVersion(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
                // FileVersion puede venir como "14.29.30157.0 built by: cloudtest":
                // las partes numéricas son las fiables.
                if (string.IsNullOrEmpty(info.FileVersion)) return null;
                return new Version(info.FileMajorPart, info.FileMinorPart,
                    info.FileBuildPart, info.FilePrivatePart);
            }
            catch { return null; }
        }

        // Respuesta de `victory.exe title-profile status "<exe>"`: el mismo formato
        // que imprime Foxhound 0.8.3.5 (PROFILE loaded/not-loaded/refused).
        public class ProfileCheck
        {
            public string State = "error";
            public string Line = "";
            public string Why = "";
            public string Tables = "";
            public string Bcpack = "";
            public bool ExeDiffers;
            public bool Crashed;
            public int ExitCode = -1;
            public readonly HashSet<string> Groups = new HashSet<string>(StringComparer.Ordinal);

            public bool Avx512Missing { get { return ExitCode == unchecked((int)0xC000001D); } }
            public bool Loaded { get { return State == "loaded"; } }
            public bool TablesOk { get { return Tables == "ok"; } }
            // pipelines.bin es opcional: sin él se preparan menos pipelines, pero
            // el perfil sigue siendo utilizable.
            public bool TablesUsable { get { return TablesOk || Tables == "missing:pipelines"; } }
            // Un perfil de otra copia del .exe carga sin sus grupos de parches.
            public bool Has(string group) { return Loaded && !ExeDiffers && Groups.Contains(group); }

            public static ProfileCheck Parse(string answer)
            {
                ProfileCheck c = new ProfileCheck();
                c.Line = (answer ?? "").Trim();
                if (!c.Line.StartsWith("PROFILE ", StringComparison.Ordinal))
                {
                    c.Why = c.Line.Length > 0 ? c.Line : "victory.exe no dio respuesta.";
                    return c;
                }
                string[] parts = c.Line.Substring(8).Split(new string[] { " | " }, StringSplitOptions.None);
                string head = parts[0].Trim();
                int space = head.IndexOf(' ');
                c.State = space < 0 ? head : head.Substring(0, space);
                string rest = space < 0 ? "" : head.Substring(space + 1).Trim();
                if (c.State == "refused") c.Why = rest;
                for (int i = 1; i < parts.Length; i++)
                {
                    int eq = parts[i].IndexOf('=');
                    if (eq <= 0) continue;
                    string key = parts[i].Substring(0, eq).Trim();
                    string val = parts[i].Substring(eq + 1).Trim();
                    if (key == "groups")
                    {
                        foreach (string g in val.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                            c.Groups.Add(g.Trim());
                    }
                    else if (key == "tables") c.Tables = val;
                    else if (key == "bcpack") c.Bcpack = val;
                    else if (key == "exe") c.ExeDiffers = val == "differs";
                }
                return c;
            }
        }

        public static ProfileCheck CheckProfile(LauncherSettings s, GameInfo game, SysInfo sys)
        {
            ProfileCheck c = new ProfileCheck();
            if (game == null || !game.ExeOk || string.IsNullOrEmpty(game.Exe))
            {
                c.Why = "No hay un ejecutable del juego para comprobar el perfil.";
                return c;
            }
            if (!File.Exists(Paths.VictoryExe))
            {
                c.Why = "Falta victory.exe.";
                return c;
            }
            Dictionary<string, string> env = FoxhoundConfig.Environment(s, game, sys);
            List<string> lines = new List<string>();
            int code = -1;
            try
            {
                EnsureVcRuntime(game);
                code = ProcessRunner.Run(Paths.VictoryExe,
                    "title-profile status \"" + game.Exe + "\"", Paths.Foxhound, env,
                    delegate(string line)
                    {
                        if (line == null) return;
                        lock (lines) lines.Add(line);
                    }, 30000);
            }
            catch (Exception e)
            {
                c.Why = e.Message;
                return c;
            }
            c.ExitCode = code;
            string text = null;
            lock (lines)
            {
                foreach (string line in lines)
                {
                    string t = line.Trim();
                    if (t.StartsWith("PROFILE ", StringComparison.Ordinal)) { text = t; break; }
                }
            }
            if (text == null)
            {
                c.Crashed = true;
                c.Why = code == -1
                    ? "victory.exe no respondió en 30 s."
                    : "victory.exe terminó con código " + code + " sin dar el estado del perfil.";
                return c;
            }
            ProfileCheck parsed = ProfileCheck.Parse(text);
            parsed.ExitCode = code;
            return parsed;
        }

        // Evita repetir la sonda si nada de lo que decide el perfil ha cambiado.
        public static string ProfileCheckStamp(LauncherSettings s, GameInfo game)
        {
            string dir = game != null && !string.IsNullOrEmpty(game.Dir) ? game.Dir : s.GameDir;
            return s.Resolution + "|" + s.Dlss + "|" + s.Fps + "|" + GameIdentity(dir) + "|" + ShaderSourcesHash + "|" + VictoryIdentity;
        }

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

        public static void InstallD3D12(GameInfo game)
        {
            if (!File.Exists(Paths.VictoryExe)) throw new InvalidOperationException("Falta victory.exe.");
            EnsureVcRuntime(game);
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
                if (OwnedExtra.Contains(name)) continue;
                extra.Add(line);
            }
            // --prepare pasa por Foxhound.exe, que rehace el entorno de victory
            // desde "extra": el archivo físico debe decidirse aquí igual que en
            // Environment(), o el launcher diría "desactivado" y la preparación
            // seguiría intentando usarlo.
            string physical = Path.Combine(s.EffectiveCacheDir, "physical");
            string physicalWhy = "";
            if (EnsurePhysicalDir(physical, out physicalWhy))
            {
                extra.Add("VICTORY_FILE_PHYSICAL=1");
                extra.Add("VICTORY_FILE_PHYSICAL_DIR=" + physical);
                PhysicalFileStatus = physical;
            }
            else
            {
                extra.Add("VICTORY_FILE_PHYSICAL=0");
                PhysicalFileStatus = "off: " + physicalWhy;
                Log.Warn("Archivo físico de victory desactivado al preparar: " + physicalWhy);
            }
            if (ramGb > 0 && ramGb <= 32.0) extra.Add("VICTORY_RESIDENCY_LIMITED=1");
            if (s.MemoryTiled) extra.Add("VICTORY_WINDOWS_TILED=1");
            extra.Add("VICTORY_MEMORY_MAP=" + (s.MemoryMap ? "1" : "0"));
            map["extra"] = string.Join("\n", extra.ToArray());

            Directory.CreateDirectory(Path.GetDirectoryName(Paths.FoxhoundIni));
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> p in map.OrderBy(x => x.Key, StringComparer.Ordinal))
                lines.Add(p.Key + "=" + Escape(p.Value));
            File.WriteAllLines(Paths.FoxhoundIni, lines.ToArray(), new UTF8Encoding(false));
            Log.Info("Configuración de Foxhound escrita en " + Paths.FoxhoundIni);
        }

        // El mismo conjunto de switches que Foxhound 0.8.3.5 pone en el entorno de
        // victory.exe (scripts/play-foxhound.ps1 y launcher/Launcher.cs).
        static readonly string[] Base = {
            "VICTORY_THIN=1", "VICTORY_JOIN_PARTS=8", "VICTORY_RELAY=2", "VICTORY_RELAY_COPY=1", "VICTORY_WIDE_BACK=1",
            "VICTORY_CARD_REHASH_RUNS=1", "VICTORY_JOIN_COPIES=1", "VICTORY_CARD_STEPS=2", "VICTORY_CARD_AWAKE=1",
            "VICTORY_CARD_BUFFERS_MIN_KB=64", "VICTORY_INDIRECT_WINDOW=1", "VICTORY_INDIRECT_BATCH=2", "VICTORY_UPLOAD_AHEAD=1",
            "VICTORY_SHOW_AFTER=1", "VICTORY_MAP_THREADS=1", "VICTORY_WC_NO_BACK=1", "VICTORY_WC_NO_BACK_MIN_KB=1024",
            "VICTORY_SOFT_VIEWS=copies", "VICTORY_TEXTURE_POOL=1", "VICTORY_RIPE_BLOCKS=0", "VICTORY_TEXTURE_NO_WAIT=1",
            "VICTORY_TEXTURE_CATCHUP=0", "VICTORY_LEVELS_ON_DEMAND=0", "VICTORY_PRELUDE_UPLOADS=1",
            "VICTORY_SHOW_NEW_LATER=1", "VICTORY_POOL_SMALL=0", "VICTORY_TABLED_REREAD=1", "VICTORY_QUEUE_HOST_TEXTURES=0",
            "VICTORY_TEXSPK_PASS_MS=8", "VICTORY_PASSES_HOT=1",
            "VICTORY_SUBMIT_SPLIT=1", "VICTORY_ASK_FIRST=1", "VICTORY_OFF_LINE=1",
            "VICTORY_FAULT_UNLOCKED=1", "VICTORY_STORE_BESIDE=1", "VICTORY_GUARD_HOT=50",
            "VICTORY_HEAP_SYNC_FIRST=1", "VICTORY_SYNC_IN_PLACE=1", "VICTORY_SPANS_QUICK=1", "VICTORY_SYNC_FINE=1",
            "VICTORY_HEAP_SYNC_AT_SUBMIT=1", "VICTORY_HELPER_PRIORITY=1", "VICTORY_AMBIENT=0.8", "VICTORY_AMBIENT_AIR=1.5",
            "VICTORY_AMBIENT_SPECULAR=1", "VICTORY_EARLY_DEPTH=1", "VICTORY_PIPELINE_BOOK=1"
        };

        static readonly string[] OwnedExtra = {
            "VICTORY_LAUNCHER_DIR", "VICTORY_TITLE_PROFILE", "VICTORY_TITLE_PROFILE_DIR", "VICTORY_BCPACK_TABLES",
            "VICTORY_GAME_DIR", "VICTORY_TITLE_EXE", "VICTORY_DISPLAY", "VICTORY_LOG", "VICTORY_CONTROLS_FILE",
            "VICTORY_NATIVE_1440P", "VICTORY_FRAME_INTERVAL_MS",
            "VICTORY_DLSS", "VICTORY_DLSS_MODE", "VICTORY_STREAMLINE_DIR",
            "VICTORY_LEVELS_ON_DEMAND", "VICTORY_WINDOW_KB", "VICTORY_WINDOW_TAILS",
            "VICTORY_LOOSE_READ", "VICTORY_STREAM_BOUND", "VICTORY_FPS_OVERLAY", "VICTORY_PANEL",
            "VICTORY_CACHE_DIR", "VICTORY_FILE_PHYSICAL", "VICTORY_FILE_PHYSICAL_DIR",
            "VICTORY_RESIDENCY_LIMITED", "VICTORY_WINDOWS_TILED", "VICTORY_MEMORY_MAP"
        };

        // Los mismos controles por defecto que Foxhound (gameinput.rs). Sin este
        // archivo, victory.exe arranca con el ratón pero sin teclas: el jugador no
        // podría moverse. Si Foxhound ya tiene un controls.txt (el jugador cambió
        // sus teclas allí), se usa ese; si no, se escribe uno con los valores por
        // defecto y no se pisa nunca.
        public static string EnsureControls()
        {
            try
            {
                string foxDir = Path.GetDirectoryName(Paths.FoxhoundIni);
                string foxControls = Path.Combine(foxDir, "controls.txt");
                if (File.Exists(foxControls)) return foxControls;
            }
            catch { }
            string path = Path.Combine(Paths.Foxhound, "controls.txt");
            if (File.Exists(path)) return path;
            string[] names = {
                "menu", "view", "a", "b", "x", "y", "up", "down", "left", "right", "lb", "rb",
                "ls", "rs", "lt", "rt", "move_up", "move_down", "move_left", "move_right",
                "look_up", "look_down", "look_left", "look_right"
            };
            int[] keys = {
                0x1B, 0, 0x09, 0, 0x0D, 0x20, 0x08, 0, 0x58, 0, 0x59, 0, 0x26, 0, 0x28, 0, 0x25, 0, 0x27, 0,
                0x51, 0, 0x45, 0, 0x46, 0x10, 0x48, 0x04, 0x5A, 0x02, 0x43, 0x01,
                0x57, 0, 0x53, 0, 0x41, 0, 0x44, 0, 0x49, 0, 0x4B, 0, 0x4A, 0, 0x4C, 0
            };
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < names.Length; i++)
                b.AppendFormat(CultureInfo.InvariantCulture, "{0} {1:X2} {2:X2}\n", names[i], keys[2 * i], keys[2 * i + 1]);
            b.Append("mouse 1\nsensitivity 1\ninvert_y 0\ndeadzone 0.2\ncurve 1\nfull_at 1200\n");
            try
            {
                Directory.CreateDirectory(Paths.Foxhound);
                File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
                Log.Info("Controles por defecto escritos en " + path);
            }
            catch (Exception e) { Log.Warn("Controles: " + e.Message); }
            return path;
        }

        // Construye el entorno de victory.exe sin pasar por la ventana de Foxhound:
        // esa ventana avisa de que hacen falta 52 GB y pide confirmación en cada
        // arranque, aunque el modo 16 GB ya no use un page file de 40 GB.
        public static string PhysicalFileStatus = "off";

        public static Dictionary<string, string> Environment(LauncherSettings s, GameInfo game, SysInfo sys)
        {
            Dictionary<string, string> env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string kv in Base)
            {
                int eq = kv.IndexOf('=');
                env[kv.Substring(0, eq)] = kv.Substring(eq + 1);
            }
            // Los switches manuales de launcher.ini se aplican antes que los que
            // decide el launcher: un valor viejo no puede pisar la resolución, el
            // perfil ni el modo de memoria elegidos ahora. OwnedExtra bloquea los
            // nombres que controla el launcher para que no queden activos al
            // cambiar de preset.
            Dictionary<string, string> map = Read();
            string existing = map.ContainsKey("extra") ? map["extra"] : "";
            foreach (string raw in existing.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                string name = eq > 0 ? line.Substring(0, eq).Trim() : line;
                if (!name.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase)) name = "VICTORY_" + name;
                name = name.ToUpperInvariant();
                if (OwnedExtra.Contains(name)) continue;
                env[name] = eq > 0 ? line.Substring(eq + 1).Trim() : "";
            }
            env["VICTORY_LAUNCHER_DIR"] = Paths.Foxhound;
            // Foxhound busca el perfil primero en %LOCALAPPDATA%\foxhound\profiles y un
            // perfil viejo instalado allí ganaría al incluido. Fijamos la carpeta del
            // launcher para que --prepare y la partida usen siempre el mismo perfil.
            if (File.Exists(Paths.ProfileToml)) env["VICTORY_TITLE_PROFILE_DIR"] = Paths.Foxhound;
            if (File.Exists(Paths.BcpackTables)) env["VICTORY_BCPACK_TABLES"] = Paths.BcpackTables;
            env["VICTORY_GAME_DIR"] = game != null ? game.Dir : "";
            if (game != null && !string.IsNullOrEmpty(game.Exe)) env["VICTORY_TITLE_EXE"] = game.Exe;
            env["VICTORY_DISPLAY"] = "fullscreen";
            env["VICTORY_LOG"] = "info";
            env["VICTORY_CONTROLS_FILE"] = EnsureControls();
            if (s.Resolution == "1440") env["VICTORY_NATIVE_1440P"] = "1";
            if (s.Fps == "40") env["VICTORY_FRAME_INTERVAL_MS"] = "25";
            else if (s.Fps == "60") env["VICTORY_FRAME_INTERVAL_MS"] = "16.667";
            else if (s.Fps == "none") env["VICTORY_FRAME_INTERVAL_MS"] = "0";
            if (s.Dlss != "off" && File.Exists(Paths.Interposer))
            {
                env["VICTORY_DLSS"] = "1";
                env["VICTORY_DLSS_MODE"] = NormalizeDlss(s.Dlss);
                env["VICTORY_STREAMLINE_DIR"] = Paths.StreamlineX64;
            }
            if (s.Textures == "ondemand") env["VICTORY_LEVELS_ON_DEMAND"] = "1";
            if (s.PcMemory == "save")
            {
                env["VICTORY_WINDOW_KB"] = "1024";
                env["VICTORY_WINDOW_TAILS"] = "1";
                env["VICTORY_LOOSE_READ"] = "1";
                env["VICTORY_STREAM_BOUND"] = "1";
            }
            if (s.FpsCounter) env["VICTORY_FPS_OVERLAY"] = "1";
            if (s.Stats) env["VICTORY_PANEL"] = "1";
            env["VICTORY_CACHE_DIR"] = s.EffectiveCacheDir;

            string physical = Path.Combine(s.EffectiveCacheDir, "physical");
            string why = "";
            if (EnsurePhysicalDir(physical, out why))
            {
                env["VICTORY_FILE_PHYSICAL"] = "1";
                env["VICTORY_FILE_PHYSICAL_DIR"] = physical;
                PhysicalFileStatus = physical;
            }
            else
            {
                // Sin el archivo físico el juego compromete ~6 GB más: se desactiva
                // de verdad (no se deja la variable a medias) y queda en el aviso.
                env["VICTORY_FILE_PHYSICAL"] = "0";
                // Una carpeta antigua heredada de la sesión no debe sobrevivir a
                // la desactivación; victory solo mira el flag, pero el log debe
                // reflejar la decisión real.
                env.Remove("VICTORY_FILE_PHYSICAL_DIR");
                PhysicalFileStatus = "off: " + why;
                Log.Warn("Archivo físico de victory desactivado: " + why);
            }
            if (sys != null && sys.RamGb > 0 && sys.RamGb <= 32.0) env["VICTORY_RESIDENCY_LIMITED"] = "1";
            if (s.MemoryTiled) env["VICTORY_WINDOWS_TILED"] = "1";
            env["VICTORY_MEMORY_MAP"] = s.MemoryMap ? "1" : "0";
            return env;
        }

        // CreateDirectory puede tener éxito en una carpeta de solo lectura o en un
        // disco lleno hasta que se escribe: se prueba un archivo real y se borra.
        public static bool EnsurePhysicalDir(string dir, out string error)
        {
            error = "";
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".flamingo-write-test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        // --game acepta carpeta o ejecutable; se pasa el .exe concreto para que
        // victory compruebe el perfil contra la copia que se va a ejecutar.
        public static string PrepareArguments(GameInfo game)
        {
            return "--prepare --game \"" + game.Exe + "\"";
        }

        public static Dictionary<string, string> PrepareEnvironment(LauncherSettings s, GameInfo game, SysInfo sys)
        {
            Dictionary<string, string> env = Environment(s, game, sys);
            // Las herramientas de shaders no pueden preguntar a la tarjeta: NVIDIA e
            // Intel ejecutan oleadas de 32 lanes; AMD, las 64 de la consola.
            if (sys == null || !sys.Amd) env["VICTORY_HOST_WAVE"] = "32";
            return env;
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
        // El único tamaño fijo que ofrece el launcher. El modo de 40 GB ya no existe:
        // o Windows gestiona el page file, o se fijan 4 GB para el modo 16 GB.
        public const int SmallSizeMb = 4096;
        public const long SmallMinFreeBytes = 8L * 1024 * 1024 * 1024;

        public static string ChooseDrive(SysInfo sys, GameInfo game)
        {
            return ChooseDrive(sys, game, SmallMinFreeBytes);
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

        public static bool Configure(string driveRoot, int sizeMb, out string message)
        {
            message = "";
            try
            {
                Paths.Ensure();
                DriveInfo d = new DriveInfo(driveRoot);
                long minFree = SmallMinFreeBytes;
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
                sb.AppendLine("  $cs = Get-WmiObject -Class Win32_ComputerSystem -EnableAllPrivileges");
                sb.AppendLine("  if ($cs.AutomaticManagedPagefile) {");
                sb.AppendLine("    $cs.AutomaticManagedPagefile = $false");
                sb.AppendLine("    try { $cs.Put() | Out-Null } catch { }");
                sb.AppendLine("  }");
                sb.AppendLine("  if ((Get-CimInstance -ClassName Win32_ComputerSystem).AutomaticManagedPagefile) { throw 'Windows sigue gestionando el page file.' }");
                sb.AppendLine("  $name = $drive + 'pagefile.sys'");
                sb.AppendLine("  $settings = @(Get-WmiObject -Class Win32_PageFileSetting -EnableAllPrivileges -ErrorAction SilentlyContinue)");
                sb.AppendLine("  $pf = $settings | Where-Object { $_.Name -ieq $name } | Select-Object -First 1");
                sb.AppendLine("  if ($pf) { $pf.InitialSize = " + sizeMb + "; $pf.MaximumSize = " + sizeMb + "; $pf.Put() | Out-Null }");
                sb.AppendLine("  else { Set-WmiInstance -Class Win32_PageFileSetting -Arguments @{Name=$name;InitialSize=" + sizeMb + ";MaximumSize=" + sizeMb + "} -EnableAllPrivileges | Out-Null }");
                sb.AppendLine("  foreach ($other in $settings) { if ($other.Name -ine $name) { try { $other.Delete() | Out-Null } catch { } } }");
                sb.AppendLine("  $check = @(Get-WmiObject -Class Win32_PageFileSetting -EnableAllPrivileges -ErrorAction SilentlyContinue | Where-Object { $_.Name -ieq $name })");
                sb.AppendLine("  if ($check.Count -eq 0) { throw 'Windows no guardo la configuracion del page file.' }");
                sb.AppendLine("  if ([int]$check[0].InitialSize -ne " + sizeMb + " -or [int]$check[0].MaximumSize -ne " + sizeMb + ") { throw 'Windows guardo otro tamano de page file.' }");
                sb.AppendLine("  Set-Content -Path $result -Value 'OK' -Encoding ASCII");
                sb.AppendLine("} catch {");
                sb.AppendLine("  Set-Content -Path $result -Value ('ERROR: ' + $_.Exception.Message) -Encoding ASCII");
                sb.AppendLine("  exit 1");
                sb.AppendLine("}");
                File.WriteAllText(script, sb.ToString(), new UTF8Encoding(true));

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

        // Devuelve el page file a "gestionado por Windows": sin tamaño fijo, crece
        // solo hasta donde haga falta. Es la alternativa al page file fijo de 40 GB
        // y no reserva 40 GB por adelantado.
        public static bool ConfigureManaged(string driveRoot, out string message)
        {
            message = "";
            try
            {
                Paths.Ensure();
                // Windows crea el page file gestionado en el volumen del sistema.
                // El espacio que importa es el de esa unidad, no el del juego.
                string systemRoot = Path.GetPathRoot(Environment.SystemDirectory);
                if (!string.IsNullOrEmpty(systemRoot))
                {
                    DriveInfo d = new DriveInfo(systemRoot);
                    if (d.AvailableFreeSpace < SmallMinFreeBytes)
                    {
                        message = "Quedan menos de " + (SmallMinFreeBytes / 1073741824L) + " GB libres en " + systemRoot +
                            ". Windows necesita espacio para ampliar el page file cuando el juego lo pida.";
                        return false;
                    }
                }
                string result = Path.Combine(Paths.Home, "set-pagefile.result");
                try { if (File.Exists(result)) File.Delete(result); } catch { }
                string script = Path.Combine(Paths.Home, "set-pagefile-managed.ps1");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("$ErrorActionPreference = 'Stop'");
                sb.AppendLine("$result = '" + result.Replace("'", "''") + "'");
                sb.AppendLine("try {");
                sb.AppendLine("  $cs = Get-WmiObject -Class Win32_ComputerSystem -EnableAllPrivileges");
                sb.AppendLine("  if (-not $cs.AutomaticManagedPagefile) {");
                sb.AppendLine("    $cs.AutomaticManagedPagefile = $true");
                sb.AppendLine("    try { $cs.Put() | Out-Null } catch { }");
                sb.AppendLine("  }");
                sb.AppendLine("  if (-not (Get-CimInstance -ClassName Win32_ComputerSystem).AutomaticManagedPagefile) { throw 'Windows no activo la gestion automatica del page file.' }");
                sb.AppendLine("  $settings = @(Get-WmiObject -Class Win32_PageFileSetting -EnableAllPrivileges -ErrorAction SilentlyContinue)");
                sb.AppendLine("  foreach ($pf in $settings) { try { $pf.Delete() | Out-Null } catch { } }");
                sb.AppendLine("  Set-Content -Path $result -Value 'OK' -Encoding ASCII");
                sb.AppendLine("} catch {");
                sb.AppendLine("  Set-Content -Path $result -Value ('ERROR: ' + $_.Exception.Message) -Encoding ASCII");
                sb.AppendLine("  exit 1");
                sb.AppendLine("}");
                File.WriteAllText(script, sb.ToString(), new UTF8Encoding(true));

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
                        message = "Page file gestionado por Windows: no se fija ningún tamaño y crecerá solo si el juego lo necesita. Reinicia Windows para aplicar el cambio.";
                        Log.Info(message);
                        return true;
                    }
                    message = text;
                    return false;
                }
                message = "Windows no confirmó el cambio. Abre 'Configuración avanzada del sistema' y activa 'Administrar automáticamente el tamaño del archivo de paginación'.";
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
        // El launcher puede cerrarse mientras --prepare sigue vivo: al salir el
        // proceso .NET, la cancelación no llega a ejecutarse y Foxhound quedaría
        // huérfano escribiendo la caché. Window_Closing mata el árbol activo.
        static Process _active;

        public static void KillActive()
        {
            Process p;
            lock (typeof(ProcessRunner)) { p = _active; }
            if (p != null) KillTree(p);
        }

        // Process.Kill mata solo el proceso padre: los `victory shaders/warm` que
        // lanza Foxhound siguen ocupando la caché. taskkill /T mata el árbol.
        static void KillTree(Process p)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("taskkill", "/PID " + p.Id + " /T /F");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process k = Process.Start(psi)) { k.WaitForExit(5000); }
            }
            catch { try { p.Kill(); } catch { } }
        }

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
            psi.StandardOutputEncoding = new UTF8Encoding(false);
            psi.StandardErrorEncoding = new UTF8Encoding(false);
            // Un VICTORY_* que quede en la sesión no debe colarse en la partida: el
            // entorno se construye entero, como hace Foxhound con victory.exe.
            List<string> inherited = new List<string>();
            foreach (string key in psi.EnvironmentVariables.Keys)
                if (key.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase)) inherited.Add(key);
            foreach (string key in inherited) psi.EnvironmentVariables.Remove(key);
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
                try
                {
                    p.Start();
                    lock (typeof(ProcessRunner)) { _active = p; }
                    if (onLine != null)
                    {
                        p.BeginOutputReadLine();
                        p.BeginErrorReadLine();
                    }
                    if (timeoutMs > 0)
                    {
                        if (!p.WaitForExit(timeoutMs))
                        {
                            KillTree(p);
                            return -1;
                        }
                    }
                    else
                    {
                        while (!p.WaitForExit(500))
                        {
                            if (ct.IsCancellationRequested)
                            {
                                KillTree(p);
                                return -2;
                            }
                        }
                    }
                    p.WaitForExit(1000);
                    return p.ExitCode;
                }
                finally
                {
                    lock (typeof(ProcessRunner)) { if (_active == p) _active = null; }
                }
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
            psi.StandardOutputEncoding = new UTF8Encoding(false);
            psi.StandardErrorEncoding = new UTF8Encoding(false);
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
                b.AppendLine("RAM: " + sys.RamGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB · comprometible ahora " + sys.CommitGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB · máximo estimado " + sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB");
                b.AppendLine("Page file: " + sys.PageFileText + (sys.PageFileAutomatic ? " · gestionado" : sys.PageFileSmallOk ? " · 16+4 experimental" : sys.PageFileMaxGb > 0 ? " · fijo" : "") + (sys.MemoryReady ? " · OK" : " · INSUFICIENTE"));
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
            double cacheFree = Disk.FreeGb(s.EffectiveCacheDir);
            b.AppendLine("Caché: " + s.EffectiveCacheDir + (cacheFree >= 0 ? " · " + cacheFree.ToString("0.#", CultureInfo.InvariantCulture) + " GB libres" : ""));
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
