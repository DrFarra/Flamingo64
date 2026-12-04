using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace Flamingo64
{
    public class MainWindow : Window
    {
        Grid _root;
        LauncherSettings _settings;
        SysInfo _sys;
        GameInfo _game;
        bool _demo;
        bool _busy;
        bool _playing;
        bool _closing;
        bool _loadingUi;
        bool _screenshot;
        string _page = "home";
        CancellationTokenSource _cts;
        DispatcherTimer _toastTimer;
        Process _gameProcess;
        RotateTransform _spin;
        Components.ProfileCheck _profileCheck;
        string _profileStamp = "";

        bool GameRunning
        {
            get
            {
                Process p = _gameProcess;
                if (p == null) return false;
                try { return !p.HasExited; } catch { return false; }
            }
        }

        // La caché de shaders puede ocupar ~10 GB (Foxhound), el archivo de
        // páginas físicas reserva 6,1 GiB enteros (xmem.rs, FileAllocationInfo)
        // y la preparación necesita varios GB más. 16 GB dejaba el archivo
        // físico sin margen; se piden 20 GB (solo es un aviso, no un bloqueo).
        const double CacheMinFreeGb = 20.0;

        Brush _accent, _accentSoft, _teal, _tealSoft, _amber, _amberSoft, _red, _redSoft, _blue, _text, _muted, _dim, _border;
        bool _demoFox = true, _demoStream = true, _demoProfile = true;

        public MainWindow(bool demo)
        {
            _demo = demo;
            Title = "Flamingo64 · Launcher";
            Width = 1200;
            Height = 800;
            MinWidth = 1024;
            MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(10, 14, 19));
            ResizeMode = ResizeMode.CanResize;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            LoadXaml();
            Content = _root;
            LoadBrushes();
            LoadWindowIcon();
            Wire();
            _settings = LauncherSettings.Load();
            _toastTimer = new DispatcherTimer();
            _toastTimer.Tick += ToastTimer_Tick;
            Log.Added += OnLogAdded;
            SourceInitialized += Window_SourceInitialized;
            Loaded += Window_Loaded;
            Closing += Window_Closing;
            AppendLog("info", "Flamingo64 Launcher " + typeof(MainWindow).Assembly.GetName().Version.ToString(3));
        }

        void LoadXaml()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream("Ui.xaml"))
            {
                if (stream == null) throw new InvalidOperationException("No se encontró la interfaz (Ui.xaml).");
                using (XmlReader reader = XmlReader.Create(stream))
                {
                    _root = (Grid)XamlReader.Load(reader);
                }
            }
            _spin = (RotateTransform)_root.FindName("OverlaySpin");
        }

        void LoadBrushes()
        {
            _accent = Res("AccentBrush");
            _accentSoft = Res("AccentSoftBrush");
            _teal = Res("TealBrush");
            _tealSoft = Res("TealSoftBrush");
            _amber = Res("AmberBrush");
            _amberSoft = Res("AmberSoftBrush");
            _red = Res("RedBrush");
            _redSoft = Res("RedSoftBrush");
            _blue = Res("BlueBrush");
            _text = Res("TextBrush");
            _muted = Res("MutedBrush");
            _dim = Res("DimBrush");
            _border = Res("BorderBrush");
        }

        Brush Res(string key) { return (Brush)_root.Resources[key]; }

        void LoadWindowIcon()
        {
            try
            {
                using (System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
                {
                    if (icon != null) Icon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch { }
        }

        TextBlock T(string name) { return (TextBlock)_root.FindName(name); }
        Border Bdr(string name) { return (Border)_root.FindName(name); }
        Button Btn(string name) { return (Button)_root.FindName(name); }
        Grid Grd(string name) { return (Grid)_root.FindName(name); }
        ProgressBar Prog(string name) { return (ProgressBar)_root.FindName(name); }
        RadioButton Rad(string name) { return (RadioButton)_root.FindName(name); }
        RichTextBox Rich(string name) { return (RichTextBox)_root.FindName(name); }

        void Wire()
        {
            Btn("RefreshButton").Click += async delegate { await RefreshAllAsync(false); Toast("Equipo actualizado", true); };
            Btn("HeroPlay").Click += async delegate { await HeroPlayAsync(); };
            Btn("HeroComponents").Click += delegate { Navigate("components"); };
            Btn("PrepareShadersButton").Click += async delegate { await PrepareShadersAsync(); };

            Bdr("NavHome").MouseLeftButtonUp += delegate { Navigate("home"); };
            Bdr("NavSystem").MouseLeftButtonUp += delegate { Navigate("system"); };
            Bdr("NavGame").MouseLeftButtonUp += delegate { Navigate("game"); };
            Bdr("NavComponents").MouseLeftButtonUp += delegate { Navigate("components"); };
            Bdr("NavProfile").MouseLeftButtonUp += delegate { Navigate("profile"); };
            Bdr("NavSettings").MouseLeftButtonUp += delegate { Navigate("settings"); };
            Bdr("NavLog").MouseLeftButtonUp += delegate { Navigate("log"); };

            Btn("StepGameAction").Click += delegate { ChooseGame(); };
            Btn("StepFoxAction").Click += async delegate { await InstallFoxhoundAsync(); };
            Btn("StepStreamAction").Click += async delegate { await InstallStreamlineAsync(); };
            Btn("StepProfileAction").Click += delegate { Navigate("profile"); };
            Btn("StepMemoryAction").Click += async delegate { await ConfigureManagedPageFileAsync(); };

            Btn("GameBrowse").Click += delegate { ChooseGame(); };
            Btn("GameAuto").Click += async delegate { await AutoFindGameAsync(false); };
            Btn("GameOpen").Click += delegate { OpenFolder(_settings.GameDir); };

            Btn("FoxAction").Click += async delegate { await InstallFoxhoundAsync(); };
            Btn("FoxFolder").Click += delegate { OpenFolder(Paths.Foxhound); };
            Btn("StreamAction").Click += async delegate { await InstallStreamlineAsync(); };
            Btn("StreamImport").Click += delegate { ImportStreamline(); };
            Btn("D3D12Action").Click += async delegate { await InstallD3D12Async(); };
            Btn("DownloadCancel").Click += delegate { CancelCurrent(); };

            Btn("ProfileBrowse").Click += delegate { BrowseProfile(); };
            Btn("ProfileSearch").Click += delegate { SearchProfile(); };
            Bdr("ProfileDrop").DragOver += ProfileDrop_DragOver;
            Bdr("ProfileDrop").DragLeave += delegate { Bdr("ProfileDrop").BorderBrush = _border; };
            Bdr("ProfileDrop").Drop += ProfileDrop_Drop;

            Btn("SysPageAction").Click += async delegate { await ConfigureManagedPageFileAsync(); };
            Btn("SysPageSmallAction").Click += async delegate { await ConfigureSmallPageFileAsync(); };
            Btn("SysPageOpen").Click += delegate { OpenWindowsMemorySettings(); };
            Btn("SysTestButton").Click += async delegate { await TestGpuAsync(); };

            Btn("CacheChange").Click += delegate { ChangeCache(); };
            Btn("OpenData").Click += delegate { OpenFolder(Paths.Home); };

            Btn("LogCopy").Click += delegate { CopyDiagnostics(); };
            Btn("LogReport").Click += delegate { ExportReport(); };
            Btn("LogOpenFolder").Click += delegate { OpenFolder(Paths.Logs); };
            Btn("LogClear").Click += delegate { ClearLogView(); };

            Btn("OverlayCancel").Click += delegate { CancelCurrent(); };
            Btn("OverlayClose").Click += delegate { HideOverlay(); };

            Rad("PresetC").Checked += delegate { if (!_loadingUi) ApplyPreset("c"); };
            Rad("PresetS").Checked += delegate { if (!_loadingUi) ApplyPreset("s"); };
            Rad("PresetX").Checked += delegate { if (!_loadingUi) ApplyPreset("x"); };
            Rad("Res1080").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Resolution = "1080"; }); };
            Rad("Res1440").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Resolution = "1440"; }); };
            Rad("DlssOff").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Dlss = "off"; }); };
            Rad("DlssDlaa").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Dlss = "dlaa"; }); };
            Rad("DlssQuality").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Dlss = "quality"; }); };
            Rad("DlssBalanced").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Dlss = "balanced"; }); };
            Rad("DlssPerformance").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Dlss = "performance"; }); };
            Rad("DlssUltra").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Dlss = "ultraperformance"; }); };
            Rad("FpsTitle").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Fps = "title"; }); };
            Rad("Fps40").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Fps = "40"; }); };
            Rad("Fps60").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Fps = "60"; }); };
            Rad("FpsNone").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Fps = "none"; }); };
            Rad("TexAuto").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Textures = "auto"; }); };
            Rad("TexSharp").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Textures = "sharp"; }); };
            Rad("TexOnDemand").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Textures = "ondemand"; }); };
            Rad("MemNormal").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.PcMemory = "normal"; }); };
            Rad("MemSave").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.PcMemory = "save"; }); };
            Rad("PrepYes").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.AutoPrepare = true; }); };
            Rad("PrepNo").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.AutoPrepare = false; }); };
            Rad("FpsCounterOff").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.FpsCounter = false; }); };
            Rad("FpsCounterOn").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.FpsCounter = true; }); };
            Rad("StatsOff").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Stats = false; }); };
            Rad("StatsOn").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.Stats = true; }); };
            Rad("TiledOff").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.MemoryTiled = false; }); };
            Rad("TiledOn").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.MemoryTiled = true; }); };
            Rad("MemMapOff").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.MemoryMap = false; }); };
            Rad("MemMapOn").Checked += delegate { if (!_loadingUi) SettingChanged(delegate { _settings.MemoryMap = true; }); };
        }

        void Window_SourceInitialized(object sender, EventArgs e)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                int on = 1;
                DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));
                int corner = 2;
                DwmSetWindowAttribute(hwnd, 33, ref corner, sizeof(int));
                int caption = 0x00130E0A;
                DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
                int text = 0x00F5EEE8;
                DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
            }
            catch { }
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        // Evita que Windows suspenda el equipo durante los 10-40 minutos de
        // --prepare (victory solo lo evita mientras corre el juego).
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);
        const uint ES_CONTINUOUS = 0x80000000;
        const uint ES_SYSTEM_REQUIRED = 0x00000001;

        async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (_demo)
            {
                if (!_screenshot) ApplyDemo();
                return;
            }
            await InitAsync();
        }

        void Window_Closing(object sender, CancelEventArgs e)
        {
            // victory escribe su registro por la salida redirigida: si el
            // launcher desaparece, el tubo se llena y el juego puede congelarse.
            bool gameRunning = false;
            try { gameRunning = _gameProcess != null && !_gameProcess.HasExited; } catch { }
            if (gameRunning)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "El juego sigue abierto.\n\n" +
                    "El launcher debe seguir ejecutándose para vaciar el registro del juego; si se cierra, el juego puede congelarse.\n\n" +
                    "Sí = minimizar el launcher y seguir jugando · No = cerrar el juego y salir",
                    "Flamingo64", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    try { WindowState = WindowState.Minimized; } catch { }
                    return;
                }
                // El cierre es intencionado: el evento Exited no debe abrir
                // otro diálogo de error mientras la ventana se está cerrando.
                _closing = true;
                try { _gameProcess.Kill(); } catch { }
            }
            try { if (_cts != null) _cts.Cancel(); } catch { }
            // Al cerrar, el proceso .NET termina antes de que el bucle de
            // cancelación pueda matar a Foxhound: se mata el árbol aquí.
            try { ProcessRunner.KillActive(); } catch { }
        }

        async Task InitAsync()
        {
            Log.Info("Inicio del launcher");
            try
            {
                if (Payload.NeedsExtract)
                {
                    ShowOverlay("Instalando componentes", "Extrayendo Foxhound, Streamline y el perfil incluido. Solo ocurre la primera vez.", true);
                    _cts = new CancellationTokenSource();
                    IProgress<PayloadProgress> progress = new Progress<PayloadProgress>(delegate(PayloadProgress p)
                    {
                        SetOverlayProgress(p.Percent, FormatBytes(p.Written) + " de " + FormatBytes(p.Total) + "  ·  " + p.Current);
                    });
                    await Task.Run(delegate { Payload.Extract(progress, _cts.Token); });
                    FinishOverlay("Componentes instalados", "Foxhound, Streamline y el perfil están listos.", true);
                    await Task.Delay(900);
                    HideOverlay();
                    // Si el paquete trae otro perfil o otro victory.exe, el sello de
                    // preparación cambia y hay que volver a preparar ya en este arranque.
                    _settings.Save();
                }
                await RefreshAllAsync(true);
                if (string.IsNullOrEmpty(_settings.GameDir) || _game == null || !_game.Valid)
                {
                    await AutoFindGameAsync(true);
                }
            }
            catch (OperationCanceledException)
            {
                HideOverlay();
                Toast("Instalación cancelada", false);
            }
            catch (Exception ex)
            {
                Log.Error("Inicio: " + ex);
                FinishOverlay("No se pudo preparar", ex.Message, false);
            }
        }

        async Task RefreshAllAsync(bool initial)
        {
            if (_demo) { ApplyDemo(); return; }
            try
            {
                SetHeader("Comprobando", "info");
                SysInfo sys = await Task.Run(delegate { return SysInfo.Detect(); });
                _sys = sys;
                _sys.SetGameDrive(_settings.GameDir);
                _game = GameInfo.Inspect(_settings.GameDir);
                // Con 16 GB de RAM las ventanas por tiles son el modo recomendado:
                // usan memoria solo para las páginas usadas y evitan depender de un
                // page file grande. Se activan solas en equipos de 20 GB o menos.
                if (_sys.RamGb > 0 && _sys.RamGb <= 20.0 && !_settings.MemoryTiled)
                {
                    _settings.MemoryTiled = true;
                    _settings.Save();
                    Log.Info("Ventanas por tiles activadas para " + _sys.RamGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB de RAM");
                }
                LoadSettingsUi();
                UpdateUi();
                Log.Info("Equipo: " + _sys.WindowsName + " · " + _sys.GpuName + " · " + _sys.RamGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB RAM · " + _sys.CommitGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB comprometibles");
                if (_game != null && _game.Valid)
                    Log.Info("Juego: " + _game.Title + " " + _game.Version + " · " + (_game.TotalBytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB");
            }
            catch (Exception ex)
            {
                Log.Error("Comprobación: " + ex);
                Toast("No se pudo comprobar el equipo: " + ex.Message, false);
            }
        }

        void UpdateUi()
        {
            if (_sys == null) return;
            bool gameOk = _game != null && _game.Valid;
            bool fox = FoxReady;
            bool stream = StreamReady;
            bool profile = ProfileReady;
            bool memReady = _sys.MemoryReady;
            bool memManaged = _sys.PageFileAutomatic;
            bool gpuBlocked = _sys.GpuBlocked;
            bool ready = gameOk && fox && stream && profile && memReady && !gpuBlocked;

            if (_busy) SetHeader("Trabajando", "info");
            else if (gpuBlocked) SetHeader("GPU no compatible", "bad");
            else if (!gameOk) SetHeader("Falta el juego", "warn");
            else if (!fox || !stream || !profile) SetHeader("Faltan componentes", "warn");
            else if (!memReady) SetHeader("Memoria justa", "warn");
            else if (_playing) SetHeader("Jugando", "info");
            else if (ready) SetHeader("Listo para jugar", "ok");
            else SetHeader("Revisar equipo", "warn");

            T("SideStatus").Text = _busy ? "Trabajando" : gpuBlocked ? "GPU no compatible" : !gameOk ? "Falta el juego" : !fox || !stream || !profile ? "Faltan componentes" : !memReady ? "Memoria justa" : _playing ? "Jugando" : "Listo";
            EllipseDot("SideDot", _busy || _playing ? "info" : gpuBlocked ? "bad" : ready ? "ok" : "warn");

            if (_playing) T("HeroPlayText").Text = "JUEGO EN CURSO";
            else if (gpuBlocked) T("HeroPlayText").Text = "VER EQUIPO";
            else if (!gameOk) T("HeroPlayText").Text = "ELEGIR JUEGO";
            else if (!fox || !stream) T("HeroPlayText").Text = "PREPARAR COMPONENTES";
            else if (!profile) T("HeroPlayText").Text = "AÑADIR PERFIL";
            else T("HeroPlayText").Text = "PREPARAR Y JUGAR";
            Btn("HeroPlay").IsEnabled = !_busy && !_playing;

            if (gameOk)
                T("HeroBuildText").Text = (_game.DeviceFamily.Length > 0 ? _game.DeviceFamily.ToUpperInvariant() : "XBOX SERIES") + "  ·  BUILD " + _game.Version;
            else T("HeroBuildText").Text = "XBOX SERIES  ·  GTA VI";

            SetStep("Game", gameOk
                ? _game.Title + " " + _game.Version + " · " + (_game.TotalBytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB"
                : (string.IsNullOrEmpty(_settings.GameDir) ? "Sin carpeta seleccionada" : "Carpeta incompleta: faltan archivos"),
                gameOk ? "Cambiar" : "Elegir", gameOk ? "ok" : "warn");

            SetStep("Fox", fox
                ? "v" + FoxVersion + " · runtime listo"
                : "No instalado · incluido en el launcher",
                fox ? "Reinstalar" : "Instalar", fox ? "ok" : "warn");

            SetStep("Stream", stream
                ? "v" + StreamVersion + " · Streamline listo"
                : "No instalado · incluido en el launcher",
                stream ? "Reinstalar" : "Instalar", stream ? "ok" : "warn");

            SetStep("Profile", profile
                ? "Incluido · build 1.0.2.1"
                : "Faltan profile.toml y bcpack-tables.bin",
                profile ? "Ver" : "Añadir", profile ? "ok" : "warn");

            SetStep("Memory", memReady
                ? _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB posibles · " + (memManaged ? "Windows gestiona el page file" : "page file de " + _sys.PageFileGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB")
                : _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB · deja que Windows gestione el page file",
                memReady ? "Revisar" : "Configurar", memReady ? "ok" : "warn");

            T("StatGpu").Text = CleanGpu(_sys.GpuName);
            T("StatGpuSub").Text = (_sys.GpuVramGb > 0 ? _sys.GpuVramGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB" : "VRAM ?") + (string.IsNullOrEmpty(_sys.GpuDriver) ? "" : " · driver " + _sys.GpuDriver);
            T("StatRam").Text = _sys.RamGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB";
            T("StatRamSub").Text = _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB posibles";
            T("StatPage").Text = _sys.PageFileGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB";
            T("StatPageSub").Text = memManaged ? "Windows gestiona · hasta " + _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB" : _sys.PageFileSmallOk ? "4 GB · 16 GB" : memReady ? "Suficiente" : "Sin margen";
            T("StatDisk").Text = _sys.GameFreeGb.ToString("0", CultureInfo.InvariantCulture) + " GB";
            T("StatDiskSub").Text = _sys.GameDrive + " libre";

            T("FirstRunText").Text = _settings.Prepared
                ? "Shaders y pipelines preparados. El juego arrancará en segundos; solo hay que repetirlo si cambias la resolución, las texturas, el perfil o la carpeta del juego. DLSS y los fps no lo afectan."
                : "El juego traduce unos 26.700 shaders la primera vez. Puede tardar entre 10 y 40 minutos; los siguientes arranques son rápidos.";
            Btn("PrepareShadersButton").IsEnabled = !_busy && !_playing && gameOk && fox && profile;
            Btn("PrepareShadersButton").Content = _settings.Prepared ? "Volver a preparar" : "Preparar shaders";

            // Equipo
            T("SysWindows").Text = _sys.WindowsName;
            T("SysWindowsSub").Text = _sys.WindowsSub;
            T("SysCpu").Text = _sys.CpuName;
            T("SysCpuSub").Text = _sys.Cores + " núcleos · " + _sys.Threads + " hilos";
            T("SysGpu").Text = CleanGpu(_sys.GpuName);
            T("SysGpuSub").Text = (_sys.GpuVramGb > 0 ? _sys.GpuVramGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB" : "VRAM ?") + (string.IsNullOrEmpty(_sys.GpuDriver) ? "" : " · driver " + _sys.GpuDriver);
            T("SysRam").Text = _sys.RamGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB";
            T("SysRamSub").Text = _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB posibles";
            T("SysPage").Text = _sys.PageFileGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB";
            T("SysPageSub").Text = _sys.PageFileAutomatic
                ? "Windows gestiona · hasta " + _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB"
                : (_sys.PageFileText.Length > 0
                    ? _sys.PageFileText + (_sys.PageFileOnSsd ? " · SSD" : (string.IsNullOrEmpty(_sys.PageFileDrive) ? "" : " · HDD o desconocido"))
                    : "Sin page file");
            T("SysRamIcon").Foreground = memReady ? _teal : _amber;
            Bdr("SysPageIconBg").Background = memReady ? _tealSoft : _amberSoft;
            T("SysPageIcon").Text = memReady ? "\uE73E" : "\uE7BA";
            T("SysPageIcon").Foreground = memReady ? _teal : _amber;
            T("SysDisk").Text = _sys.GameFreeGb.ToString("0", CultureInfo.InvariantCulture) + " GB libres";
            T("SysDiskSub").Text = _sys.GameDrive + " · juego";
            if (memManaged)
            {
                T("SysPageWarning").Text = "Windows gestiona el page file: sin tamaño fijo, puede crecer hasta unos " + _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB si el juego lo pide. Las páginas físicas del título van a un archivo del SSD y las ventanas por tiles mantienen el uso real bajo. Cierra el navegador y las apps de fondo antes de jugar." +
                    (_sys.PageFileOnSsd ? "" : " Si el page file acaba en un HDD, muévelo a un SSD.");
            }
            else if (memReady)
            {
                T("SysPageWarning").Text = "Page file fijo de " + _sys.PageFileGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB" +
                    (_sys.PageFileMaxGb > 0 ? " (máximo " + _sys.PageFileMaxGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB)" : "") +
                    ". Puedes dejarlo en manos de Windows y crecerá solo cuando haga falta. Las páginas físicas en archivo y las ventanas por tiles reducen el uso." +
                    (_sys.PageFileOnSsd ? "" : " Muévelo a un SSD para evitar tirones.");
            }
            else
            {
                T("SysPageWarning").Text = "Windows solo podría dar unos " + _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB y el juego puede necesitar más. Deja que Windows gestione el page file: sin tamaño fijo, crece solo cuando el juego lo pide." +
                    (_sys.PageFileDriveGb > 0 && _sys.PageFileFreeGb < 32.0 ? " Libera espacio en " + _sys.PageFileDrive + " (quedan " + _sys.PageFileFreeGb.ToString("0", CultureInfo.InvariantCulture) + " GB)." : "");
            }
            Btn("SysPageAction").Content = memManaged ? "Abrir memoria de Windows" : "Usar page file de Windows";
            Btn("SysPageSmallAction").Content = "Page file de 4 GB (experimental)";
            if (!string.IsNullOrEmpty(_sys.GpuWarning))
            {
                T("SysTestResult").Text = _sys.GpuWarning;
                T("SysTestResult").Foreground = _amber;
            }
            else
            {
                T("SysTestResult").Text = "Comprueba que la tarjeta expone Shader Model 6.6 y que DLSS está disponible. Se ejecuta con el runtime de Foxhound.";
                T("SysTestResult").Foreground = _muted;
            }
            Bdr("D3D12Card").Visibility = _sys.IsWin10 ? Visibility.Visible : Visibility.Collapsed;

            // Juego
            T("GamePath").Text = string.IsNullOrEmpty(_settings.GameDir) ? "Ninguna carpeta seleccionada" : _settings.GameDir;
            T("GamePath").ToolTip = string.IsNullOrEmpty(_settings.GameDir) ? null : _settings.GameDir;
            if (gameOk) SetPill(Bdr("GameStatusPill"), T("GameStatusText"), "Listo", "ok");
            else if (!string.IsNullOrEmpty(_settings.GameDir)) SetPill(Bdr("GameStatusPill"), T("GameStatusText"), "Incompleto", "warn");
            else SetPill(Bdr("GameStatusPill"), T("GameStatusText"), "Sin seleccionar", "warn");
            string exeDetail = "Falta";
            if (_game != null && _game.ExeOk)
                exeDetail = _demo ? "Presente" : (File.Exists(_game.Exe) ? FormatBytes(new FileInfo(_game.Exe).Length) : "game_scarlett_master.exe");
            SetCheck("GameCheckExe", _game != null && _game.ExeOk, exeDetail);
            SetCheck("GameCheckConfig", _game != null && _game.ConfigOk, _game != null && _game.ConfigOk ? _game.Version + " · " + _game.DeviceFamily : "Falta");
            SetCheck("GameCheckRpf", _game != null && _game.RpfOk, _game != null && _game.RpfOk ? _game.RpfCount + " archivos · " + (_game.TotalBytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB" : "Faltan");
            SetCheck("GameCheckSize", _game != null && _game.SizeOk, _game != null && _game.SizeOk ? "Tamaño correcto" : "Insuficiente");
            T("GameBuildTitle").Text = gameOk ? _game.Title : "—";
            T("GameBuildDetails").Text = gameOk
                ? _game.Version + " · TitleId " + _game.TitleId + " · " + _game.DeviceFamily
                : "Selecciona la carpeta del juego para leer la build.";
            Btn("GameOpen").IsEnabled = !string.IsNullOrEmpty(_settings.GameDir) && Directory.Exists(_settings.GameDir);

            // Componentes
            SetPill(Bdr("FoxStatusPill"), T("FoxStatusText"), fox ? "Listo" : "No instalado", fox ? "ok" : "warn");
            T("FoxDetail").Text = fox
                ? "v" + FoxVersion + " · " + Paths.Foxhound
                : "Runtime de compatibilidad. Se instala desde el paquete incluido o desde su release oficial.";
            Btn("FoxAction").Content = fox ? "Reinstalar" : "Instalar";
            SetPill(Bdr("StreamStatusPill"), T("StreamStatusText"), stream ? "Listo" : "No instalado", stream ? "ok" : "warn");
            T("StreamDetail").Text = stream
                ? "v" + StreamVersion + " · Streamline listo en " + Paths.StreamlineX64
                : "Habilita DLSS, pero el preset nativo no lo usa. Viene incluido en el launcher.";
            Btn("StreamAction").Content = stream ? "Reinstalar" : "Instalar";
            if (_sys.IsWin10)
            {
                SetPill(Bdr("D3D12StatusPill"), T("D3D12StatusText"), D3D12Ready ? "Listo" : "Falta", D3D12Ready ? "ok" : "warn");
                T("D3D12Detail").Text = D3D12Ready ? "D3D12Core.dll presente en " + Paths.D3D12 : "Windows 10 necesita el Agility SDK. Se descarga con victory.exe get-d3d12.";
                Btn("D3D12Action").Content = D3D12Ready ? "Reinstalar" : "Descargar";
            }

            // Perfil
            SetPill(Bdr("ProfileStatusPill"), T("ProfileStatusText"), profile ? "Instalado" : "Faltan archivos", profile ? "ok" : "warn");
            bool tomlOk = _demo || File.Exists(Paths.ProfileToml);
            bool tablesOk = _demo || File.Exists(Paths.BcpackTables);
            T("ProfileTomlDetail").Text = _demo ? "Incluido · perfil 0.8.3 · build 1.0.2.1" : (tomlOk ? FormatBytes(new FileInfo(Paths.ProfileToml).Length) + " · " + Paths.ProfileToml : "Sin instalar");
            T("ProfileTablesDetail").Text = _demo ? "Incluido · tablas BCPack · build 1.0.2.1" : (tablesOk ? FormatBytes(new FileInfo(Paths.BcpackTables).Length) + " · " + Paths.BcpackTables : "Sin instalar");
            T("ProfileTomlCheck").Text = tomlOk ? "\uE73E" : "";
            T("ProfileTablesCheck").Text = tablesOk ? "\uE73E" : "";
            T("ProfileTomlIcon").Foreground = tomlOk ? _teal : _dim;
            T("ProfileTablesIcon").Foreground = tablesOk ? _teal : _dim;
            string hash = ReadProfileHash();
            T("ProfileHashText").Text = string.IsNullOrEmpty(hash) ? Components.KnownBuildHash : hash;
            if (!_demo && !string.IsNullOrEmpty(hash) && hash != Components.KnownBuildHash)
            {
                T("ProfileWarning").Text = "Este perfil declara otra build. Foxhound usará sus roles y tablas, pero los parches de resolución, DLSS y frame rate pueden no aplicarse.";
                T("ProfileWarning").Visibility = Visibility.Visible;
            }
            else if (!_demo && tomlOk && (!Components.ProfileHasCanvas || !Components.PipelinesReady))
            {
                string msg = "";
                if (!Components.ProfileHasCanvas)
                    msg += "El perfil no tiene interface_canvas: el HUD se verá algo más grande a 1440p. ";
                if (!Components.PipelinesReady)
                    msg += "No incluye pipelines.bin: el primer arranque compilará pipelines sobre la marcha. ";
                msg += "El perfil 0.8.3.5 corrige ambas cosas; cárgalo aquí si lo tienes.";
                T("ProfileWarning").Text = msg;
                T("ProfileWarning").Visibility = Visibility.Visible;
            }
            else T("ProfileWarning").Visibility = Visibility.Collapsed;

            // Ajustes
            double cacheFree = Disk.FreeGb(_settings.EffectiveCacheDir);
            T("CachePath").Text = (cacheFree >= 0 ? cacheFree.ToString("0.#", CultureInfo.InvariantCulture) + " GB libres  ·  " :
                Directory.Exists(_settings.EffectiveCacheDir) ? "" : "sin acceso  ·  ") + _settings.EffectiveCacheDir;
            T("CachePath").Foreground = cacheFree < 0
                ? (Directory.Exists(_settings.EffectiveCacheDir) ? _muted : _amber)
                : (cacheFree >= CacheMinFreeGb ? _muted : _amber);
            T("SettingsNote").Text = "Guardado automáticamente · " + (_settings.Prepared ? "shaders preparados" : "shaders pendientes") + " · se aplican al siguiente arranque.";
            T("FooterRight").Text = _sys.WindowsName + "  ·  " + CleanGpu(_sys.GpuName) + "  ·  " + _sys.RamGb.ToString("0", CultureInfo.InvariantCulture) + " GB";
        }

        void SetHeader(string text, string state)
        {
            T("HeaderStatus").Text = text;
            if (state == "ok") { Bdr("HeaderPill").Background = _tealSoft; Bdr("HeaderPill").BorderBrush = Hex("#1D4A3E"); T("HeaderStatus").Foreground = _teal; EllipseDot("HeaderDot", "ok"); }
            else if (state == "bad") { Bdr("HeaderPill").Background = _redSoft; Bdr("HeaderPill").BorderBrush = Hex("#4A2328"); T("HeaderStatus").Foreground = _red; EllipseDot("HeaderDot", "bad"); }
            else if (state == "info") { Bdr("HeaderPill").Background = Hex("#12202F"); Bdr("HeaderPill").BorderBrush = Hex("#23405C"); T("HeaderStatus").Foreground = _blue; EllipseDot("HeaderDot", "info"); }
            else { Bdr("HeaderPill").Background = _amberSoft; Bdr("HeaderPill").BorderBrush = Hex("#3A2E18"); T("HeaderStatus").Foreground = _amber; EllipseDot("HeaderDot", "warn"); }
        }

        void SetPill(Border b, TextBlock t, string text, string state)
        {
            if (state == "ok") { b.Background = _tealSoft; b.BorderBrush = Hex("#1D4A3E"); t.Foreground = _teal; }
            else if (state == "bad") { b.Background = _redSoft; b.BorderBrush = Hex("#4A2328"); t.Foreground = _red; }
            else if (state == "info") { b.Background = Hex("#12202F"); b.BorderBrush = Hex("#23405C"); t.Foreground = _blue; }
            else { b.Background = _amberSoft; b.BorderBrush = Hex("#3A2E18"); t.Foreground = _amber; }
            t.Text = text;
        }

        void SetStep(string key, string detail, string action, string state)
        {
            T("Step" + key + "Icon").Text = state == "ok" ? "\uE73E" : "\uE7BA";
            T("Step" + key + "Icon").Foreground = state == "ok" ? _teal : _amber;
            Bdr("Step" + key + "IconBg").Background = state == "ok" ? _tealSoft : _amberSoft;
            T("Step" + key + "Detail").Text = detail;
            Btn("Step" + key + "Action").Content = action;
        }

        void SetCheck(string prefix, bool ok, string detail)
        {
            T(prefix + "Icon").Text = ok ? "\uE73E" : "\uE711";
            T(prefix + "Icon").Foreground = ok ? _teal : _red;
            T(prefix + "Detail").Text = detail;
        }

        void EllipseDot(string name, string state)
        {
            System.Windows.Shapes.Ellipse e = (System.Windows.Shapes.Ellipse)_root.FindName(name);
            if (e == null) return;
            e.Fill = state == "ok" ? _teal : state == "bad" ? _red : state == "info" ? _blue : _amber;
        }

        Brush Hex(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        string CleanGpu(string name)
        {
            if (string.IsNullOrEmpty(name)) return "—";
            string s = name.Replace("NVIDIA ", "").Replace("AMD ", "").Replace("Intel(R) ", "").Replace("Intel ", "");
            return s.Trim();
        }

        string ReadProfileHash()
        {
            try
            {
                if (!File.Exists(Paths.ProfileToml)) return "";
                Match m = Regex.Match(File.ReadAllText(Paths.ProfileToml), "blake3\\s*=\\s*\"([0-9a-fA-F]{64})\"");
                return m.Success ? m.Groups[1].Value.ToLowerInvariant() : "";
            }
            catch { return ""; }
        }

        bool FoxReady { get { return _demo ? _demoFox : Components.FoxhoundReady; } }
        bool StreamReady { get { return _demo ? _demoStream : Components.StreamlineReady; } }
        bool ProfileReady { get { return _demo ? _demoProfile : Components.ProfileReady; } }
        bool D3D12Ready { get { return _demo ? true : Components.D3D12Ready; } }
        string FoxVersion { get { return _demo ? "0.8.3.5" : Components.FoxhoundVersion; } }
        string StreamVersion { get { return _demo ? "2.14.16" : Components.StreamlineVersion; } }

        void Navigate(string page)
        {
            _page = page;
            string[] keys = new string[] { "Home", "System", "Game", "Components", "Profile", "Settings", "Log" };
            string[] pages = new string[] { "PageHome", "PageSystem", "PageGame", "PageComponents", "PageProfile", "PageSettings", "PageLog" };
            string title = "Inicio";
            string subtitle = "Tu copia de GTA VI, lista en unos minutos.";
            for (int i = 0; i < keys.Length; i++)
            {
                bool selected = string.Equals(keys[i], page, StringComparison.OrdinalIgnoreCase);
                Grd(pages[i]).Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
                Border nav = Bdr("Nav" + keys[i]);
                if (selected) nav.Background = Hex("#16212C"); else nav.ClearValue(Border.BackgroundProperty);
                Bdr("Nav" + keys[i] + "Bar").Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
                T("Nav" + keys[i] + "Icon").Foreground = selected ? _accent : _muted;
                T("Nav" + keys[i] + "Text").Foreground = selected ? _text : _muted;
                T("Nav" + keys[i] + "Text").FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            }
            if (page == "system") { title = "Equipo"; subtitle = "Hardware, memoria y compatibilidad."; }
            else if (page == "game") { title = "Juego"; subtitle = "La carpeta y la build que se van a ejecutar."; }
            else if (page == "components") { title = "Componentes"; subtitle = "Foxhound, Streamline y el runtime de Direct3D 12."; }
            else if (page == "profile") { title = "Perfil del título"; subtitle = "El perfil que adapta esta build a Foxhound."; }
            else if (page == "settings") { title = "Ajustes"; subtitle = "Preset, DLSS, memoria y caché."; }
            else if (page == "log") { title = "Registro"; subtitle = "Todo lo que hace el launcher y el runtime."; ScrollLogToEnd(); }
            T("PageTitle").Text = title;
            T("PageSubtitle").Text = subtitle;
        }

        void ApplyPreset(string preset)
        {
            if (_loadingUi) return;
            _settings.Preset = preset;
            if (preset == "c")
            {
                _settings.Resolution = "1440";
                _settings.Dlss = "off";
                _settings.Fps = "title";
                _settings.PcMemory = "save";
            }
            else if (preset == "s")
            {
                _settings.Resolution = "1080";
                _settings.Dlss = "off";
                _settings.Fps = "title";
                _settings.PcMemory = "save";
            }
            else if (preset == "x")
            {
                _settings.Resolution = "1440";
                _settings.Dlss = "off";
                _settings.Fps = "none";
                _settings.PcMemory = "save";
            }
            _settings.Save();
            LoadSettingsUi();
            UpdateUi();
            WriteConfigSafe();
        }

        void SettingChanged(Action apply)
        {
            if (_loadingUi) return;
            apply();
            _settings.Preset = "custom";
            _settings.Save();
            LoadSettingsUi();
            UpdateUi();
            WriteConfigSafe();
        }

        void LoadSettingsUi()
        {
            if (_settings == null) return;
            _loadingUi = true;
            try
            {
                Rad("PresetC").IsChecked = _settings.Preset == "c";
                Rad("PresetS").IsChecked = _settings.Preset == "s";
                Rad("PresetX").IsChecked = _settings.Preset == "x";
                Rad("Res1080").IsChecked = _settings.Resolution != "1440";
                Rad("Res1440").IsChecked = _settings.Resolution == "1440";
                Rad("DlssOff").IsChecked = _settings.Dlss == "off";
                Rad("DlssDlaa").IsChecked = _settings.Dlss == "dlaa";
                Rad("DlssQuality").IsChecked = _settings.Dlss == "quality";
                Rad("DlssBalanced").IsChecked = _settings.Dlss == "balanced";
                Rad("DlssPerformance").IsChecked = _settings.Dlss == "performance";
                Rad("DlssUltra").IsChecked = _settings.Dlss == "ultraperformance";
                Rad("FpsTitle").IsChecked = _settings.Fps == "title";
                Rad("Fps40").IsChecked = _settings.Fps == "40";
                Rad("Fps60").IsChecked = _settings.Fps == "60";
                Rad("FpsNone").IsChecked = _settings.Fps == "none";
                Rad("TexAuto").IsChecked = _settings.Textures == "auto";
                Rad("TexSharp").IsChecked = _settings.Textures == "sharp";
                Rad("TexOnDemand").IsChecked = _settings.Textures == "ondemand";
                Rad("MemNormal").IsChecked = _settings.PcMemory == "normal";
                Rad("MemSave").IsChecked = _settings.PcMemory != "normal";
                Rad("PrepYes").IsChecked = _settings.AutoPrepare;
                Rad("PrepNo").IsChecked = !_settings.AutoPrepare;
                Rad("FpsCounterOff").IsChecked = !_settings.FpsCounter;
                Rad("FpsCounterOn").IsChecked = _settings.FpsCounter;
                Rad("StatsOff").IsChecked = !_settings.Stats;
                Rad("StatsOn").IsChecked = _settings.Stats;
                Rad("TiledOff").IsChecked = !_settings.MemoryTiled;
                Rad("TiledOn").IsChecked = _settings.MemoryTiled;
                Rad("MemMapOff").IsChecked = !_settings.MemoryMap;
                Rad("MemMapOn").IsChecked = _settings.MemoryMap;
                T("CachePath").Text = _settings.EffectiveCacheDir;
            }
            finally { _loadingUi = false; }
        }

        bool WriteConfigSafe()
        {
            if (_demo) return true;
            if (_game == null || !_game.Valid) return false;
            try { FoxhoundConfig.Write(_settings, _game, _sys != null ? _sys.RamGb : 0); return true; }
            catch (Exception e)
            {
                Log.Warn("No se pudo escribir la configuración de Foxhound: " + e.Message);
                return false;
            }
        }

        async Task HeroPlayAsync()
        {
            if (_demo) { Toast("Modo demostración: aquí se prepararía el juego.", true); return; }
            if (_busy) return;
            if (GameRunning)
            {
                Toast("El juego ya está abierto. Ciérralo antes de preparar otra partida.", false);
                return;
            }
            if (_sys == null) await RefreshAllAsync(false);
            if (_sys != null && _sys.GpuBlocked)
            {
                Navigate("system");
                MessageBox.Show(this, _sys.GpuWarning, "GPU no compatible", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (_sys == null || _game == null || !_game.Valid)
            {
                if (string.IsNullOrEmpty(_settings.GameDir)) await AutoFindGameAsync(false);
                if (_game == null || !_game.Valid) { Navigate("game"); return; }
            }
            _busy = true;
            UpdateUi();
            try
            {
                if (!(await EnsureComponentsAsync())) return;

                if (!(await EnsureProfileAsync())) return;
                if (!(await EnsureMemoryAsync())) return;
                if (!EnsureCache()) return;

                WriteConfigSafe();
                if (FoxhoundConfig.PhysicalFileStatus != null && FoxhoundConfig.PhysicalFileStatus.StartsWith("off:", StringComparison.Ordinal))
                    Toast("Archivo físico de memoria desactivado: el juego usará más RAM.", false);
                if (_settings.AutoPrepare && !_settings.Prepared)
                {
                    bool ok = await RunPrepareAsync();
                    if (!ok)
                    {
                        MessageBoxResult r = MessageBox.Show(this,
                            "La preparación de shaders no terminó. El juego puede arrancar igual y compilar sobre la marcha, pero el primer arranque será más lento.\n\n¿Iniciar de todos modos?",
                            "Preparación incompleta", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                        if (r != MessageBoxResult.Yes) return;
                    }
                }
                LaunchGame();
            }
            catch (Exception ex)
            {
                Log.Error("Preparar y jugar: " + ex);
                FinishOverlay("No se pudo preparar", ex.Message, false);
            }
            finally
            {
                _busy = false;
                UpdateUi();
            }
        }

        bool CacheSharesPageFile()
        {
            try
            {
                string page = Path.GetPathRoot(_sys.PageFileDrive);
                string cache = Path.GetPathRoot(Path.GetFullPath(_settings.EffectiveCacheDir));
                return !string.IsNullOrEmpty(page) && !string.IsNullOrEmpty(cache) &&
                    string.Equals(page, cache, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        double EffectiveReachGb()
        {
            if (_sys == null) return 0;
            return _sys.CommitReachWith(CacheSharesPageFile() ? CacheMinFreeGb : 0);
        }

        async Task<bool> EnsureMemoryAsync()
        {
            if (_sys == null) return true;
            double reach = EffectiveReachGb();
            // Foxhound documenta ~48 GB de commit para el juego (27 GB medidos a
            // 1440p). No se exige un page file de 40 GB: Windows lo amplía solo.
            if (reach >= 48.0) return true;
            string where = _sys.PageFileDrive;
            string detail = "Con el espacio libre actual, Windows podría dar unos " +
                reach.ToString("0.#", CultureInfo.InvariantCulture) + " GB comprometibles" +
                (CacheSharesPageFile() ? " (ya descontados " + CacheMinFreeGb.ToString("0", CultureInfo.InvariantCulture) + " GB para la caché)" : "") +
                ".\n\nEl juego compromete unos 48 GB. No hace falta fijar 40 GB: el page file crece solo si hay espacio.\n\n";
            if (_sys.PageFileAutomatic)
            {
                // Ya está gestionado: reconfigurarlo no cambiaría nada y un
                // reinicio extra no aporta. Se avisa y se deja continuar.
                MessageBox.Show(this,
                    detail + "Cierra el navegador y las apps de fondo, y libera espacio en " + where +
                    " o mueve la caché a otro disco si el juego se cierra con 'Failed to allocate'.\n\n" +
                    "Windows amplía el archivo solo cuando lo necesita.",
                    "Memoria", MessageBoxButton.OK, MessageBoxImage.Warning);
                return true;
            }
            MessageBoxResult r = MessageBox.Show(this,
                detail + "Sin un page file que pueda crecer, puede cerrarse con 'Failed to allocate'.\n\n" +
                "¿Dejar que Windows gestione el page file? Sin tamaño fijo: el archivo crece solo si el juego lo necesita. " +
                "Se pedirá permiso de administrador y hará falta reiniciar Windows.",
                "Memoria", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return true;
            bool configured = await ConfigureManagedPageFileAsync();
            return !configured;
        }

        async Task<bool> EnsureProfileAsync()
        {
            if (_demo || _game == null || !_game.Valid || !File.Exists(Paths.VictoryExe)) return true;
            // Antes de la sonda del perfil: victory.exe no arranca sin el runtime
            // de Visual C++, y Windows no lo trae de serie.
            try { Components.EnsureVcRuntime(_game); }
            catch (Exception ex)
            {
                Log.Error("Runtime VC++: " + ex);
                MessageBox.Show(this, ex.Message, "Falta Visual C++ 2015-2022 x64",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            string stamp = Components.ProfileCheckStamp(_settings, _game);
            if (_profileCheck != null && _profileStamp == stamp) return true;
            Components.ProfileCheck c = await Task.Run(delegate
            {
                return Components.CheckProfile(_settings, _game, _sys);
            });
            _profileCheck = c;
            _profileStamp = stamp;

            if (c.Avx512Missing)
            {
                MessageBox.Show(this,
                    "victory.exe no puede ejecutarse en esta CPU: usa instrucciones AVX-512 y el procesador las ha rechazado (0xC000001D).\n\n" +
                    "Activa AVX-512 en la BIOS (o quita cualquier límite de la máquina virtual). Sin eso el juego no arranca.",
                    "CPU incompatible", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            if (c.Crashed || c.State == "error")
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "No se pudo comprobar el perfil del juego:\n\n" + (c.Why.Length > 0 ? c.Why : c.Line) + "\n\n" +
                    "Si continúas, victory.exe puede arrancar sin los parches de 1440p, DLSS o 30 fps.\n\n¿Continuar de todos modos?",
                    "Perfil del juego", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                return r == MessageBoxResult.Yes;
            }
            if (c.State == "refused" || c.State == "not-loaded")
            {
                MessageBox.Show(this,
                    c.State == "refused"
                        ? "El perfil del juego fue rechazado:\n\n" + c.Why + "\n\nReinstala el perfil con Perfil → Elegir otros archivos."
                        : "No se encontró un perfil válido para el juego. Reinstala los componentes o carga el perfil 0.8.3.5 con Perfil → Elegir otros archivos.",
                    "Perfil del juego", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            bool needsFallback = c.ExeDiffers &&
                (_settings.Resolution == "1440" || _settings.Dlss != "off" || _settings.Fps != "title");
            List<string> issues = new List<string>();
            if (needsFallback)
                issues.Add("El perfil es de otra copia del .exe: sus parches de 1440p, DLSS y límite de FPS no se aplican.");
            if (_settings.Resolution == "1440" && !(c.Has("native_output") && c.Has("scene_scale")))
            {
                needsFallback = true;
                issues.Add("El perfil no tiene el parche de salida nativa 1440p.");
            }
            if (_settings.Dlss != "off" && !(c.Has("upscaler_path") && c.Has("scene_scale")))
            {
                needsFallback = true;
                issues.Add("El perfil no tiene el parche de DLSS.");
            }
            if (_settings.Fps != "title" && !c.Has("frame_rate"))
            {
                needsFallback = true;
                issues.Add("El perfil no tiene el parche de límite de FPS.");
            }
            if (needsFallback)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "El perfil no puede aplicar todo el preset actual:\n\n- " + string.Join("\n- ", issues.ToArray()) + "\n\n" +
                    "¿Usar Series S 1080p? Es el modo de reserva: usa los arreglos de shaders y evita los parches que no existen.\n\n" +
                    "Sí = Series S 1080p · No = continuar con el preset actual · Cancelar = no iniciar",
                    "Perfil del juego", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Cancel || r == MessageBoxResult.None) return false;
                if (r == MessageBoxResult.Yes)
                {
                    _settings.Preset = "s";
                    _settings.Resolution = "1080";
                    _settings.Dlss = "off";
                    _settings.Fps = "title";
                    _settings.Save();
                    LoadSettingsUi();
                    UpdateUi();
                    WriteConfigSafe();
                    _profileStamp = Components.ProfileCheckStamp(_settings, _game);
                    Toast("Preset cambiado a Series S 1080p", true);
                }
            }
            if (!c.TablesUsable)
            {
                MessageBox.Show(this,
                    "El perfil no tiene todas sus tablas (" + c.Tables + ").\n\n" +
                    "La preparación puede fallar o las texturas BCPack verse grises. Reinstala el perfil 0.8.3.5 desde Perfil → Elegir otros archivos.",
                    "Tablas del perfil", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else if (c.Bcpack != "ok")
            {
                MessageBox.Show(this,
                    "No se encontró bcpack-tables.bin junto al perfil. Las texturas BCPack pueden verse grises.\n\n" +
                    "Reinstala el perfil con Perfil → Elegir otros archivos.",
                    "BCPack", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return true;
        }

        bool EnsureCache()
        {
            while (true)
            {
                string dir = _settings.EffectiveCacheDir;
                double free = Disk.FreeGb(dir);
                if (free >= CacheMinFreeGb) return true;
                // Una carpeta de red existente no da espacio por DriveInfo: no se bloquea.
                if (free < 0 && Directory.Exists(dir)) return true;
                string state = free < 0
                    ? "La carpeta no existe o el disco no está disponible."
                    : "Solo quedan " + free.ToString("0.#", CultureInfo.InvariantCulture) + " GB libres.";
                MessageBoxResult r = MessageBox.Show(this,
                    "La caché de shaders y de memoria temporal está en:\n" + dir + "\n\n" + state + "\n\n" +
                    "La caché de shaders puede ocupar ~10 GB, el archivo de memoria temporal reserva 6,1 GiB " +
                    "enteros al arrancar y la preparación necesita varios GB más. Si el disco se llena, el " +
                    "archivo físico no se puede crear y el juego puede fallar al reservar memoria.\n\n" +
                    "¿Elegir otra carpeta con más espacio? (No = continuar así)",
                    "Espacio para la caché", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Cancel || r == MessageBoxResult.None) return false;
                if (r != MessageBoxResult.Yes) return true;
                string before = dir;
                ChangeCache();
                if (string.Equals(_settings.EffectiveCacheDir, before, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }

        async Task<bool> EnsureComponentsAsync()
        {
            if (!FoxReady || !StreamReady || !ProfileReady)
            {
                if (Payload.Available)
                {
                    if (!(await ExtractPayloadAsync())) return false;
                }
            }
            if (!FoxReady)
            {
                if (!(await DownloadFoxhoundAsync())) return false;
            }
            if (!StreamReady)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "NVIDIA Streamline no está instalado. Ocupa 276 MB y es necesario para DLSS.\n\n¿Descargarlo ahora?",
                    "NVIDIA Streamline", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r == MessageBoxResult.Yes)
                {
                    if (!(await DownloadStreamlineAsync())) return false;
                }
                else
                {
                    _settings.Dlss = "off";
                    _settings.Save();
                }
            }
            if (!ProfileReady)
            {
                Navigate("profile");
                Toast("Añade profile.toml y bcpack-tables.bin para continuar.", false);
                return false;
            }
            if (_sys != null && _sys.IsWin10 && !D3D12Ready)
            {
                MessageBoxResult r = MessageBox.Show(this,
                    "Windows 10 necesita el D3D12 Agility SDK para ejecutar los shaders de esta build.\n\n¿Descargarlo ahora (unos 5 MB)?",
                    "Direct3D 12", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (r == MessageBoxResult.Yes)
                {
                    if (!(await InstallD3D12Async())) return false;
                }
            }
            return true;
        }

        async Task<bool> ExtractPayloadAsync()
        {
            if (!Payload.Available) return false;
            ShowOverlay("Instalando componentes", "Extrayendo Foxhound, Streamline y el perfil incluido...", true);
            _cts = new CancellationTokenSource();
            try
            {
                IProgress<PayloadProgress> progress = new Progress<PayloadProgress>(delegate(PayloadProgress p)
                {
                    SetOverlayProgress(p.Percent, FormatBytes(p.Written) + " de " + FormatBytes(p.Total) + "  ·  " + p.Current);
                });
                await Task.Run(delegate { Payload.Extract(progress, _cts.Token); });
                FinishOverlay("Componentes instalados", "Todo listo.", true);
                await Task.Delay(700);
                HideOverlay();
                _game = GameInfo.Inspect(_settings.GameDir);
                // Si la extracción trajo otro perfil, el sello de shaders cambia y
                // la preparación queda pendiente ya en este mismo arranque.
                _settings.Save();
                UpdateUi();
                return true;
            }
            catch (OperationCanceledException)
            {
                HideOverlay();
                return false;
            }
            catch (Exception ex)
            {
                Log.Error("Extraer paquete: " + ex);
                FinishOverlay("No se pudo instalar", ex.Message, false);
                return false;
            }
        }

        async Task<bool> RunPrepareAsync()
        {
            if (!FoxReady || _game == null || !_game.Valid || !ProfileReady)
            {
                Toast("Falta el juego, Foxhound o el perfil.", false);
                return false;
            }
            if (!(await EnsureProfileAsync())) return false;
            // Foxhound --prepare rehace el entorno de victory desde launcher.ini:
            // si no se pudo escribir, prepararía con otra caché o resolución.
            if (!WriteConfigSafe())
            {
                Toast("No se pudo escribir la configuración de Foxhound. Revisa el espacio libre y que otro programa no bloquee launcher.ini.", false);
                return false;
            }
            ShowOverlay("Preparando shaders", "Foxhound está traduciendo unos 26.700 shaders y compilando pipelines. Puede tardar entre 10 y 40 minutos. No cierres el launcher.", false);
            SetOverlayLog("Iniciando Foxhound --prepare...");
            SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);
            _cts = new CancellationTokenSource();
            int lastPercent = -1;
            Action<string> onLine = delegate(string line)
            {
                Log.Info("prepare: " + line);
                Ui(delegate { SetOverlayLog(line); });
                Match m = Regex.Match(line, @"(\d[\d\.,]*)\s*(?:of|/)\s*(\d[\d\.,]*)", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    double a, b;
                    if (double.TryParse(m.Groups[1].Value.Replace(".", "").Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out a) &&
                        double.TryParse(m.Groups[2].Value.Replace(".", "").Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out b) && b > 0)
                    {
                        int pct = (int)Math.Min(100, a * 100 / b);
                        if (pct != lastPercent)
                        {
                            lastPercent = pct;
                            Ui(delegate { SetOverlayProgress(pct, m.Value); });
                        }
                    }
                }
            };
            Dictionary<string, string> env = FoxhoundConfig.PrepareEnvironment(_settings, _game, _sys);
            try
            {
                int code = await Task.Run(delegate
                {
                    return ProcessRunner.Run(Paths.FoxhoundExe, FoxhoundConfig.PrepareArguments(_game), Paths.Foxhound, env, onLine, 0, _cts.Token);
                });
                if (code == 0)
                {
                    _settings.Prepared = true;
                    _settings.PreparedStamp = _settings.ShaderStamp;
                    _settings.Save();
                    FinishOverlay("Shaders preparados", "La caché está lista. El juego arrancará mucho más rápido.", true);
                    await Task.Delay(1200);
                    HideOverlay();
                    UpdateUi();
                    return true;
                }
                if (code == -2)
                {
                    HideOverlay();
                    Toast("Preparación cancelada", false);
                    return false;
                }
                FinishOverlay("Preparación incompleta", "Foxhound terminó con código " + code + ". Revisa el registro o inicia el juego para compilar sobre la marcha.", false);
                return false;
            }
            catch (Exception ex)
            {
                Log.Error("Prepare: " + ex);
                FinishOverlay("Preparación fallida", ex.Message, false);
                return false;
            }
            finally
            {
                SetThreadExecutionState(ES_CONTINUOUS);
            }
        }

        async Task PrepareShadersAsync()
        {
            if (_demo) { Toast("Modo demostración", true); return; }
            if (_busy) return;
            if (GameRunning) { Toast("El juego está abierto. Ciérralo antes de preparar shaders.", false); return; }
            if (_game == null || !_game.Valid) { Navigate("game"); Toast("Elige primero la carpeta del juego.", false); return; }
            if (!FoxReady || !ProfileReady) { await EnsureComponentsAsync(); return; }
            _busy = true;
            UpdateUi();
            try
            {
                if (!(await EnsureProfileAsync())) return;
                WriteConfigSafe();
                if (!(await EnsureMemoryAsync())) return;
                if (!EnsureCache()) return;
                await RunPrepareAsync();
            }
            finally
            {
                _busy = false;
                UpdateUi();
            }
        }

        void LaunchGame()
        {
            if (GameRunning) { Toast("El juego ya está abierto.", false); return; }
            WriteConfigSafe();
            Dictionary<string, string> env = FoxhoundConfig.Environment(_settings, _game, _sys);
            string console = _settings.Resolution == "1080" ? "series-s" : "series-x";
            string args = "run \"" + _game.Exe + "\" --console " + console + " --execute";
            ProcessStartInfo psi = new ProcessStartInfo(Paths.VictoryExe, args);
            psi.WorkingDirectory = Paths.Foxhound;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = new UTF8Encoding(false);
            psi.StandardErrorEncoding = new UTF8Encoding(false);
            // Un VICTORY_* que quede en la sesión no debe colarse en la partida.
            List<string> inherited = new List<string>();
            foreach (string key in psi.EnvironmentVariables.Keys)
                if (key.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase)) inherited.Add(key);
            foreach (string key in inherited) psi.EnvironmentVariables.Remove(key);
            foreach (KeyValuePair<string, string> p in env) psi.EnvironmentVariables[p.Key] = p.Value;
            string logPath = Path.Combine(Paths.Logs, "victory-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            StreamWriter log = null;
            try
            {
                Directory.CreateDirectory(Paths.Logs);
                string[] old = Directory.GetFiles(Paths.Logs, "victory-*.log");
                Array.Sort(old, StringComparer.Ordinal);
                for (int n = 0; n < old.Length - 7; n++) { try { File.Delete(old[n]); } catch { } }
                log = new StreamWriter(logPath, false, new UTF8Encoding(false));
                log.AutoFlush = true;
                log.WriteLine("# " + Paths.VictoryExe + " " + args);
                foreach (KeyValuePair<string, string> p in env.OrderBy(x => x.Key, StringComparer.Ordinal))
                    log.WriteLine("# " + p.Key + "=" + p.Value);
            }
            catch (Exception e) { Log.Warn("Log del juego: " + e.Message); }
            try
            {
                Process p = new Process();
                p.StartInfo = psi;
                StreamWriter writer = log;
                DataReceivedEventHandler onLine = delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data == null || writer == null) return;
                    lock (writer) { try { writer.WriteLine(e.Data); } catch { } }
                };
                p.OutputDataReceived += onLine;
                p.ErrorDataReceived += onLine;
                p.EnableRaisingEvents = true;
                p.Exited += delegate
                {
                    int code = 0;
                    try { code = p.ExitCode; } catch { }
                    if (writer != null) { lock (writer) { try { writer.Dispose(); } catch { } } }
                    if (log != null) { try { log.Dispose(); } catch { } }
                    if (_gameProcess == p) _gameProcess = null;
                    Ui(delegate
                    {
                        if (_closing) return;
                        _playing = false;
                        UpdateUi();
                        if (code == 0)
                        {
                            Toast("El juego se cerró", true);
                            return;
                        }
                        string last = LastError(logPath);
                        string hint = CrashHint(code);
                        if (last.IndexOf("Failed to allocate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            last.IndexOf("out of memory", StringComparison.OrdinalIgnoreCase) >= 0)
                            hint += "\n\nEl runtime no encontró memoria: cierra navegador y overlays, deja el page file en Windows y, si sigue, usa Series S 1080p.";
                        MessageBox.Show(this,
                            "victory.exe terminó con código " + code + " (0x" + code.ToString("X8") + ").\n\n" +
                            hint +
                            (last.Length > 0 ? "\n\nÚltimo error del log:\n" + last : "") +
                            "\n\nLog completo: " + logPath,
                            "El juego se cerró", MessageBoxButton.OK, MessageBoxImage.Error);
                    });
                };
                _gameProcess = p;
                // Antes de Start: si el proceso sale al instante, el evento Exited
                // no debe encontrar _playing en false y dejar la interfaz colgada.
                _playing = true;
                p.Start();
                // Si el proceso muere al instante, Begin* puede lanzar: el evento
                // Exited ya muestra el error real y no debe confundirse con un
                // fallo al iniciar.
                try { p.BeginOutputReadLine(); } catch { }
                try { p.BeginErrorReadLine(); } catch { }
            }
            catch (Exception ex)
            {
                _playing = false;
                _gameProcess = null;
                if (log != null) { try { log.Dispose(); } catch { } }
                Log.Error("Iniciar juego: " + ex);
                // Process.Start falla con un Win32Exception: el número nativo
                // (1455 = sin memoria comprometible) no está en ex.Message y
                // el jugador necesita la misma pista que da el código de salida.
                string hint = StartFailureHint(ex);
                MessageBox.Show(this,
                    "No se pudo iniciar victory.exe.\n\n" + ex.Message +
                    (hint.Length > 0 ? "\n\n" + hint : "") +
                    "\n\nLog: " + logPath,
                    "No se pudo iniciar el juego", MessageBoxButton.OK, MessageBoxImage.Error);
                UpdateUi();
                return;
            }
            Log.Info("Juego iniciado: " + Paths.VictoryExe + " " + args);
            UpdateUi();
            Toast("Juego iniciado. El primer arranque puede tardar varios minutos.", true);
        }

        // Un fallo de Process.Start trae el código nativo de Windows en
        // Win32Exception; se traduce con la misma tabla que el código de salida.
        static string StartFailureHint(Exception ex)
        {
            Win32Exception win32 = ex as Win32Exception;
            if (win32 == null || win32.NativeErrorCode <= 0) return "";
            // 2/3: el archivo no está. En una instalación ya extraída lo más
            // probable es el antivirus; Process.Start no da esa pista.
            if (win32.NativeErrorCode == 2 || win32.NativeErrorCode == 3)
                return "No encuentro victory.exe en " + Paths.Foxhound + ". Si estaba instalado, puede que el antivirus lo haya puesto en cuarentena: añade una exclusión para %LOCALAPPDATA%\\Flamingo64 y pulsa Reinstalar componentes.";
            return CrashHint(win32.NativeErrorCode);
        }

        static string CrashHint(int code)
        {
            if (code == unchecked((int)0xC000001D))
                return "La CPU no ejecuta AVX-512: actívala en la BIOS (o quita el límite de la máquina virtual).";
            if (code == 1455)
                return "Windows se quedó sin memoria comprometible (error 1455): cierra apps, deja el page file en Windows y reinicia antes de reintentar.";
            if (code == unchecked((int)0x8007000E))
                return "El runtime se quedó sin memoria (E_OUTOFMEMORY): cierra apps y, si sigue, usa Series S 1080p.";
            if (code == unchecked((int)0x887A0005))
                return "La GPU se desconectó (device removed): actualiza el driver, cierra overlays y baja el preset.";
            if (code == unchecked((int)0x887A0006))
                return "La GPU dejó de responder (device hung): baja el preset o actualiza el driver.";
            if (code == unchecked((int)0xC0000006))
                return "Error de E/S al paginar: revisa el disco y el page file; no lo pongas en un HDD.";
            if (code == unchecked((int)0xC0000135))
                return "Falta una DLL: instala Visual C++ 2015-2022 x64 o revisa D3D12.";
            if (code == unchecked((int)0xC0000142))
                return "Una DLL no se pudo inicializar: instala Visual C++ 2015-2022 x64 y revisa D3D12.";
            if (code == unchecked((int)0xC000007B))
                return "DLL de 32/64 bits incorrecta: reinstala los componentes y D3D12.";
            if (code == unchecked((int)0xC0000005))
                return "Acceso a memoria inválido: controlador de GPU o perfil incompatible.";
            if (code == unchecked((int)0xC0000409))
                return "El runtime abortó (fail-fast): revisa el último error del log y el perfil.";
            if (code == unchecked((int)0x80070005))
                return "Acceso denegado: revisa el antivirus y los permisos de la carpeta del juego y de la caché.";
            if (code == -1)
                return "El proceso no pudo iniciarse.";
            return "Revisa el log para el último 'Error:'.";
        }

        static string LastError(string path)
        {
            try
            {
                string last = "";
                foreach (string line in File.ReadLines(path))
                {
                    string t = line.Trim();
                    if (t.StartsWith("Error:", StringComparison.OrdinalIgnoreCase) ||
                        t.StartsWith("[Error]", StringComparison.OrdinalIgnoreCase) ||
                        t.StartsWith("panicked", StringComparison.OrdinalIgnoreCase) ||
                        t.StartsWith("ERROR ", StringComparison.Ordinal) ||
                        t.IndexOf(" ERROR ", StringComparison.Ordinal) >= 0 ||
                        t.IndexOf("Failed to allocate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        t.IndexOf("out of memory", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        t.IndexOf("device removed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        t.IndexOf("device hung", StringComparison.OrdinalIgnoreCase) >= 0)
                        last = t;
                }
                return last;
            }
            catch { return ""; }
        }

        async Task AutoFindGameAsync(bool silent)
        {
            if (_demo) return;
            ShowOverlay("Buscando el juego", "Revisando discos y carpetas habituales. Puedes cancelar y elegir la carpeta a mano.", false);
            _cts = new CancellationTokenSource();
            _cts.CancelAfter(45000);
            try
            {
                IProgress<string> progress = new Progress<string>(delegate(string text) { SetOverlayDetail(text); });
                string found = await Task.Run(delegate { return GameInfo.FindGame(progress, _cts.Token); });
                if (!string.IsNullOrEmpty(found))
                {
                    _settings.GameDir = found;
                    _settings.Save();
                    _game = GameInfo.Inspect(found);
                    if (_sys != null) _sys.SetGameDrive(found);
                    FinishOverlay("Juego encontrado", found, true);
                    await Task.Delay(900);
                    HideOverlay();
                    UpdateUi();
                    Log.Info("Juego encontrado en " + found);
                    return;
                }
                HideOverlay();
                if (!silent) Toast("No encontré el juego. Elige la carpeta a mano.", false);
                Navigate("game");
            }
            catch (OperationCanceledException)
            {
                HideOverlay();
                if (!silent) Toast("Búsqueda cancelada", false);
            }
            catch (Exception ex)
            {
                HideOverlay();
                Log.Error("Buscar juego: " + ex);
                if (!silent) Toast("Error al buscar: " + ex.Message, false);
            }
        }

        void ChooseGame()
        {
            if (_demo) { Toast("Modo demostración", true); return; }
            using (WinForms.FolderBrowserDialog dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "Selecciona la carpeta que contiene game_scarlett_master.exe y los .rpf";
                dlg.ShowNewFolderButton = false;
                if (!string.IsNullOrEmpty(_settings.GameDir) && Directory.Exists(_settings.GameDir)) dlg.SelectedPath = _settings.GameDir;
                if (dlg.ShowDialog() != WinForms.DialogResult.OK) return;
                GameInfo info = GameInfo.Inspect(dlg.SelectedPath);
                if (!info.Valid)
                {
                    string why = !info.ExeOk ? "No encontré game_scarlett_master.exe en esa carpeta."
                        : !info.RpfOk ? "Faltan los archivos .rpf del juego en esa carpeta."
                        : !info.SizeOk ? "Los .rpf suman menos de 100 GB: la copia está incompleta."
                        : "Falta MicrosoftGame.Config en esa carpeta.";
                    MessageBox.Show(this, why, "Carpeta del juego", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                _settings.GameDir = info.Dir;
                _settings.Save();
                _game = info;
                if (_sys != null) _sys.SetGameDrive(info.Dir);
                UpdateUi();
                Toast(info.Valid ? "Juego detectado: " + info.Title + " " + info.Version : "Carpeta incompleta: faltan .rpf", info.Valid);
            }
        }

        async Task InstallFoxhoundAsync()
        {
            if (_demo) { Toast("Modo demostración", true); return; }
            if (_busy) return;
            if (GameRunning) { Toast("El juego está abierto. Ciérralo antes de reinstalar componentes.", false); return; }
            _busy = true;
            UpdateUi();
            try
            {
                if (Payload.Available) await ExtractPayloadAsync();
                else await DownloadFoxhoundAsync();
            }
            finally
            {
                _busy = false;
                UpdateUi();
            }
        }

        async Task<bool> DownloadFoxhoundAsync()
        {
            if (Payload.Available) return await ExtractPayloadAsync();
            ShowDownloadPanel("Descargando Foxhound");
            _cts = new CancellationTokenSource();
            string zip = Path.Combine(Paths.Downloads, "foxhound-windows-x64.zip");
            try
            {
                IProgress<DownloadProgress> progress = new Progress<DownloadProgress>(UpdateDownload);
                await Task.Run(delegate { Downloader.Download(Components.FoxhoundUrl, zip, progress, _cts.Token); });
                UpdateDownload(new DownloadProgress { Percent = 100, Received = new FileInfo(zip).Length, Total = new FileInfo(zip).Length });
                string sha = await Task.Run(delegate { return Downloader.Sha256(zip); });
                if (!string.Equals(sha, Components.FoxhoundSha, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("El hash de Foxhound no coincide. Descarga cancelada.");
                await Task.Run(delegate { Components.InstallFoxhoundZip(zip); });
                HideDownloadPanel();
                _game = GameInfo.Inspect(_settings.GameDir);
                UpdateUi();
                Toast("Foxhound instalado", true);
                return true;
            }
            catch (OperationCanceledException)
            {
                HideDownloadPanel();
                Toast("Descarga cancelada", false);
                return false;
            }
            catch (Exception ex)
            {
                HideDownloadPanel();
                Log.Error("Foxhound: " + ex);
                MessageBoxResult r = MessageBox.Show(this, "No se pudo descargar Foxhound:\n" + ex.Message + "\n\n¿Quieres elegir un ZIP descargado a mano?", "Foxhound", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Yes)
                {
                    OpenFileDialog dlg = new OpenFileDialog();
                    dlg.Filter = "Foxhound ZIP|*.zip|Todos|*.*";
                    if (dlg.ShowDialog(this) == true)
                    {
                        try
                        {
                            Components.InstallFoxhoundZip(dlg.FileName);
                            UpdateUi();
                            Toast("Foxhound instalado", true);
                            return true;
                        }
                        catch (Exception e2) { MessageBox.Show(this, e2.Message, "Foxhound", MessageBoxButton.OK, MessageBoxImage.Error); }
                    }
                }
                return false;
            }
        }

        async Task InstallStreamlineAsync()
        {
            if (_demo) { Toast("Modo demostración", true); return; }
            if (_busy) return;
            if (GameRunning) { Toast("El juego está abierto. Ciérralo antes de reinstalar componentes.", false); return; }
            _busy = true;
            UpdateUi();
            try
            {
                if (Payload.Available) await ExtractPayloadAsync();
                else await DownloadStreamlineAsync();
            }
            finally
            {
                _busy = false;
                UpdateUi();
            }
        }

        async Task<bool> DownloadStreamlineAsync()
        {
            if (Payload.Available) return await ExtractPayloadAsync();
            MessageBoxResult ask = MessageBox.Show(this,
                "Streamline ocupa 276 MB y es necesario para DLSS. Se descarga desde NVIDIA y se verifica el hash.\n\n¿Continuar?",
                "NVIDIA Streamline", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes) return false;
            ShowDownloadPanel("Descargando Streamline");
            _cts = new CancellationTokenSource();
            string zip = Path.Combine(Paths.Downloads, "streamline-sdk-v2.14.16.zip");
            try
            {
                IProgress<DownloadProgress> progress = new Progress<DownloadProgress>(UpdateDownload);
                await Task.Run(delegate { Downloader.Download(Components.StreamlineUrl, zip, progress, _cts.Token); });
                UpdateDownload(new DownloadProgress { Percent = 100, Received = new FileInfo(zip).Length, Total = new FileInfo(zip).Length });
                string sha = await Task.Run(delegate { return Downloader.Sha256(zip); });
                if (!string.Equals(sha, Components.StreamlineSha, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("El hash de Streamline no coincide. Descarga cancelada.");
                await Task.Run(delegate { Components.InstallStreamlineZip(zip); });
                HideDownloadPanel();
                UpdateUi();
                Toast("Streamline instalado", true);
                return true;
            }
            catch (OperationCanceledException)
            {
                HideDownloadPanel();
                Toast("Descarga cancelada", false);
                return false;
            }
            catch (Exception ex)
            {
                HideDownloadPanel();
                Log.Error("Streamline: " + ex);
                MessageBoxResult r = MessageBox.Show(this, "No se pudo descargar Streamline:\n" + ex.Message + "\n\n¿Quieres elegir el ZIP descargado a mano?", "Streamline", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Yes) ImportStreamline();
                return false;
            }
        }

        void ImportStreamline()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Streamline ZIP|*.zip|Todos|*.*";
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                Components.InstallStreamlineZip(dlg.FileName);
                UpdateUi();
                Toast("Streamline instalado", true);
            }
            catch (Exception ex)
            {
                Log.Error("Importar Streamline: " + ex);
                MessageBox.Show(this, ex.Message, "Streamline", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        async Task<bool> InstallD3D12Async()
        {
            if (_demo) { Toast("Modo demostración", true); return false; }
            if (GameRunning) { Toast("El juego está abierto. Ciérralo antes de reinstalar componentes.", false); return false; }
            if (!Components.FoxhoundReady) { Toast("Instala Foxhound primero.", false); return false; }
            ShowOverlay("Descargando D3D12", "victory.exe get-d3d12 está trayendo el Agility SDK de Microsoft.", false);
            try
            {
                await Task.Run(delegate { Components.InstallD3D12(_game); });
                FinishOverlay("D3D12 instalado", "El runtime moderno está en " + Paths.D3D12, true);
                await Task.Delay(800);
                HideOverlay();
                UpdateUi();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("D3D12: " + ex);
                FinishOverlay("No se pudo instalar D3D12", ex.Message, false);
                return false;
            }
        }

        async Task<bool> ConfigureManagedPageFileAsync()
        {
            if (_demo) { Toast("Modo demostración", true); return false; }
            if (GameRunning) { Toast("El juego está abierto. Ciérralo antes de cambiar el page file.", false); return false; }
            if (_sys == null) await RefreshAllAsync(false);
            if (_sys == null) return false;
            if (_sys.PageFileAutomatic)
            {
                OpenWindowsMemorySettings();
                Toast("Windows ya gestiona el page file.", true);
                return false;
            }
            string drive = Path.GetPathRoot(Environment.SystemDirectory);
            if (string.IsNullOrEmpty(drive)) drive = _sys.PageFileDrive;
            if (string.IsNullOrEmpty(drive))
            {
                MessageBox.Show(this, "No se encontró la unidad del sistema para el page file.", "Page file", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            MessageBoxResult r = MessageBox.Show(this,
                "Windows puede dar hasta unos " + _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB comprometibles.\n\n" +
                "El launcher puede dejar el page file en manos de Windows: sin tamaño fijo, Windows lo amplía solo cuando el juego lo necesita.\n\n" +
                "¿Usar un page file gestionado por Windows en " + drive + "?\nSe pedirá permiso de administrador y hará falta reiniciar Windows.",
                "Page file gestionado", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) return false;

            string msg = "";
            bool ok = false;
            ShowOverlay("Configurando page file", "Acepta la ventana de administrador para dejar que Windows gestione el page file.", false);
            await Task.Run(delegate { string local; ok = PageFile.ConfigureManaged(drive, out local); msg = local; });
            if (ok)
            {
                FinishOverlay("Page file configurado", msg, true);
                Log.Info(msg);
                MessageBoxResult reboot = MessageBox.Show(this, msg + "\n\n¿Reiniciar Windows ahora?", "Reiniciar", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (reboot == MessageBoxResult.Yes) Process.Start("shutdown", "/r /t 15");
            }
            else FinishOverlay("No se pudo configurar", msg, false);
            return ok;
        }

        async Task<bool> ConfigureSmallPageFileAsync()
        {
            if (_demo) { Toast("Modo demostración", true); return false; }
            if (GameRunning) { Toast("El juego está abierto. Ciérralo antes de cambiar el page file.", false); return false; }
            if (_sys == null) await RefreshAllAsync(false);
            if (_sys == null) return false;
            if (!_settings.MemoryTiled)
            {
                _settings.MemoryTiled = true;
                _settings.Save();
                UpdateUi();
            }
            if (_sys.PageFileSmallOk && _sys.PageFileSmall)
            {
                OpenWindowsMemorySettings();
                Toast("El page file de 4 GB ya está activo.", true);
                return false;
            }
            string drive = PageFile.ChooseDrive(_sys, _game, PageFile.SmallMinFreeBytes);
            if (string.IsNullOrEmpty(drive))
            {
                MessageBox.Show(this, "No hay una unidad con " + (PageFile.SmallMinFreeBytes / 1073741824L) + " GB libres. Libera espacio y vuelve a intentarlo.", "Page file", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            MessageBoxResult r = MessageBox.Show(this,
                "Modo 16 GB + 4 GB (experimental).\n\n" +
                "Windows puede dar hasta unos " + _sys.CommitReachGb.ToString("0.#", CultureInfo.InvariantCulture) + " GB ahora. " +
                "Las páginas físicas en archivo y las ventanas por tiles reducen el commit; el page file fijo de 4 GB mantiene el resto pequeño.\n\n" +
                "Si el juego se cierra con 'Failed to allocate', el launcher puede volver al page file gestionado por Windows (sin tamaño fijo).\n\n" +
                "¿Configurar un page file fijo de 4 GB en " + drive + "?",
                "Page file 4 GB", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return false;

            string msg = "";
            bool ok = false;
            ShowOverlay("Configurando page file", "Acepta la ventana de administrador para reservar 4 GB.", false);
            await Task.Run(delegate { string local; ok = PageFile.Configure(drive, PageFile.SmallSizeMb, out local); msg = local; });
            if (ok)
            {
                FinishOverlay("Page file configurado", msg, true);
                Log.Info(msg);
                MessageBoxResult reboot = MessageBox.Show(this, msg + "\n\n¿Reiniciar Windows ahora?", "Reiniciar", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (reboot == MessageBoxResult.Yes) Process.Start("shutdown", "/r /t 15");
            }
            else FinishOverlay("No se pudo configurar", msg, false);
            return ok;
        }

        void OpenWindowsMemorySettings()
        {
            try { Process.Start("SystemPropertiesAdvanced.exe"); }
            catch (Exception e) { Log.Warn("Abrir memoria: " + e.Message); }
        }

        async Task TestGpuAsync()
        {
            if (_demo) { Toast("Modo demostración", true); return; }
            if (GameRunning) { Toast("El juego está abierto. Ciérralo antes de probar la GPU.", false); return; }
            if (!Components.FoxhoundReady) { Toast("Instala Foxhound primero.", false); return; }
            ShowOverlay("Probando GPU", "Creando el dispositivo D3D12 y comprobando DLSS...", false);
            StringBuilder output = new StringBuilder();
            Dictionary<string, string> env = new Dictionary<string, string>();
            if (File.Exists(Paths.Interposer)) env["VICTORY_STREAMLINE_DIR"] = Paths.StreamlineX64;
            try
            {
                int code = await Task.Run(delegate
                {
                    return ProcessRunner.Run(Paths.VictoryExe, "upscaler-check", Paths.Foxhound, env, delegate(string line) { output.AppendLine(line); }, 120000);
                });
                string text = output.ToString();
                Log.Info("upscaler-check: " + text.Trim());
                string lower = text.ToLowerInvariant();
                string result;
                Brush color;
                if (lower.Contains("shader model 6.6") || (lower.Contains("dlss") && !lower.Contains("not available") && !lower.Contains("unsupported")))
                {
                    result = "DLSS disponible. La GPU expone Shader Model 6.6 y el runtime puede crear el dispositivo.";
                    color = _teal;
                }
                else if (lower.Contains("0x65") || lower.Contains("shader model 6.5") || lower.Contains("highest shader model"))
                {
                    result = "La GPU no llega a Shader Model 6.6. Foxhound no puede ejecutar los shaders traducidos en este equipo.";
                    color = _red;
                }
                else
                {
                    string last = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
                    result = "Código " + code + (string.IsNullOrEmpty(last) ? "" : " · " + last.Trim());
                    color = code == 0 ? _teal : _amber;
                }
                T("SysTestResult").Text = result;
                T("SysTestResult").Foreground = color;
                FinishOverlay(code == 0 ? "Prueba completada" : "Prueba con avisos", result, code == 0);
            }
            catch (Exception ex)
            {
                Log.Error("Probar GPU: " + ex);
                FinishOverlay("Prueba fallida", ex.Message, false);
            }
        }

        void BrowseProfile()
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Selecciona profile.toml, bcpack-tables.bin y pipelines.bin (opcional)";
            dlg.Filter = "Perfil de Foxhound|profile.toml;bcpack-tables.bin;pipelines.bin|Todos|*.*";
            dlg.Multiselect = true;
            if (dlg.ShowDialog(this) != true) return;
            InstallProfileFrom(dlg.FileNames);
        }

        void ProfileDrop_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            Bdr("ProfileDrop").BorderBrush = _accent;
        }

        void ProfileDrop_Drop(object sender, DragEventArgs e)
        {
            Bdr("ProfileDrop").BorderBrush = _border;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            InstallProfileFrom(paths);
        }

        void InstallProfileFrom(IEnumerable<string> paths)
        {
            if (GameRunning) { Toast("El juego está abierto. Ciérralo antes de cambiar el perfil.", false); return; }
            try
            {
                List<string> files = new List<string>();
                foreach (string p in paths)
                {
                    if (Directory.Exists(p))
                    {
                        string a = Path.Combine(p, "profile.toml");
                        string b = Path.Combine(p, "bcpack-tables.bin");
                        string c = Path.Combine(p, "pipelines.bin");
                        if (File.Exists(a)) files.Add(a);
                        if (File.Exists(b)) files.Add(b);
                        if (File.Exists(c)) files.Add(c);
                    }
                    else if (File.Exists(p)) files.Add(p);
                }
                string toml = files.FirstOrDefault(f => Path.GetFileName(f).Equals("profile.toml", StringComparison.OrdinalIgnoreCase));
                string tables = files.FirstOrDefault(f => Path.GetFileName(f).Equals("bcpack-tables.bin", StringComparison.OrdinalIgnoreCase));
                string pipes = files.FirstOrDefault(f => Path.GetFileName(f).Equals("pipelines.bin", StringComparison.OrdinalIgnoreCase));
                if (toml == null && files.Count == 1)
                {
                    string sibling = Path.Combine(Path.GetDirectoryName(files[0]), "profile.toml");
                    if (File.Exists(sibling)) toml = sibling;
                }
                if (tables == null && files.Count == 1)
                {
                    string sibling = Path.Combine(Path.GetDirectoryName(files[0]), "bcpack-tables.bin");
                    if (File.Exists(sibling)) tables = sibling;
                }
                if (pipes == null && toml != null)
                {
                    string sibling = Path.Combine(Path.GetDirectoryName(toml), "pipelines.bin");
                    if (File.Exists(sibling)) pipes = sibling;
                }
                if (toml == null || tables == null)
                {
                    MessageBox.Show(this, "Selecciona al menos dos archivos: profile.toml y bcpack-tables.bin.\n\nSi el perfil incluye pipelines.bin, añádelo también. Si vienen dentro de un RAR o ZIP, extráelos primero.", "Perfil", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                string hash = Components.ValidateProfile(toml);
                Components.ValidateTables(tables);
                Components.InstallProfile(toml, tables, pipes);
                _settings.LastProfileHash = hash;
                _settings.Save();
                UpdateUi();
                Toast("Perfil instalado · " + hash.Substring(0, 12) + "…", true);
            }
            catch (Exception ex)
            {
                Log.Error("Instalar perfil: " + ex);
                MessageBox.Show(this, ex.Message, "Perfil", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        void SearchProfile()
        {
            try
            {
                List<string> roots = new List<string>();
                string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                roots.Add(Path.Combine(user, "Downloads"));
                roots.Add(Path.Combine(user, "Desktop"));
                roots.Add(Path.Combine(user, "Documents"));
                roots.Add(Paths.Home);
                roots.Add(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
                string toml = null, tables = null;
                foreach (string root in roots)
                {
                    if (!Directory.Exists(root)) continue;
                    if (toml == null) toml = FindByName(root, "profile.toml", 2);
                    if (tables == null) tables = FindByName(root, "bcpack-tables.bin", 2);
                    if (toml != null && tables != null) break;
                }
                if (toml != null && tables != null)
                {
                    InstallProfileFrom(new string[] { toml, tables });
                }
                else Toast("No encontré profile.toml y bcpack-tables.bin. Usa «Elegir archivos».", false);
            }
            catch (Exception ex)
            {
                Log.Error("Buscar perfil: " + ex);
                Toast("Error al buscar el perfil: " + ex.Message, false);
            }
        }

        string FindByName(string root, string name, int depth)
        {
            Queue<KeyValuePair<string, int>> queue = new Queue<KeyValuePair<string, int>>();
            queue.Enqueue(new KeyValuePair<string, int>(root, 0));
            int visited = 0;
            while (queue.Count > 0 && visited < 5000)
            {
                KeyValuePair<string, int> item = queue.Dequeue();
                visited++;
                try
                {
                    string f = Path.Combine(item.Key, name);
                    if (File.Exists(f)) return f;
                    if (item.Value >= depth) continue;
                    foreach (string sub in Directory.EnumerateDirectories(item.Key))
                        queue.Enqueue(new KeyValuePair<string, int>(sub, item.Value + 1));
                }
                catch { }
            }
            return null;
        }

        void ChangeCache()
        {
            using (WinForms.FolderBrowserDialog dlg = new WinForms.FolderBrowserDialog())
            {
                dlg.Description = "Carpeta para la caché de shaders y pipelines (varios GB)";
                dlg.ShowNewFolderButton = true;
                dlg.SelectedPath = _settings.EffectiveCacheDir;
                if (dlg.ShowDialog() != WinForms.DialogResult.OK) return;
                string before = _settings.EffectiveCacheDir;
                _settings.CacheDir = dlg.SelectedPath;
                bool changed = !string.Equals(before, _settings.EffectiveCacheDir, StringComparison.OrdinalIgnoreCase);
                if (changed)
                {
                    // La caché nueva está vacía: sin esto, "shaders preparados"
                    // seguiría marcado y el juego compilaría sobre la marcha.
                    _settings.Prepared = false;
                    _settings.PreparedStamp = "";
                }
                _settings.Save();
                try { Directory.CreateDirectory(_settings.EffectiveCacheDir); } catch { }
                UpdateUi();
                WriteConfigSafe();
                if (changed) Toast("Caché movida. Se generará de nuevo en el próximo arranque.", true);
            }
        }

        void CopyDiagnostics()
        {
            try
            {
                string report = Diagnostics.Build(_sys, _game, _settings);
                Clipboard.SetText(report);
                Toast("Diagnóstico copiado al portapapeles", true);
            }
            catch (Exception ex)
            {
                Log.Error("Copiar diagnóstico: " + ex);
                Toast("No se pudo copiar el diagnóstico", false);
            }
        }

        void ExportReport()
        {
            ExportReportTo(null);
        }

        void ExportReportTo(string folder)
        {
            string temp = null;
            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string target = folder;
                if (string.IsNullOrEmpty(target) || !Directory.Exists(target))
                {
                    target = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    if (string.IsNullOrEmpty(target) || !Directory.Exists(target)) target = Paths.Home;
                }
                string zip = Path.Combine(target, "Flamingo64-informe-" + stamp + ".zip");
                temp = Path.Combine(Path.GetTempPath(), "flamingo64-report-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);

                File.WriteAllText(Path.Combine(temp, "diagnostico.txt"),
                    Diagnostics.Build(_sys, _game, _settings), new UTF8Encoding(false));
                if (File.Exists(Paths.SettingsFile))
                    File.Copy(Paths.SettingsFile, Path.Combine(temp, "settings.ini"), true);
                if (File.Exists(Log.FilePath))
                    File.Copy(Log.FilePath, Path.Combine(temp, "launcher.log"), true);

                string fhDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "foxhound");
                string ini = Path.Combine(fhDir, "launcher.ini");
                if (File.Exists(ini)) File.Copy(ini, Path.Combine(temp, "launcher.ini"), true);
                string fhLogs = Path.Combine(fhDir, "logs");
                if (Directory.Exists(fhLogs))
                {
                    string dir = Path.Combine(temp, "foxhound");
                    Directory.CreateDirectory(dir);
                    foreach (string file in Directory.GetFiles(fhLogs, "*.log")
                        .OrderByDescending(File.GetLastWriteTimeUtc).Take(3))
                        File.Copy(file, Path.Combine(dir, Path.GetFileName(file)), true);
                }

                if (File.Exists(zip)) File.Delete(zip);
                ZipFile.CreateFromDirectory(temp, zip, CompressionLevel.Optimal, false);
                Directory.Delete(temp, true);
                temp = null;
                Log.Info("Informe guardado: " + zip);
                Process.Start("explorer.exe", "/select,\"" + zip + "\"");
                Toast("Informe guardado en el escritorio", true);
            }
            catch (Exception ex)
            {
                Log.Error("Guardar informe: " + ex);
                Toast("No se pudo guardar el informe", false);
            }
            finally
            {
                try { if (temp != null && Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            }
        }

        void ClearLogView()
        {
            Rich("LogBox").Document.Blocks.Clear();
            AppendLog("info", "Vista limpiada. El archivo de registro se conserva.");
        }

        void OpenFolder(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return;
                if (!Directory.Exists(path)) Directory.CreateDirectory(path);
                Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception e) { Log.Warn("Abrir carpeta: " + e.Message); }
        }

        void OpenUrl(string url)
        {
            try { Process.Start(url); }
            catch (Exception e) { Log.Warn("Abrir URL: " + e.Message); }
        }

        void CancelCurrent()
        {
            try
            {
                if (_cts != null) _cts.Cancel();
                Btn("OverlayCancel").IsEnabled = false;
                SetOverlayDetail("Cancelando...");
            }
            catch { }
        }

        void ShowDownloadPanel(string title)
        {
            Bdr("DownloadPanel").Visibility = Visibility.Visible;
            T("DownloadTitle").Text = title;
            T("DownloadDetail").Text = "Conectando...";
            T("DownloadPercent").Text = "0%";
            Prog("DownloadProgress").Value = 0;
            T("DownloadSpeed").Text = "—";
            Btn("DownloadCancel").IsEnabled = true;
        }

        void UpdateDownload(DownloadProgress p)
        {
            Ui(delegate
            {
                T("DownloadDetail").Text = FormatBytes(p.Received) + " de " + FormatBytes(p.Total) + (p.Eta.TotalSeconds > 0 ? "  ·  quedan " + FormatEta(p.Eta) : "");
                T("DownloadPercent").Text = p.Percent >= 0 ? p.Percent + "%" : "—";
                Prog("DownloadProgress").Value = Math.Max(0, p.Percent);
                T("DownloadSpeed").Text = FormatSpeed(p.BytesPerSecond);
            });
        }

        void HideDownloadPanel()
        {
            Bdr("DownloadPanel").Visibility = Visibility.Collapsed;
        }

        void ShowOverlay(string title, string detail, bool determinate)
        {
            Grd("Overlay").Visibility = Visibility.Visible;
            T("OverlayTitle").Text = title;
            T("OverlayDetail").Text = detail;
            T("OverlayGlyph").Visibility = Visibility.Collapsed;
            ((System.Windows.Shapes.Ellipse)_root.FindName("OverlaySpinner")).Visibility = Visibility.Visible;
            ((System.Windows.Shapes.Ellipse)_root.FindName("OverlaySpinnerArc")).Visibility = Visibility.Visible;
            Prog("OverlayProgress").Visibility = determinate ? Visibility.Visible : Visibility.Collapsed;
            Prog("OverlayProgress").Value = 0;
            T("OverlayProgressText").Visibility = determinate ? Visibility.Visible : Visibility.Collapsed;
            T("OverlayProgressText").Text = "";
            T("OverlayLog").Visibility = Visibility.Collapsed;
            T("OverlayLog").Text = "";
            Btn("OverlayCancel").Visibility = Visibility.Visible;
            Btn("OverlayCancel").IsEnabled = true;
            Btn("OverlayClose").Visibility = Visibility.Collapsed;
            StartSpin();
        }

        void SetOverlayProgress(int percent, string text)
        {
            Prog("OverlayProgress").Visibility = Visibility.Visible;
            Prog("OverlayProgress").Value = Math.Max(0, Math.Min(100, percent));
            T("OverlayProgressText").Visibility = Visibility.Visible;
            T("OverlayProgressText").Text = text;
        }

        void SetOverlayDetail(string text) { T("OverlayDetail").Text = text; }

        void SetOverlayLog(string text)
        {
            T("OverlayLog").Visibility = Visibility.Visible;
            string t = text ?? "";
            if (t.Length > 120) t = t.Substring(0, 117) + "...";
            T("OverlayLog").Text = t;
        }

        void FinishOverlay(string title, string detail, bool success)
        {
            StopSpin();
            T("OverlayTitle").Text = title;
            T("OverlayDetail").Text = detail;
            ((System.Windows.Shapes.Ellipse)_root.FindName("OverlaySpinner")).Visibility = Visibility.Collapsed;
            ((System.Windows.Shapes.Ellipse)_root.FindName("OverlaySpinnerArc")).Visibility = Visibility.Collapsed;
            T("OverlayGlyph").Visibility = Visibility.Visible;
            T("OverlayGlyph").Text = success ? "\uE73E" : "\uE7BA";
            T("OverlayGlyph").Foreground = success ? _teal : _amber;
            Prog("OverlayProgress").Visibility = Visibility.Collapsed;
            T("OverlayProgressText").Visibility = Visibility.Collapsed;
            T("OverlayLog").Visibility = Visibility.Collapsed;
            Btn("OverlayCancel").Visibility = Visibility.Collapsed;
            Btn("OverlayClose").Visibility = Visibility.Visible;
        }

        void HideOverlay()
        {
            StopSpin();
            Grd("Overlay").Visibility = Visibility.Collapsed;
        }

        void StartSpin()
        {
            if (_spin == null) return;
            DoubleAnimation a = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1));
            a.RepeatBehavior = RepeatBehavior.Forever;
            _spin.BeginAnimation(RotateTransform.AngleProperty, a);
        }

        void StopSpin()
        {
            if (_spin != null) _spin.BeginAnimation(RotateTransform.AngleProperty, null);
        }

        void Toast(string text, bool ok)
        {
            T("ToastText").Text = text;
            T("ToastIcon").Text = ok ? "\uE73E" : "\uE7BA";
            T("ToastIcon").Foreground = ok ? _teal : _amber;
            Bdr("Toast").Visibility = Visibility.Visible;
            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160));
            Bdr("Toast").BeginAnimation(OpacityProperty, fade);
            _toastTimer.Stop();
            _toastTimer.Interval = TimeSpan.FromSeconds(3.8);
            _toastTimer.Start();
        }

        void ToastTimer_Tick(object sender, EventArgs e)
        {
            _toastTimer.Stop();
            DoubleAnimation fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260));
            fade.Completed += delegate { Bdr("Toast").Visibility = Visibility.Collapsed; };
            Bdr("Toast").BeginAnimation(OpacityProperty, fade);
        }

        void OnLogAdded(string level, string text)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<string, string>(OnLogAdded), level, text);
                return;
            }
            AppendLog(level, text);
        }

        void AppendLog(string level, string text)
        {
            RichTextBox box = Rich("LogBox");
            if (box == null) return;
            Paragraph p = new Paragraph();
            p.Margin = new Thickness(0, 0, 0, 1);
            Run run = new Run(text);
            run.Foreground = level == "error" ? _red : level == "warn" ? _amber : level == "ok" ? _teal : _muted;
            p.Inlines.Add(run);
            box.Document.Blocks.Add(p);
            if (box.Document.Blocks.Count > 2200)
            {
                Block first = box.Document.Blocks.FirstBlock;
                if (first != null) box.Document.Blocks.Remove(first);
            }
            if (_page == "log") ScrollLogToEnd();
        }

        void ScrollLogToEnd()
        {
            RichTextBox box = Rich("LogBox");
            if (box != null) box.ScrollToEnd();
        }

        void Ui(Action action)
        {
            if (Dispatcher.CheckAccess()) action();
            else Dispatcher.BeginInvoke(action);
        }

        static string FormatBytes(long bytes)
        {
            if (bytes >= 1073741824L) return (bytes / 1073741824.0).ToString("0.00", CultureInfo.CurrentCulture) + " GB";
            if (bytes >= 1048576L) return (bytes / 1048576.0).ToString("0.0", CultureInfo.CurrentCulture) + " MB";
            if (bytes >= 1024L) return (bytes / 1024.0).ToString("0", CultureInfo.CurrentCulture) + " KB";
            return bytes + " B";
        }

        static string FormatSpeed(double bytes)
        {
            if (bytes >= 1048576.0) return (bytes / 1048576.0).ToString("0.0", CultureInfo.CurrentCulture) + " MB/s";
            if (bytes >= 1024.0) return (bytes / 1024.0).ToString("0", CultureInfo.CurrentCulture) + " KB/s";
            return bytes.ToString("0", CultureInfo.CurrentCulture) + " B/s";
        }

        static string FormatEta(TimeSpan eta)
        {
            if (eta.TotalMinutes >= 1) return ((int)eta.TotalMinutes) + " min " + eta.Seconds + " s";
            return Math.Max(0, eta.Seconds) + " s";
        }

        void ApplyDemo()
        {
            _demo = true;
            _sys = new SysInfo();
            _sys.WindowsName = "Windows 11 Pro";
            _sys.WindowsSub = "Build 26100.2314 · 24H2 · 64 bits";
            _sys.IsWin11 = true;
            _sys.CpuName = "AMD Ryzen 7 9800X3D 8-Core Processor";
            _sys.Cores = 8;
            _sys.Threads = 16;
            _sys.GpuName = "NVIDIA GeForce RTX 5070";
            _sys.GpuVramGb = 12;
            _sys.GpuDriver = "572.16";
            _sys.Nvidia = true;
            _sys.Rtx50 = true;
            _sys.RamGb = 15.8;
            _sys.CommitGb = 20.0;
            _sys.CommitReachGb = 64.0;
            _sys.PageFileGb = 4.0;
            _sys.PageFileAutomatic = true;
            _sys.PageFileText = "4 GB · gestionado por Windows";
            _sys.PageFileFreeGb = 88;
            _sys.PageFileDriveGb = 476;
            _sys.PageFileOnSsd = true;
            _sys.GameDrive = "D:";
            _sys.GameFreeGb = 312;
            _sys.HomeDrive = "C:";
            _sys.HomeFreeGb = 88;
            _game = new GameInfo();
            _game.Dir = "D:\\Juegos\\GTAVI\\Juego";
            _game.Exe = Path.Combine(_game.Dir, "game_scarlett_master.exe");
            _game.ExeOk = true;
            _game.ConfigOk = true;
            _game.RpfOk = true;
            _game.SizeOk = true;
            _game.RpfCount = 12;
            _game.TotalBytes = 130541188608L;
            _game.Title = "Grand Theft Auto VI";
            _game.TitleId = "7952987A";
            _game.Version = "1.0.2.1";
            _game.DeviceFamily = "Scarlett";
            _settings = new LauncherSettings();
            _settings.GameDir = _game.Dir;
            _settings.Preset = "c";
            _settings.Resolution = "1440";
            _settings.Dlss = "off";
            _settings.Fps = "title";
            _settings.PcMemory = "save";
            _settings.MemoryTiled = true;
            _settings.AutoPrepare = true;
            _demoFox = true;
            _demoStream = true;
            _demoProfile = true;
            LoadSettingsUi();
            UpdateUi();
            Navigate("home");
        }

        public void SaveScreenshot(string path, string page)
        {
            _screenshot = true;
            if (_demo && _sys == null) ApplyDemo();
            if (!string.IsNullOrEmpty(page)) Navigate(page);
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Width = 1200;
            Height = 800;
            Show();
            UpdateLayout();
            int w = (int)Math.Max(1, ActualWidth);
            int h = (int)Math.Max(1, ActualHeight);
            RenderTargetBitmap bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(_root);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (FileStream fs = File.Create(path)) enc.Save(fs);
            Close();
        }
    }
}


