using Microsoft.Win32;

namespace SoldatWatch.Services;

/// <summary>Автозапуск с Windows через ключ Run в HKCU (без прав администратора).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static string ValueName => AppConstants.AutostartName;

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) != null;
        }
        catch
        {
            return false;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
            {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe))
                {
                    SettingsEvents.Notify(); // галочка в трее должна показать реальное состояние
                    return;
                }
                key.SetValue(ValueName, $"\"{exe}\"");
                Log.Write("autostart: включен, путь " + exe);
            }
            else
            {
                key.DeleteValue(ValueName, false);
                Log.Write("autostart: выключен");
            }
        }
        catch (Exception ex)
        {
            Log.Write("autostart: ошибка: " + ex.Message);
            SettingsEvents.Notify(); // запись не удалась — не показываем ложную галочку
        }
    }
}
