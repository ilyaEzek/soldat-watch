using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SoldatWatch.Services;

/// <summary>
/// Темы оформления. Встроенные: Red/Blue (по умолчанию), Neon pop, Classic.
/// Плюс пользовательские из папки %APPDATA%\SoldatWatch\Themes\&lt;ИмяТемы&gt;:
/// картинки-фоны по именам («S2.png», «Фон.png»…) и файл «градиент.txt» с цветами.
/// </summary>
public static class ThemeService
{
    public sealed record ThemeInfo(string Id, string Title, bool IsCustom, string? Folder = null);

    public const string S2Id = "s2";     // Red / Blue — по умолчанию
    public const string NeonId = "neon";
    public const string MonoId = "mono";

    private static readonly ThemeInfo[] BuiltIn =
    {
        new(S2Id, "Red / Blue (Soldat)", false),
        new(NeonId, "Neon pop", false),
        new(MonoId, "Classic", false),
    };

    private static string ThemesDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        AppConstants.DataFolder, "Themes");

    /// <summary>Все темы: встроенные + найденные папки пользователя.</summary>
    public static List<ThemeInfo> All { get; private set; } = new(BuiltIn);

    private static readonly string[] Keys =
    {
        "AccentBrush", "AccentSoftBrush", "HeaderBrush",
        "PlayHoverBrush", "PlayPressedBrush", "SurfaceBrush",
    };

    /// <summary>Вызывается после применения темы.</summary>
    public static event Action<string>? ThemeChanged;

    public static string CurrentName => ConfigStore.Instance.ThemeName;

    private readonly static Dictionary<string, string> ModuleImages = new();
    private static bool _isCustomActive;

    /// <summary>Фон модуля из активной темы (null — фон не задан).</summary>
    public static string? GetModuleBackdrop(string moduleId)
    {
        if (!_isCustomActive) return null;
        return ModuleImages.TryGetValue(moduleId, out var path) ? path
            : ModuleImages.TryGetValue("_window", out var common) ? common
            : null;
    }

    /// <summary>Применить тему из конфига (при старте).</summary>
    public static void ApplyFromConfig()
    {
        ScanUserThemes();
        var id = ConfigStore.Instance.ThemeName;
        Apply(All.Any(t => t.Id == id) ? id : S2Id, save: false);
    }

    /// <summary>Пересканировать папку пользовательских тем.</summary>
    public static void ScanUserThemes()
    {
        All = new List<ThemeInfo>(BuiltIn);
        try
        {
            if (!Directory.Exists(ThemesDir)) return;
            foreach (var dir in Directory.GetDirectories(ThemesDir))
                All.Add(new ThemeInfo(dir, Path.GetFileName(dir), true, dir));
        }
        catch (Exception ex)
        {
            Log.Write("theme: не удалось просканировать папку тем: " + ex.Message);
        }
    }

    /// <summary>Применить тему по идентификатору и запомнить выбор.</summary>
    public static void Apply(string id, bool save = true)
    {
        var theme = All.FirstOrDefault(t => t.Id == id) ?? All[0];

        if (theme.IsCustom)
            ApplyCustom(theme);
        else
            ApplyBuiltIn(theme.Id);

        ApplyCustomAccentOverride();

        if (save)
        {
            ConfigStore.Instance.ThemeName = theme.Id;
            ConfigStore.Instance.Save();
        }
        Log.Write($"theme: применена тема «{theme.Title}» ({theme.Id})");
        ThemeChanged?.Invoke(theme.Id);
    }

    /// <summary>Подменить акцент цветом из «пипетки», если он задан.</summary>
    public static void ApplyCustomAccentOverride()
    {
        var hex = ConfigStore.Instance.CustomAccent;
        if (string.IsNullOrWhiteSpace(hex)) return;
        try
        {
            var accent = (Color)ColorConverter.ConvertFromString(hex.Trim());
            SetBrush("AccentBrush", accent);
            SetBrush("AccentSoftBrush", Color.FromArgb(0x30, accent.R, accent.G, accent.B));
            SetBrush("PlayHoverBrush", Shift(accent, 0.18));
            SetBrush("PlayPressedBrush", Shift(accent, -0.14));
        }
        catch (Exception ex)
        {
            Log.Write("theme: не удалось применить свой цвет кнопок: " + ex.Message);
        }
    }

    private static void ApplyBuiltIn(string id)
    {
        _isCustomActive = false;
        ModuleImages.Clear();

        Dictionary<string, Brush> palette = id switch
        {
            // неон-поп: циановый акцент на почти чёрной базе
            NeonId => Palette("#00E5FF", Gradient("#FF2D95", "#00E5FF"), "#FF0B0B12"),

            // классик: жёлтый акцент, серая шапка
            MonoId => Palette("#FFCC00", Gradient("#232330", "#1B1B26"), "#FF181820"),

            // red/blue (Soldat Watch): синий акцент, шапка синий→красный как на иконке
            _ => Palette("#2FA8E8", Gradient("#29A9E0", "#E8262D"), "#FF14141B"),
        };

        foreach (var (key, brush) in palette)
            Application.Current.Resources[key] = brush;
    }

    private static void ApplyCustom(ThemeInfo theme)
    {
        var folder = theme.Folder!;
        _isCustomActive = true;
        ModuleImages.Clear();

        CollectModuleImages(folder);

        var accentHex = ReadValue(folder, "градиент.txt", "кнопка")
                        ?? ReadValue(folder, "градиент.txt", "акцент");
        var headerValue = ReadValue(folder, "градиент.txt", "шапка")
                          ?? ReadValue(folder, "градиент.txt", "заголовок");
        var surfaceHex = ReadValue(folder, "градиент.txt", "фон");

        Color accent;
        if (accentHex != null && TryColor(accentHex, out var parsed))
            accent = parsed;
        else if (TryAutoAccentFromBackdrop(out var auto))
            accent = auto;
        else
            accent = (Color)ColorConverter.ConvertFromString("#2FA8E8");

        SetBrush("AccentBrush", accent);
        SetBrush("AccentSoftBrush", Color.FromArgb(0x30, accent.R, accent.G, accent.B));
        SetBrush("PlayHoverBrush", Shift(accent, 0.18));
        SetBrush("PlayPressedBrush", Shift(accent, -0.14));

        Application.Current.Resources["HeaderBrush"] = headerValue != null
            ? ParseGradient(headerValue, Gradient("#29A9E0", "#E8262D"))
            : Gradient("#29A9E0", "#E8262D");

        if (surfaceHex != null && TryColor(surfaceHex, out var surface))
            SetBrush("SurfaceBrush", surface);
        else
            SetBrush("SurfaceBrush", Color.FromRgb(0x14, 0x14, 0x1B));
    }

    // ===== Папка темы =====

    private static readonly Dictionary<string, string[]> ModuleAliases = new()
    {
        ["soldat"] = new[] { "s2", "soldat", "солдат" },
        ["_window"] = new[] { "фон", "background", "окно" },
    };

    private static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".webp" };

    private static void CollectModuleImages(string folder)
    {
        try
        {
            foreach (var file in Directory.GetFiles(folder))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (!ImageExtensions.Contains(ext)) continue;
                var name = Path.GetFileNameWithoutExtension(file).Trim().ToLowerInvariant();

                foreach (var (moduleId, aliases) in ModuleAliases)
                {
                    if (!aliases.Contains(name)) continue;
                    ModuleImages[moduleId] = file;
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Write($"theme: не удалось прочитать картинки темы: {ex.Message}");
        }
    }

    /// <summary>Значение «ключ = значение» из градиент.txt темы.</summary>
    public static string? ReadValue(string folder, string fileName, string key)
    {
        try
        {
            var path = Path.Combine(folder, fileName);
            if (!File.Exists(path)) return null;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                var sep = line.IndexOf('=');
                if (sep < 0) sep = line.IndexOf(':');
                if (sep < 0) continue;
                if (line[..sep].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    return line[(sep + 1)..].Trim();
            }
        }
        catch (Exception ex)
        {
            Log.Write($"theme: не удалось прочитать {fileName}: {ex.Message}");
        }
        return null;
    }

    /// <summary>«#A -> #B» или один цвет.</summary>
    private static Brush ParseGradient(string value, Brush fallback)
    {
        var parts = value.Split(new[] { "->", "—>", "→", "-" }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2
            && TryColor(parts[0], out var from)
            && TryColor(parts[1], out var to))
            return Gradient(from, to);
        if (TryColor(value, out var solid))
            return Solid(solid);
        return fallback;
    }

    private static bool TryColor(string? text, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            color = (Color)ColorConverter.ConvertFromString(text.Trim());
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Автоподбор акцента: средний насыщенный цвет картинки-фона.</summary>
    private static bool TryAutoAccentFromBackdrop(out Color accent)
    {
        accent = default;
        var path = ModuleImages.TryGetValue("_window", out var common) ? common
            : ModuleImages.Values.FirstOrDefault();
        if (path == null || !File.Exists(path)) return false;

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 32;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();

            var stride = (image.PixelWidth * image.Format.BitsPerPixel + 7) / 8;
            var pixels = new byte[stride * image.PixelHeight];
            image.CopyPixels(pixels, stride, 0);

            double r = 0, g = 0, b = 0, weight = 0;
            for (var i = 0; i + 3 < pixels.Length; i += 4)
            {
                var pr = pixels[i + 2]; // Bgra32/Bgr32
                var pg = pixels[i + 1];
                var pb = pixels[i];
                if (image.Format.BitsPerPixel == 32 && pixels[i + 3] < 32) continue;

                var max = Math.Max(pr, Math.Max(pg, pb));
                var min = Math.Min(pr, Math.Min(pg, pb));
                var lum = (pr + pg + pb) / 3.0;
                var saturation = max - min;
                var w = saturation * (lum is > 40 and < 215 ? 1.0 : 0.15) + 0.05;
                r += pr * w; g += pg * w; b += pb * w; weight += w;
            }

            if (weight <= 0) return false;
            accent = Color.FromRgb((byte)Math.Clamp(r / weight, 0, 255),
                                   (byte)Math.Clamp(g / weight, 0, 255),
                                   (byte)Math.Clamp(b / weight, 0, 255));
            accent = Shift(accent, 0.25);
            return true;
        }
        catch (Exception ex)
        {
            Log.Write("theme: автоподбор цвета не удался: " + ex.Message);
            return false;
        }
    }

    // ===== Примитивы =====

    private static void SetBrush(string key, Color color)
        => Application.Current.Resources[key] = Solid(color);

    private static Dictionary<string, Brush> Palette(string accentHex, Brush header, string surface)
    {
        var accent = (Color)ColorConverter.ConvertFromString(accentHex);
        return new Dictionary<string, Brush>
        {
            ["AccentBrush"] = Solid(accent),
            ["AccentSoftBrush"] = Solid(Color.FromArgb(0x30, accent.R, accent.G, accent.B)),
            ["HeaderBrush"] = header,
            ["PlayHoverBrush"] = Solid(Shift(accent, 0.18)),
            ["PlayPressedBrush"] = Solid(Shift(accent, -0.14)),
            ["SurfaceBrush"] = Solid(surface),
        };
    }

    private static SolidColorBrush Solid(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Brush Gradient(string from, string to)
        => Gradient((Color)ColorConverter.ConvertFromString(from), (Color)ColorConverter.ConvertFromString(to));

    private static LinearGradientBrush Gradient(Color from, Color to)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
        };
        brush.GradientStops.Add(new GradientStop(from, 0));
        brush.GradientStops.Add(new GradientStop(to, 1));
        brush.Freeze();
        return brush;
    }

    private static Color Shift(Color c, double amount)
    {
        byte Map(byte v) => (byte)Math.Clamp(
            amount >= 0 ? v + (255 - v) * amount : v * (1 + amount), 0, 255);
        return Color.FromRgb(Map(c.R), Map(c.G), Map(c.B));
    }
}
