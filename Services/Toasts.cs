using Microsoft.Toolkit.Uwp.Notifications;

namespace SoldatWatch.Services;

/// <summary>Windows-тосты (для unpackaged-приложения, через CommunityToolkit).</summary>
public static class Toasts
{
    public static void Show(string title, string message)
    {
        if (!ConfigStore.Instance.ToastsEnabled) return;
        try
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .Show();
            Log.Write($"toast: {title} — {message}");
        }
        catch (Exception ex)
        {
            Log.Write("toast: не удалось показать: " + ex.Message);
        }
    }
}
