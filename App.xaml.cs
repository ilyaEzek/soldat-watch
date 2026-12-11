using System.Diagnostics;
using System.Windows;
using SoldatWatch.Services;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;

namespace SoldatWatch;

public partial class App : Application
{
    private static Mutex? _instanceMutex;
    private WinForms.NotifyIcon? _trayIcon;
    private WinForms.ToolStripMenuItem _miSound = null!;
    private WinForms.ToolStripMenuItem _miAutostart = null!;
    private WinForms.ToolStripMenuItem _miStartHidden = null!;
    private WinForms.ToolStripMenuItem _miToasts = null!;
    private bool _suppressTrayEvents;
    private bool _startupComplete;

    public static new App Current => (App)Application.Current;

    public static MainWindow? OverlayWindow => SoldatWatch.MainWindow.Instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        var takeover = e.Args.Contains("--takeover");

        _instanceMutex = new Mutex(true, @"Local\SoldatWatch_SingleInstance", out var createdNew);
        if (!createdNew && !takeover)
        {
            Shutdown();
            return;
        }

        base.OnStartup(e);

        ConfigStore.Instance.Load();

        // первая строка каждого сеанса: версия и путь — сразу видно, какая копия работает
        Log.Write($"start: {AppConstants.Title} {typeof(App).Assembly.GetName().Version}, запущен из: {Environment.ProcessPath}");

        // любые необработанные исключения — в лог; UI-поток не роняем.
        // До завершения старта — наоборот: лучше упасть и освободить мьютекс,
        // чем остаться невидимым «зомби», который не даст приложению запуститься снова.
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Write("CRASH (UI): " + args.Exception);
            args.Handled = _startupComplete;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Write("CRASH (fatal): " + args.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Write("CRASH (task): " + args.Exception);
            args.SetObserved();
        };

        InitTrayIcon();
        ThemeService.ApplyFromConfig();

        var window = new MainWindow();
        MainWindow = window;

        if (!ConfigStore.Instance.StartHidden)
            window.Show();

