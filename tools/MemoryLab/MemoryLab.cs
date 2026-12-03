// MemoryLab: mide el coste real de commit de las distintas formas de memoria que usa
// Foxhound en Windows. No necesita GPU ni el juego.
//
//   MemoryLab.exe --quick     pruebas de 1 GiB (rÃ¡pido)
//   MemoryLab.exe --full      pruebas de 4 GiB (mÃ¡s lento, mÃ¡s representativo)
//   MemoryLab.exe --test <nombre> <MiB>   una sola prueba (uso interno)
//
// Cada prueba corre en un proceso hijo para que el commit y el working set no se
// contaminen entre medidas. El padre escribe un CSV en artifacts\memorylab.
//
// Compilar (x64, .NET Framework 4.8):
//   csc.exe /nologo /target:exe /platform:x64 /optimize+ /out:MemoryLab.exe MemoryLab.cs

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace MemoryLab
{
    internal static class Program
    {
        private const long KiB = 1024L;
        private const long MiB = 1024L * KiB;
        private const long GiB = 1024L * MiB;

        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint MEM_RESERVE_PLACEHOLDER = 0x00040000;
        private const uint MEM_REPLACE_PLACEHOLDER = 0x00004000;
        private const uint MEM_PRESERVE_PLACEHOLDER = 0x00000002;
        private const uint PAGE_READWRITE = 0x04;
        private const uint PAGE_NOACCESS = 0x01;
        private const uint FILE_MAP_WRITE = 0x0002;
        private const int ERROR_ACCESS_DENIED = 5;
        private const int ERROR_NOT_ENOUGH_MEMORY = 8;
        private const int ERROR_OUTOFMEMORY = 14;

        [StructLayout(LayoutKind.Sequential)]
        private class MEMORYSTATUSEX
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

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_MEMORY_COUNTERS_EX
        {
            public uint cb;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize;
            public UIntPtr WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage;
            public UIntPtr QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage;
            public UIntPtr QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage;
            public UIntPtr PeakPagefileUsage;
            public UIntPtr PrivateUsage;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetProcessMemoryInfo(IntPtr process, out PROCESS_MEMORY_COUNTERS_EX counters, uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint allocationType, uint protect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFree(IntPtr address, UIntPtr size, uint freeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateFileMapping(IntPtr file, IntPtr attributes, uint protect, uint maxHigh, uint maxLow, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr MapViewOfFile(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, UIntPtr bytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr MapViewOfFileEx(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, UIntPtr bytes, IntPtr baseAddress);

        [DllImport("kernelbase.dll", SetLastError = true)]
        private static extern IntPtr VirtualAlloc2(IntPtr process, IntPtr baseAddress, UIntPtr size, uint allocationType, uint protect, IntPtr parameters, uint parameterCount);

        [DllImport("kernelbase.dll", SetLastError = true)]
        private static extern IntPtr MapViewOfFile3(IntPtr mapping, IntPtr process, IntPtr baseAddress, ulong offset, UIntPtr viewSize, uint allocationType, uint protect, IntPtr parameters, uint parameterCount);

        [DllImport("kernelbase.dll", SetLastError = true)]
        private static extern bool UnmapViewOfFile2(IntPtr process, IntPtr baseAddress, uint unmapFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool UnmapViewOfFile(IntPtr address);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        private sealed class Snapshot
        {
            public ulong CommitLimit;
            public ulong CommitUsed;
            public ulong PrivateBytes;
            public ulong PagefileBytes;
            public ulong WorkingSet;
        }

        private sealed class Result
        {
            public string Name;
            public long Requested;
            public long Touched;
            public Snapshot Before;
            public Snapshot AfterAlloc;
            public Snapshot AfterTouch;
            public Snapshot AfterFree;
            public double ElapsedMs;
            public string Status;
            public string Error;
        }

        private static Snapshot Take()
        {
            MEMORYSTATUSEX m = new MEMORYSTATUSEX();
            m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            if (!GlobalMemoryStatusEx(m))
                throw new InvalidOperationException("GlobalMemoryStatusEx fallÃ³: " + Marshal.GetLastWin32Error());

            PROCESS_MEMORY_COUNTERS_EX p = new PROCESS_MEMORY_COUNTERS_EX();
            p.cb = (uint)Marshal.SizeOf(typeof(PROCESS_MEMORY_COUNTERS_EX));
            if (!GetProcessMemoryInfo(Process.GetCurrentProcess().Handle, out p, p.cb))
                throw new InvalidOperationException("GetProcessMemoryInfo fallÃ³: " + Marshal.GetLastWin32Error());

            Snapshot s = new Snapshot();
            s.CommitLimit = m.ullTotalPageFile;
            s.CommitUsed = m.ullTotalPageFile - m.ullAvailPageFile;
            s.PrivateBytes = p.PrivateUsage.ToUInt64();
            s.PagefileBytes = p.PagefileUsage.ToUInt64();
            s.WorkingSet = p.WorkingSetSize.ToUInt64();
            return s;
        }

        private static void Touch(IntPtr baseAddress, long bytes, long stridePages)
        {
            long page = 4096;
            long stride = page * stridePages;
            byte value = 0x5A;
            for (long offset = 0; offset < bytes; offset += stride)
            {
                Marshal.WriteByte(new IntPtr(baseAddress.ToInt64() + offset), value);
                value++;
            }
        }

        private static long TouchedBytes(long bytes, long stridePages)
        {
            long page = 4096;
            long stride = page * stridePages;
            return ((bytes + stride - 1) / stride) * page;
        }

        private static string TestPrivate(long bytes, long stridePages)
        {
            Result r = new Result();
            r.Name = stridePages == 1 ? "private" : "private-sparse";
            r.Requested = bytes;
            r.Touched = TouchedBytes(bytes, stridePages);
            r.Before = Take();
            Stopwatch watch = Stopwatch.StartNew();
            IntPtr p = VirtualAlloc(IntPtr.Zero, (UIntPtr)bytes, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
            if (p == IntPtr.Zero)
            {
                r.Status = "FAIL";
                r.Error = "VirtualAlloc error " + Marshal.GetLastWin32Error();
                r.AfterAlloc = r.AfterTouch = r.AfterFree = r.Before;
                r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
                return Format(r);
            }
            r.AfterAlloc = Take();
            Touch(p, bytes, stridePages);
            r.AfterTouch = Take();
            VirtualFree(p, UIntPtr.Zero, MEM_RELEASE);
            r.AfterFree = Take();
            r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
            r.Status = "OK";
            return Format(r);
        }

        private static string TestMapping(long bytes, bool fileBacked, long stridePages)
        {
            Result r = new Result();
            r.Name = (fileBacked ? "file" : "pagefile") + (stridePages == 1 ? "" : "-sparse");
            r.Requested = bytes;
            r.Touched = TouchedBytes(bytes, stridePages);
            r.Before = Take();
            Stopwatch watch = Stopwatch.StartNew();

            string path = null;
            FileStream stream = null;
            IntPtr mapping = IntPtr.Zero;
            IntPtr view = IntPtr.Zero;
            try
            {
                if (fileBacked)
                {
                    string dir = Environment.GetEnvironmentVariable("MEMORYLAB_TEMP");
                    if (string.IsNullOrEmpty(dir))
                        dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "memorylab", "tmp");
                    Directory.CreateDirectory(dir);
                    path = Path.Combine(dir, "memorylab-" + Guid.NewGuid().ToString("N") + ".bin");
                    stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite,
                        FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.DeleteOnClose);
                    stream.SetLength(bytes);
                    mapping = CreateFileMapping(stream.SafeFileHandle.DangerousGetHandle(), IntPtr.Zero,
                        PAGE_READWRITE, (uint)(bytes >> 32), (uint)bytes, null);
                }
                else
                {
                    mapping = CreateFileMapping(new IntPtr(-1), IntPtr.Zero,
                        PAGE_READWRITE, (uint)(bytes >> 32), (uint)bytes, null);
                }
                if (mapping == IntPtr.Zero)
                {
                    r.Status = "FAIL";
                    r.Error = "CreateFileMapping error " + Marshal.GetLastWin32Error();
                    r.AfterAlloc = r.AfterTouch = r.AfterFree = r.Before;
                    r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
                    return Format(r);
                }
                view = MapViewOfFile(mapping, FILE_MAP_WRITE, 0, 0, (UIntPtr)bytes);
                if (view == IntPtr.Zero)
                {
                    r.Status = "FAIL";
                    r.Error = "MapViewOfFile error " + Marshal.GetLastWin32Error();
                    r.AfterAlloc = r.AfterTouch = r.AfterFree = r.Before;
                    r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
                    return Format(r);
                }
                r.AfterAlloc = Take();
                Touch(view, bytes, stridePages);
                r.AfterTouch = Take();
            }
            finally
            {
                if (view != IntPtr.Zero) UnmapViewOfFile(view);
                if (mapping != IntPtr.Zero) CloseHandle(mapping);
                if (stream != null) stream.Dispose();
                if (path != null)
                {
                    try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
            r.AfterFree = Take();
            r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
            r.Status = "OK";
            return Format(r);
        }

        private static string TestTiledFile(long bytes, long tileBytes, long strideBytes)
        {
            Result r = new Result();
            r.Name = "file-tiled";
            r.Requested = bytes;
            r.Touched = 0;
            r.Before = Take();
            Stopwatch watch = Stopwatch.StartNew();

            string path = null;
            FileStream stream = null;
            IntPtr mapping = IntPtr.Zero;
            IntPtr reserve = IntPtr.Zero;
            List<IntPtr> views = new List<IntPtr>();
            try
            {
                string dir = Environment.GetEnvironmentVariable("MEMORYLAB_TEMP");
                if (string.IsNullOrEmpty(dir))
                    dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "memorylab", "tmp");
                Directory.CreateDirectory(dir);
                path = Path.Combine(dir, "memorylab-" + Guid.NewGuid().ToString("N") + ".bin");
                stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite,
                    FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.DeleteOnClose);
                stream.SetLength(bytes);
                mapping = CreateFileMapping(stream.SafeFileHandle.DangerousGetHandle(), IntPtr.Zero,
                    PAGE_READWRITE, (uint)(bytes >> 32), (uint)bytes, null);
                if (mapping == IntPtr.Zero)
                {
                    r.Status = "FAIL";
                    r.Error = "CreateFileMapping error " + Marshal.GetLastWin32Error();
                    r.AfterAlloc = r.AfterTouch = r.AfterFree = r.Before;
                    r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
                    return Format(r);
                }
                // Se pide una base contigua y se libera: los views se mapean en esas
                // direcciones con MapViewOfFileEx. El pool real usa placeholders, pero
                // la contabilidad de commit y working set es la misma.
                reserve = VirtualAlloc(IntPtr.Zero, (UIntPtr)bytes, MEM_RESERVE, PAGE_NOACCESS);
                if (reserve == IntPtr.Zero)
                {
                    r.Status = "FAIL";
                    r.Error = "VirtualAlloc reserve error " + Marshal.GetLastWin32Error();
                    r.AfterAlloc = r.AfterTouch = r.AfterFree = r.Before;
                    r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
                    return Format(r);
                }
                IntPtr baseAddress = reserve;
                VirtualFree(reserve, UIntPtr.Zero, MEM_RELEASE);
                reserve = IntPtr.Zero;
                for (long offset = 0; offset < bytes; offset += strideBytes)
                {
                    IntPtr at = new IntPtr(baseAddress.ToInt64() + offset);
                    IntPtr view = MapViewOfFileEx(mapping, FILE_MAP_WRITE,
                        (uint)(offset >> 32), (uint)offset, (UIntPtr)tileBytes, at);
                    if (view == IntPtr.Zero)
                    {
                        r.Status = "FAIL";
                        r.Error = "MapViewOfFileEx at " + offset + " error " + Marshal.GetLastWin32Error();
                        r.AfterAlloc = r.AfterTouch = r.AfterFree = r.Before;
                        r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
                        return Format(r);
                    }
                    views.Add(view);
                    Touch(view, tileBytes, 1);
                    r.Touched += tileBytes;
                }
                r.AfterAlloc = Take();
                r.AfterTouch = Take();
            }
            finally
            {
                foreach (IntPtr view in views) UnmapViewOfFile(view);
                if (reserve != IntPtr.Zero) VirtualFree(reserve, UIntPtr.Zero, MEM_RELEASE);
                if (mapping != IntPtr.Zero) CloseHandle(mapping);
                if (stream != null) stream.Dispose();
                if (path != null)
                {
                    try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
            r.AfterFree = Take();
            r.ElapsedMs = watch.Elapsed.TotalMilliseconds;
            r.Status = "OK";
            return Format(r);
        }

        private static string Format(Result r)
        {
            StringBuilder b = new StringBuilder();
            b.Append("RESULT|").Append(r.Name).Append('|')
             .Append(r.Requested).Append('|').Append(r.Touched).Append('|')
             .Append(r.Before.CommitUsed).Append('|').Append(r.AfterAlloc.CommitUsed).Append('|')
             .Append(r.AfterTouch.CommitUsed).Append('|').Append(r.AfterFree.CommitUsed).Append('|')
             .Append(r.AfterTouch.PrivateBytes).Append('|').Append(r.AfterTouch.WorkingSet).Append('|')
             .Append(r.Before.WorkingSet).Append('|')
             .Append(r.ElapsedMs.ToString("0.0", CultureInfo.InvariantCulture)).Append('|')
             .Append(r.Status).Append('|').Append(r.Error ?? "");
            return b.ToString();
        }

        private static int RunChild(string[] args)
        {
            if (args.Length < 3)
            {
                Console.Error.WriteLine("Uso: MemoryLab.exe --test <nombre> <MiB>");
                return 2;
            }
            string name = args[1];
            long mib;
            if (!long.TryParse(args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out mib) || mib <= 0)
            {
                Console.Error.WriteLine("TamaÃ±o invÃ¡lido.");
                return 2;
            }
            long bytes = mib * MiB;
            string line;
            switch (name)
            {
                case "private": line = TestPrivate(bytes, 1); break;
                case "private-sparse": line = TestPrivate(bytes, 16); break;
                case "pagefile": line = TestMapping(bytes, false, 1); break;
                case "file": line = TestMapping(bytes, true, 1); break;
                case "file-sparse": line = TestMapping(bytes, true, 16); break;
                case "file-tiled": line = TestTiledFile(bytes, 64 * KiB, 1 * MiB); break;
                default:
                    Console.Error.WriteLine("Prueba desconocida: " + name);
                    return 2;
            }
            Console.WriteLine(line);
            return 0;
        }

        private static Result Parse(string line)
        {
            string[] p = line.Split('|');
            if (p.Length < 13 || p[0] != "RESULT") return null;
            Result r = new Result();
            r.Name = p[1];
            r.Requested = long.Parse(p[2], CultureInfo.InvariantCulture);
            r.Touched = long.Parse(p[3], CultureInfo.InvariantCulture);
            r.Before = new Snapshot();
            r.AfterAlloc = new Snapshot();
            r.AfterTouch = new Snapshot();
            r.AfterFree = new Snapshot();
            r.Before.CommitUsed = ulong.Parse(p[4], CultureInfo.InvariantCulture);
            r.AfterAlloc.CommitUsed = ulong.Parse(p[5], CultureInfo.InvariantCulture);
            r.AfterTouch.CommitUsed = ulong.Parse(p[6], CultureInfo.InvariantCulture);
            r.AfterFree.CommitUsed = ulong.Parse(p[7], CultureInfo.InvariantCulture);
            r.AfterTouch.PrivateBytes = ulong.Parse(p[8], CultureInfo.InvariantCulture);
            r.AfterTouch.WorkingSet = ulong.Parse(p[9], CultureInfo.InvariantCulture);
            r.Before.WorkingSet = ulong.Parse(p[10], CultureInfo.InvariantCulture);
            r.ElapsedMs = double.Parse(p[11], CultureInfo.InvariantCulture);
            r.Status = p[12];
            r.Error = p.Length > 13 ? p[13] : "";
            return r;
        }

        private static string Mb(ulong bytes)
        {
            return ((double)bytes / MiB).ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string Mb(long bytes)
        {
            return ((double)bytes / MiB).ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static int RunParent(string[] args)
        {
            bool quick = false;
            foreach (string a in args)
                if (a == "--quick") quick = true;

            long sizeMiB = quick ? 1024 : 4096;
            string[] tests = new string[] { "private", "private-sparse", "pagefile", "file", "file-sparse", "file-tiled" };

            string root = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "memorylab");
            Directory.CreateDirectory(root);
            string temp = Path.Combine(root, "tmp");
            Directory.CreateDirectory(temp);
            Environment.SetEnvironmentVariable("MEMORYLAB_TEMP", temp);

            string self = System.Reflection.Assembly.GetExecutingAssembly().Location;
            List<Result> results = new List<Result>();

            Console.WriteLine("MemoryLab: " + (quick ? "1 GiB" : "4 GiB") + " por prueba");
            Console.WriteLine("Commit del sistema antes de empezar: " + Mb(Take().CommitUsed) + " MB usados de " + Mb(Take().CommitLimit) + " MB");
            Console.WriteLine();

            foreach (string test in tests)
            {
                ProcessStartInfo psi = new ProcessStartInfo(self, "--test " + test + " " + sizeMiB);
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                psi.EnvironmentVariables["MEMORYLAB_TEMP"] = temp;
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    Result r = null;
                    foreach (string line in stdout.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (line.StartsWith("RESULT|", StringComparison.Ordinal)) r = Parse(line);
                    }
                    if (r == null)
                    {
                        r = new Result();
                        r.Name = test;
                        r.Requested = sizeMiB * MiB;
                        r.Status = "FAIL";
                        r.Error = "sin resultado; stderr=" + stderr.Trim();
                        r.Before = r.AfterAlloc = r.AfterTouch = r.AfterFree = Take();
                    }
                    results.Add(r);
                }
            }

            Console.WriteLine("Prueba            Pedido   Tocad   Commit+      Commit+     Privado     WorkingSet   ms      Estado");
            Console.WriteLine("                  MB       MB      al mapear    al tocar    al tocar    al tocar");
            foreach (Result r in results)
            {
                long commitAlloc = (long)r.AfterAlloc.CommitUsed - (long)r.Before.CommitUsed;
                long commitTouch = (long)r.AfterTouch.CommitUsed - (long)r.Before.CommitUsed;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "{0,-17} {1,8} {2,7} {3,12} {4,12} {5,11} {6,12} {7,7} {8}",
                    r.Name, Mb(r.Requested), Mb(r.Touched), Mb(commitAlloc), Mb(commitTouch),
                    Mb(r.AfterTouch.PrivateBytes), Mb(r.AfterTouch.WorkingSet), r.ElapsedMs.ToString("0", CultureInfo.InvariantCulture), r.Status));
                if (!string.IsNullOrEmpty(r.Error)) Console.WriteLine("  " + r.Error);
            }

            string csv = Path.Combine(root, "results-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv");
            using (StreamWriter w = new StreamWriter(csv, false, new UTF8Encoding(false)))
            {
                w.WriteLine("prueba,pedido_mb,tocado_mb,commit_antes_mb,commit_tras_mapear_mb,commit_tras_tocar_mb,commit_tras_liberar_mb,privado_mb,workingset_mb,workingset_antes_mb,ms,estado,error");
                foreach (Result r in results)
                {
                    w.WriteLine(string.Join(",", new string[] {
                        r.Name, Mb(r.Requested), Mb(r.Touched),
                        Mb(r.Before.CommitUsed), Mb(r.AfterAlloc.CommitUsed), Mb(r.AfterTouch.CommitUsed), Mb(r.AfterFree.CommitUsed),
                        Mb(r.AfterTouch.PrivateBytes), Mb(r.AfterTouch.WorkingSet), Mb(r.Before.WorkingSet),
                        r.ElapsedMs.ToString("0.0", CultureInfo.InvariantCulture), r.Status, (r.Error ?? "").Replace(",", ";")
                    }));
                }
            }
            Console.WriteLine();
            Console.WriteLine("CSV: " + csv);
            Console.WriteLine("Lectura: 'Commit+ al tocar' es lo que la asignaciÃ³n aÃ±ade al lÃ­mite de commit del sistema.");
            Console.WriteLine("Un archivo respaldado por disco no deberÃ­a aÃ±adir commit; una secciÃ³n de pagefile sÃ­.");
            return 0;
        }

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0 && args[0] == "--test") return RunChild(args);
                return RunParent(args);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("MemoryLab: " + ex);
                return 1;
            }
        }
    }
}

