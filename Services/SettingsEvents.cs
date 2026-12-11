namespace SoldatWatch.Services;

/// <summary>Событие «настройки изменились» — для синхронизации тумблеров в трее и окне.</summary>
public static class SettingsEvents
{
    public static event Action? Changed;

    public static void Notify() => Changed?.Invoke();
}
