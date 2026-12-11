using System.IO;
using System.Text.Json;

namespace SoldatWatch.Services;

/// <summary>Настройки приложения. Хранятся в %APPDATA%\SoldatWatch\config.json.</summary>
public sealed class ConfigStore
{
    private static readonly Lazy<ConfigStore> Lazy = new(() => new ConfigStore());
    public static ConfigStore Instance => Lazy.Value;

    private static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppConstants.DataFolder);
    private static string FilePath => Path.Combine(Dir, "config.json");

    /// <summary>Язык интерфейса: en | ru | fr | pl.</summary>
    public string Language { get; set; } = "en";

    /// <summary>Тема оформления (встроенный id или путь к папке пользовательской темы).</summary>
    public string ThemeName { get; set; } = "s2";

    /// <summary>Размер окна: s | m | l (квадраты 340/380/440).</summary>
    public string WindowSize { get; set; } = "m";

    /// <summary>Свой цвет кнопок поверх темы, #hex; null — не переопределять.</summary>
    public string? CustomAccent { get; set; }

    /// <summary>Проигрывать звук, когда в Soldat 2 появляется игрок.</summary>
    public bool ServerWatchSoundEnabled { get; set; } = true;

    /// <summary>Не показывать окно при старте.</summary>
    public bool StartHidden { get; set; }

    /// <summary>Показывать Windows-тосты (игроки в Soldat).</summary>
    public bool ToastsEnabled { get; set; } = true;

    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }

    public void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var cfg = JsonSerializer.Deserialize<ConfigStore>(File.ReadAllText(FilePath));
            if (cfg == null) return;

            foreach (var prop in typeof(ConfigStore).GetProperties())
            {
                if (prop.CanWrite) prop.SetValue(this, prop.GetValue(cfg));
            }
        }
        catch (Exception ex)
        {
            Log.Write("config: не удалось прочитать конфиг (использую значения по умолчанию): " + ex.Message);
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions
            {
                WriteIndented = true,
            }));
            File.Move(temp, FilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Write("config: не удалось сохранить конфиг: " + ex.Message);
        }
    }
}
