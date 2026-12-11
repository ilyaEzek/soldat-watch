using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SoldatWatch.Modules;
using SoldatWatch.Services;

namespace SoldatWatch;

public partial class MainWindow : Window, IOverlayWindow
{
    public static MainWindow? Instance { get; private set; }

    private readonly ConfigStore _config = ConfigStore.Instance;
    private readonly ServerWatchMonitor _serverWatch;
    private readonly HotkeyService? _hotkey;
    private readonly Dictionary<string, BitmapImage> _backdropCache = new();
    private Modules.SoldatModule? _module;
    private bool _allowExit;
    private int _hideSeq;
    private IntPtr _hwnd;
    private bool _topmostSuspended;

    public MainWindow()
    {
        InitializeComponent();
        Instance = this;

        _topmostTimer.Tick += (_, _) => ReassertTopmost();
        _topmostTimer.Start();

        if (_config.WindowLeft is double left && _config.WindowTop is double top)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }
        else
        {
            var work = SystemParameters.WorkArea;
            Left = Math.Max(work.Left, work.Right - Width - 20);
            Top = Math.Max(work.Top, work.Bottom - Height - 60);
        }
        ClampToScreen();

        _serverWatch = new ServerWatchMonitor();
        _serverWatch.PlayersIncreased += OnSoldatPlayersAppeared;

        try
        {
            _hotkey = new HotkeyService();
            _hotkey.ToggleRequested += App.ToggleWindow;
            _hotkey.SpaceToggleRequested += App.ToggleWindow;
            _hotkey.SoldatToggleRequested += ShowOverlay;
        }
        catch
        {
            // без хука останется управление через трей
            _hotkey = null;
        }

        ThemeService.ThemeChanged += OnThemeChanged;
        ApplyBackdrop();

