namespace FiweClient.Services.AppActivity;

/// <summary>
/// На переднем ли плане приложение: окно в фокусе (десктоп) или приложение не свёрнуто (Android).
/// Сообщение в открытом чате считается прочитанным, только пока приложение активно (#56) —
/// иначе свёрнутое окно «читало» бы переписку и гасило бы непрочитанные на остальных устройствах.
/// Состояние выставляет App из событий платформы.
/// </summary>
public interface IAppActivityService
{
    bool IsActive { get; }

    /// <summary>Приложение стало активным (true) или ушло в фон (false).</summary>
    event Action<bool>? ActiveChanged;

    void SetActive(bool isActive);
}

public class AppActivityService : IAppActivityService
{
    // Приложение запускается на переднем плане
    public bool IsActive { get; private set; } = true;

    public event Action<bool>? ActiveChanged;

    public void SetActive(bool isActive)
    {
        if (IsActive == isActive) return;
        IsActive = isActive;
        ActiveChanged?.Invoke(isActive);
    }
}
