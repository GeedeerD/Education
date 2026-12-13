using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

[Authorize]
public class ChatHub : Hub
{
    // События ReceiveMessage и ChatRead сервер шлёт всем подключениям пользователя (Clients.User),
    // поэтому группы чатов для доставки больше не нужны. JoinChat/LeaveChat оставлены:
    // клиенты вызывают JoinChat при открытии чата, и без метода старые версии получали бы ошибку.
    public async Task JoinChat(string chatId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, chatId);
    }

    public async Task LeaveChat(string chatId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, chatId);
    }
}