        // модуль один — Soldat-монитор
        _module = new SoldatModule(_serverWatch);
        ModuleHost.Content = _module;
        ModuleTitleText.Text = L.T("soldat_header");
        HideOverlayButton.ToolTip = L.T("hide_tooltip");
    }

    private readonly DispatcherTimer _topmostTimer = CreateTopmostTimer();
    private static DispatcherTimer CreateTopmostTimer()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1),
        };
        return timer;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;

        // убираем окно из Alt+Tab, оставляя возможность получать фокус
        var exStyle = Native.GetWindowLong(_hwnd, Native.GwlExStyle);
        Native.SetWindowLong(_hwnd, Native.GwlExStyle, exStyle | Native.WsExToolWindow);

        // сначала фактический размер окна, потом клэмп под него и только затем регион —
        // иначе скругление считалось от стартовых 380×380 и обрезало окно при размере L
        ApplyWindowSize();
        ClampToScreen();
        ApplyWindowRegion();
    }

    /// <summary>Скругление углов окна регионом.</summary>
    private void ApplyWindowRegion()
    {
        try
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var w = (int)Math.Ceiling(Width * dpi.DpiScaleX) + 1;
            var h = (int)Math.Ceiling(Height * dpi.DpiScaleY) + 1;
            var r = (int)(AppConstants.WindowRadius * dpi.DpiScaleX);
            var rgn = Native.CreateRoundRectRgn(0, 0, w, h, r, r);
            Native.SetWindowRgn(_hwnd, rgn, true);
        }
        catch
        {
            // без региона окно просто с прямыми углами
        }
    }

    /// <summary>Раз в секунду напоминание системе: окно должно быть поверх всех.</summary>
    private void ReassertTopmost()
    {
        if (_hwnd == IntPtr.Zero || !IsVisible || _topmostSuspended) return;
        Native.SetWindowPos(_hwnd, Native.HwndTopmost, 0, 0, 0, 0,
            Native.SwpNomove | Native.SwpNosize | Native.SwpNoactivate);
    }

    /// <summary>Пока открыто меню трея — окно не должно всплывать поверх него.</summary>
    public void SuspendTopmost()
    {
        _topmostSuspended = true;
        if (_hwnd != IntPtr.Zero && IsVisible)
            Native.SetWindowPos(_hwnd, Native.HwndNoTopmost, 0, 0, 0, 0,
                Native.SwpNomove | Native.SwpNosize | Native.SwpNoactivate);
    }

    public void ResumeTopmost()
    {
        _topmostSuspended = false;
        ReassertTopmost();
    }

    /// <summary>Габариты окна: квадраты 340 / 380 / 440.</summary>
    public static (double Width, double Height) SizeFor(string sizeId) => sizeId switch
    {
        "s" => (340, 340),
        "l" => (440, 440),
        _ => (380, 380),
    };

    /// <summary>Применить сохранённый размер окна.</summary>
    private void ApplyWindowSize()
    {
        var (width, height) = SizeFor(_config.WindowSize);
        Width = width;
        Height = height;
    }

    /// <summary>Смена размера из трея.</summary>
    public void ApplyWindowSizePublic(string sizeId)
    {
        _config.WindowSize = sizeId;
        _config.Save();
        ApplyWindowSize();
        ApplyWindowRegion();
        ClampToScreen();
        SavePosition();
    }

    private void OnThemeChanged(string themeId)
        => Dispatcher.BeginInvoke(ApplyBackdrop);

    /// <summary>Фон окна из пользовательской темы (Themes\<Тема>\Фон.png).</summary>
    private void ApplyBackdrop()
    {
        var path = ThemeService.GetModuleBackdrop("soldat");
        if (path == null || !File.Exists(path))
        {
            BackdropLayer.Visibility = Visibility.Collapsed;
            BackdropImage.Source = null;
            return;
        }

        if (!_backdropCache.TryGetValue(path, out var image))
        {
            try
            {
                image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                // тема может нести огромную картинку — режем до разумного размера окна
                image.DecodePixelWidth = 600;
                image.UriSource = new Uri(path);
                image.EndInit();
                image.Freeze();
                _backdropCache[path] = image;
            }
            catch
            {
                BackdropLayer.Visibility = Visibility.Collapsed;
                return;
            }
        }
        BackdropImage.Source = image;
        BackdropLayer.Visibility = Visibility.Visible;
    }

    private void OnSoldatPlayersAppeared(SoldatSnapshot snapshot, int delta)
    {
        Log.Write($"soldat: появились игроки (+{delta}), всего в пабах {snapshot.PubPlayers}");
        if (_config.ServerWatchSoundEnabled)
            Chime.Play();
        Toasts.Show(L.T("toast_title"), L.F("toast_body", snapshot.PubPlayers, delta));
    }

    #region Показать / скрыть

    public void ToggleVisibility()
    {
        if (IsVisible) HideOverlay();
        else ShowOverlay();
    }

    public void ShowOverlay()
    {
        _hideSeq++;
        Visibility = Visibility.Visible;
        ReassertTopmost();
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new QuadraticEase(),
        };
        RootBorder.BeginAnimation(OpacityProperty, fade);
    }

    public void HideOverlay()
    {
        SavePosition();
        var seq = ++_hideSeq;
        var fade = new DoubleAnimation(RootBorder.Opacity, 0, TimeSpan.FromMilliseconds(140));
        fade.Completed += (_, _) =>
        {
            if (seq == _hideSeq) Visibility = Visibility.Hidden;
        };
        RootBorder.BeginAnimation(OpacityProperty, fade);
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => HideOverlay();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            HideOverlay();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    #endregion

    #region Позиция окна

    private void RootBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ClickCount != 1) return;
        try
        {
            DragMove();
            SavePosition();
        }
        catch
        {
            // отпустили кнопку слишком рано — не критично
        }
    }

    public void SavePosition()
    {
        _config.WindowLeft = Left;
        _config.WindowTop = Top;
        _config.Save();
    }

    private void ClampToScreen()
    {
        var vsLeft = SystemParameters.VirtualScreenLeft;
        var vsTop = SystemParameters.VirtualScreenTop;
        var vsRight = vsLeft + SystemParameters.VirtualScreenWidth;
        var vsBottom = vsTop + SystemParameters.VirtualScreenHeight;
        Left = Math.Clamp(Left, vsLeft - Width + 60, vsRight - 60);
        Top = Math.Clamp(Top, vsTop - 10, vsBottom - 60);
    }

    #endregion

    /// <summary>Разрешить настоящее закрытие окна («Выход» в трее, перезапуск, выход из сеанса).</summary>
    public void AllowExit() => _allowExit = true;

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Alt+F4 и системное закрытие прячут окно — приложение живёт в трее,
        // полностью его останавливает только «Выход» в меню трея
        if (!_allowExit)
        {
            e.Cancel = true;
            HideOverlay();
            return;
        }

        SavePosition();
        _topmostTimer.Stop();
        _module?.Dispose();
        _hotkey?.Dispose();
        ThemeService.ThemeChanged -= OnThemeChanged;
        _serverWatch.PlayersIncreased -= OnSoldatPlayersAppeared;
        Instance = null;
        base.OnClosing(e);
    }

    private static class Native
    {
        public const int GwlExStyle = -20;
        public const int WsExToolWindow = 0x80;
        public static readonly IntPtr HwndTopmost = new(-1);
        public static readonly IntPtr HwndNoTopmost = new(-2);
        public const uint SwpNomove = 0x0002;
        public const uint SwpNosize = 0x0001;
        public const uint SwpNoactivate = 0x0010;

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
            int x, int y, int cx, int cy, uint flags);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int cx, int cy);

        [DllImport("user32.dll")]
        public static extern bool SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);
    }
}
