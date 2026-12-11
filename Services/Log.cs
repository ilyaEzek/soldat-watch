using System.IO;

namespace SoldatWatch.Services;

/// <summary>Простое файловое логирование в %APPDATA%\SoldatWatch\overlay.log для диагностики.</summary>
public static class Log
{
    private static readonly object Gate = new();
    private static readonly string Path = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        AppConstants.DataFolder, "overlay.log");
    private static bool _firstWrite = true;

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                if (_firstWrite)
                {
                    _firstWrite = false;
                    // на чистой машине %APPDATA%\SoldatWatch ещё нет — без папки терялись бы
                    // все записи первого сеанса (включая строку start:)
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
                    if (File.Exists(Path) && new FileInfo(Path).Length > 512 * 1024)
                        File.Delete(Path);
                }
                File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // логирование не должно ронять приложение
        }
    }
}
