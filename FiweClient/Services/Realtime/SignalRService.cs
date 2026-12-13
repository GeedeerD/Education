using FiweClient.Services.Session;
using Microsoft.AspNetCore.SignalR.Client;

namespace FiweClient.Services.Realtime;

/// <summary>
/// Реалтайм события от сервера через SignalR WebSocket.
/// </summary>
public interface IRealtimeService
{
    /// <summary>Новое зашифрованное сообщение пришло в чат</summary>
    event Action<string, IEnumerable<string>, string>? MessageReceived; // chatId, recipients, messageId

    /// <summary>Чат прочитан на одном из устройств пользователя (#56): chatId и сколько непрочитанных в нём осталось.</summary>
    event Action<string, int>? ChatRead;

    /// <summary>Связь восстановилась после обрыва — события за время обрыва могли потеряться.</summary>
    event Action? Reconnected;

    Task ConnectAsync(string token);
    Task DisconnectAsync();
    Task JoinChatAsync(string chatId);

    /// <summary>
    /// Поднимает соединение заново, если оно оборвалось насовсем (автопереподключение сдалось,
    /// например пока телефон был в фоне). Возвращает true, если пришлось переподключаться.
    /// </summary>
    Task<bool> EnsureConnectedAsync();
}

public class SignalRService : IRealtimeService, IAsyncDisposable
{
    private HubConnection? _connection;
    private readonly ISessionService _session;

    public event Action<string, IEnumerable<string>, string>? MessageReceived;
    public event Action<string, int>? ChatRead;
    public event Action? Reconnected;

    public SignalRService(ISessionService session)
    {
        _session = session;
    }

    public async Task ConnectAsync(string token)
    {
        // Если уже подключены — ничего не делаем
        if (_connection?.State == HubConnectionState.Connected)
            return;

        // Старое соединение (оборванное или переподключающееся) закрываем:
        // иначе оно может ожить, и каждое событие придёт дважды
        await DisconnectAsync();

        _connection = new HubConnectionBuilder()
            .WithUrl("https://fiwe-api-dgabh9axgnhagqhg.italynorth-01.azurewebsites.net/chatHub", options =>
            {
                // Передаём JWT токен как query параметр —
                // стандартный способ авторизации в SignalR
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .WithAutomaticReconnect() // авто-переподключение при обрыве
            .Build();

        // Слушаем событие "ReceiveMessage" от сервера
        // Сервер вызывает: Clients.Users(recipients).SendAsync("ReceiveMessage", chatId, recipients, messageId)
        _connection.On<string, IEnumerable<string>, string>("ReceiveMessage",
            (chatId, recipients, messageId) =>
            {
                MessageReceived?.Invoke(chatId, recipients, messageId);
            });

        // Чат прочитан (на этом или другом устройстве): Clients.User(userId).SendAsync("ChatRead", chatId, unreadCount)
        _connection.On<string, int>("ChatRead",
            (chatId, unreadCount) =>
            {
                ChatRead?.Invoke(chatId, unreadCount);
            });

        _connection.Reconnected += async _ =>
        {
            // После переподключения — присоединяемся к своим чатам снова
            await RejoinChatsAsync();
            Reconnected?.Invoke();
        };

        await _connection.StartAsync();
    }

    public async Task<bool> EnsureConnectedAsync()
    {
        // null — не входили или вышли из аккаунта; Connecting / Reconnecting — подключение уже идёт
        var connection = _connection;
        if (connection is null || connection.State != HubConnectionState.Disconnected)
            return false;

        try
        {
            await connection.StartAsync();
            return true;
        }
        catch
        {
            // Нет сети или токен истёк — попробуем при следующей активации приложения
            return false;
        }
    }

    /// <summary>
    /// Присоединяет пользователя к SignalR группе чата.
    /// Вызывается при открытии чата.
    /// </summary>
    public async Task JoinChatAsync(string chatId)
    {
        if (_connection?.State != HubConnectionState.Connected) return;
        await _connection.InvokeAsync("JoinChat", chatId);
    }

    public async Task DisconnectAsync()
    {
        // Обнуляем сразу: EnsureConnectedAsync не должен поднять соединение вышедшего пользователя,
        // а ConnectAsync после входа под другим аккаунтом — переиспользовать соединение со старым токеном
        var connection = _connection;
        _connection = null;
        if (connection is not null)
            await connection.DisposeAsync();
    }

    private async Task RejoinChatsAsync()
    {
        // TODO: хранить список активных чатов и переподключаться
        await Task.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync();
}
