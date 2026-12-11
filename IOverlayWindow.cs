namespace SoldatWatch;

/// <summary>Интерфейс окна: показать/скрыть и сохранение позиции.</summary>
public interface IOverlayWindow
{
    bool IsVisible { get; }
    void ShowOverlay();
    void HideOverlay();
    void SavePosition();
}