        // выход из сеанса Windows не должен упереться в окно, которое «прячется вместо закрытия»
        SessionEnding += (_, _) => OverlayWindow?.AllowExit();
        _startupComplete = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        try { _instanceMutex?.ReleaseMutex(); } catch { /* not owned */ }
        base.OnExit(e);
    }

    private void InitTrayIcon()
    {
        _trayIcon = new WinForms.NotifyIcon
        {
            Icon = CreateIcon(),
            Text = AppConstants.Title,
            Visible = true,
        };

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(L.T("tray_toggle"), null, (_, _) => ToggleWindow());
        menu.Items.Add(new WinForms.ToolStripSeparator());

        _miSound = new WinForms.ToolStripMenuItem(L.T("tray_sound"))
        {
            CheckOnClick = true,
        };
        _miSound.CheckedChanged += (_, _) =>
        {
            if (_suppressTrayEvents) return;
            ConfigStore.Instance.ServerWatchSoundEnabled = _miSound.Checked;
            ConfigStore.Instance.Save();
            SettingsEvents.Notify();
        };
        menu.Items.Add(_miSound);

        _miAutostart = new WinForms.ToolStripMenuItem(L.T("tray_autostart"))
        {
            CheckOnClick = true,
        };
        _miAutostart.CheckedChanged += (_, _) =>
        {
            if (_suppressTrayEvents) return;
            Autostart.SetEnabled(_miAutostart.Checked);
        };
        menu.Items.Add(_miAutostart);

        _miStartHidden = new WinForms.ToolStripMenuItem(L.T("tray_start_hidden"))
        {
            CheckOnClick = true,
        };
        _miStartHidden.CheckedChanged += (_, _) =>
        {
            if (_suppressTrayEvents) return;
            ConfigStore.Instance.StartHidden = _miStartHidden.Checked;
            ConfigStore.Instance.Save();
            SettingsEvents.Notify();
        };
        menu.Items.Add(_miStartHidden);

        _miToasts = new WinForms.ToolStripMenuItem(L.T("tray_toasts"))
        {
            CheckOnClick = true,
        };
        _miToasts.CheckedChanged += (_, _) =>
        {
            if (_suppressTrayEvents) return;
            ConfigStore.Instance.ToastsEnabled = _miToasts.Checked;
            ConfigStore.Instance.Save();
            SettingsEvents.Notify();
        };
        menu.Items.Add(_miToasts);

        // Темы оформления (перестраивается при открытии — подхватывает новые папки)
        var miTheme = new WinForms.ToolStripMenuItem(L.T("tray_theme"));
        miTheme.DropDownOpening += (_, _) => RebuildThemeMenu(miTheme);
        menu.Items.Add(miTheme);

        // Язык интерфейса
        var miLang = new WinForms.ToolStripMenuItem(L.T("tray_language"));
        foreach (var (langId, langTitle) in L.Languages)
        {
            var capturedLang = langId;
            var langItem = new WinForms.ToolStripMenuItem(langTitle) { Checked = L.Current == langId };
            langItem.Click += (_, _) =>
            {
                if (L.Current == capturedLang) return;
                ConfigStore.Instance.Language = capturedLang;
                ConfigStore.Instance.Save();
                Restart();
            };
            miLang.DropDownItems.Add(langItem);
        }
        menu.Items.Add(miLang);

        // Размер окна
        var miSize = new WinForms.ToolStripMenuItem(L.T("tray_size"));
        foreach (var (sizeId, sizeKey) in new[] { ("s", "size_s"), ("m", "size_m"), ("l", "size_l") })
        {
            var capturedSize = sizeId;
            var sizeItem = new WinForms.ToolStripMenuItem(L.T(sizeKey))
            {
                CheckOnClick = true,
                Checked = ConfigStore.Instance.WindowSize == sizeId,
                Tag = sizeId,
            };
            sizeItem.Click += (_, _) =>
            {
                OverlayWindow?.ApplyWindowSizePublic(capturedSize);
                foreach (WinForms.ToolStripItem other in miSize.DropDownItems)
                    if (other is WinForms.ToolStripMenuItem t)
                        t.Checked = t.Tag as string == capturedSize;
            };
            miSize.DropDownItems.Add(sizeItem);
        }
        menu.Items.Add(miSize);

        // Свой цвет кнопок поверх любой темы
        menu.Items.Add(L.T("accent_pick"), null, (_, _) => PickAccentColor());
        menu.Items.Add(L.T("accent_reset"), null, (_, _) =>
        {
            ConfigStore.Instance.CustomAccent = null;
            ConfigStore.Instance.Save();
            ThemeService.Apply(ThemeService.CurrentName, save: false);
        });

        menu.Items.Add(new WinForms.ToolStripSeparator());

        if (IsRunningAsAdmin())
        {
            menu.Items.Add(new WinForms.ToolStripMenuItem(L.T("tray_admin_badge"))
            {
                Enabled = false,
            });
        }
        else
        {
            menu.Items.Add(L.T("tray_restart_admin"), null,
                (_, _) => RestartAsAdmin());
        }

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(L.T("tray_exit"), null, (_, _) =>
        {
            OverlayWindow?.AllowExit();
            Current.Shutdown();
        });

        SettingsEvents.Changed += RefreshTrayToggles;
        RefreshTrayToggles();
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => OverlayWindow?.ToggleVisibility();

        // пока меню трея открыто — окно не всплывает поверх пунктов
        menu.Opening += (_, _) => OverlayWindow?.SuspendTopmost();
        menu.Closed += (_, _) => OverlayWindow?.ResumeTopmost();
    }

    /// <summary>Перестроить подменю тем: встроенные + папки из %APPDATA%\SoldatWatch\Themes.</summary>
    private static void RebuildThemeMenu(WinForms.ToolStripMenuItem miTheme)
    {
        ThemeService.ScanUserThemes();
        miTheme.DropDownItems.Clear();
        var current = ThemeService.CurrentName;

        foreach (var theme in ThemeService.All)
        {
            var id = theme.Id;
            var item = new WinForms.ToolStripMenuItem(theme.Title)
            {
                Checked = id == current,
                Tag = id,
            };
            item.Click += (_, _) =>
            {
                ThemeService.Apply(id);
                foreach (WinForms.ToolStripMenuItem other in miTheme.DropDownItems)
                    if (other.Tag is string otherId)
                        other.Checked = otherId == id;
            };
            miTheme.DropDownItems.Add(item);
        }
    }

    /// <summary>«Пипетка»: выбрать цвет кнопок стандартным окном цвета.</summary>
    private static void PickAccentColor()
    {
        using var dialog = new WinForms.ColorDialog
        {
            FullOpen = true,
            Color = Drawing.Color.FromArgb(47, 168, 232),
        };
        if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;

        var c = dialog.Color;
        ConfigStore.Instance.CustomAccent = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        ConfigStore.Instance.Save();
        ThemeService.Apply(ThemeService.CurrentName, save: false);
    }

    /// <summary>Синхронизирует галочки в меню трея с реальными настройками.</summary>
    private void RefreshTrayToggles()
    {
        if (_trayIcon == null) return;
        _suppressTrayEvents = true;
        try
        {
            _miSound.Checked = ConfigStore.Instance.ServerWatchSoundEnabled;
            _miAutostart.Checked = Autostart.IsEnabled();
            _miStartHidden.Checked = ConfigStore.Instance.StartHidden;
            _miToasts.Checked = ConfigStore.Instance.ToastsEnabled;
        }
        finally
        {
            _suppressTrayEvents = false;
        }
    }

    /// <summary>Правый Ctrl + стрелка — показать/скрыть окно.</summary>
    public static void ToggleWindow()
    {
        var window = OverlayWindow;
        if (window == null) return;
        window.ToggleVisibility();
        Log.Write(window.IsVisible ? "window: показано" : "window: скрыто");
    }

    /// <summary>Перезапуск приложения (смена языка).</summary>
    public static void Restart()
    {
        var exe = Environment.ProcessPath;
        if (exe == null) return;
        try
        {
            // --takeover: новый экземпляр не спорит за мьютекс с закрывающимся старым
            Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Arguments = "--takeover",
            });
        }
        catch
        {
            return;
        }
        OverlayWindow?.AllowExit();
        Current.Shutdown();
    }

    /// <summary>Перезапуск с правами администратора (нужен, когда игра от админа).</summary>
    public void RestartAsAdmin()
    {
        var exe = Environment.ProcessPath;
        if (exe == null) return;

        try
        {
            using var process = Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = "--takeover",
            });
        }
        catch
        {
            return; // пользователь отменил UAC — продолжаем работать как раньше
        }
        OverlayWindow?.AllowExit();
        Current.Shutdown();
    }

    private static bool IsRunningAsAdmin()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity)
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    private static Drawing.Icon CreateIcon()
    {
        // иконка трея — геймпад из s2.png (ресурс сборки)
        try
        {
            var info = Application.GetResourceStream(new Uri("pack://application:,,,/s2.png"));
            if (info != null)
            {
                using var stream = info.Stream;
                using var source = new Drawing.Bitmap(stream);
                using var iconBmp = new Drawing.Bitmap(32, 32);
                using (var g = Drawing.Graphics.FromImage(iconBmp))
                {
                    g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(source, 0, 0, 32, 32);
                }
                return Drawing.Icon.FromHandle(iconBmp.GetHicon());
            }
        }
        catch
        {
            // ресурс не загрузился — рисуем запасной вариант ниже
        }

        using var bmp = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
            using var bg = new Drawing2D.LinearGradientBrush(
                new Drawing.Rectangle(0, 0, 32, 32),
                Drawing.Color.FromArgb(255, 41, 169, 224),
                Drawing.Color.FromArgb(255, 232, 38, 45),
                45f);
            g.FillEllipse(bg, 0, 0, 31, 31);
        }
        return Drawing.Icon.FromHandle(bmp.GetHicon());
    }
}
