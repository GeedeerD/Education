using DataBase.Models;
using MongoDB.Bson;

namespace DataBase.Interfaces
{
    public interface IMessageRepository
    {
        Task CreateChatAsync(ObjectId userId, ChatModelDto chat);
        Task<IEnumerable<ChatModelDto>> GetChatsAsync(ObjectId userId);
        Task SendMessageAsync(MessageModelDto message);
        Task<MessageModelDto?> ReadMessageAsync(ObjectId userId, ObjectId messageId);
        Task<ChatModelDto> GetChatByUserOjectIdsAsync(ObjectId userId, ObjectId contactUserId);
        Task<IEnumerable<MessageModelDto>> GetMessagesAsync(ObjectId userId, ObjectId chatId, int? messageCount = null);
        Task<AccessInfo> GetChatAccessInfoAsync(string userId, string chatId);
        Task<string> GetMessageByIdAsync(ObjectId userId, ObjectId messageId);
        Task RemoveOldMessagesAsync(ObjectId userId);
        Task DeleteMessagesAsync(ObjectId userId, IEnumerable<ObjectId> messageIds);

        /// <summary>Скрыть диалог из списка чатов пользователя (у собеседника он остаётся).</summary>
        Task HideChatForUserAsync(ObjectId userId, ObjectId chatId);

        Task<ChatModelDto> GetChatAsync(ObjectId chatId);

        /// <summary>
        /// Отметить, что пользователь дочитал чат до момента readUpTo (SentAt последнего прочитанного сообщения).
        /// Отметка только растёт: запоздавший запрос со старым сообщением не вернёт прочитанное в непрочитанные.
        /// Возвращает чат после обновления; null — чата нет или пользователь в нём не участвует.
        /// </summary>
        Task<ChatModelDto?> MarkChatAsReadAsync(ObjectId userId, ObjectId chatId, DateTime readUpTo);

        /// <summary>Сколько непрочитанных пользователем сообщений в каждом из этих чатов; чатов без непрочитанных в ответе нет.</summary>
        Task<Dictionary<ObjectId, int>> GetUnreadCountsAsync(ObjectId userId, IEnumerable<ChatModelDto> chats);
    }
}