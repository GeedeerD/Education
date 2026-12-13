using Configurations;
using DataBase.Interfaces;
using DataBase.Models;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace DataBase
{
    public class MessageRepository : IMessageRepository
    {
        private readonly IMongoCollection<MessageModelDto> _messages;
        private readonly IMongoCollection<ChatModelDto> _chats;
        private readonly IMongoDatabase _db;


        public MessageRepository(IOptions<MongoDbSettings> mongoDbSettings)
        {
            var client = new MongoClient(mongoDbSettings.Value.ConnectionString);

            _db = client.GetDatabase(mongoDbSettings.Value.DatabaseName);
            _messages = _db.GetCollection<MessageModelDto>("Messages");
            _chats = _db.GetCollection<ChatModelDto>("Chats");
        }

        public MessageRepository(IMongoDatabase db)
        {
            _db = db;
            _messages = _db.GetCollection<MessageModelDto>("Messages");
            _chats = _db.GetCollection<ChatModelDto>("Chats");
        }

        public async Task CreateChatAsync(ObjectId userId, ChatModelDto chat)
        {
            if (chat.UserObjectIds.Contains(userId))
            {
                var existingChat = await _chats.Find(x => x.UserObjectIds.Contains(userId) && chat.UserObjectIds.Count() == x.UserObjectIds.Count() && x.UserObjectIds.All(o => chat.UserObjectIds.Contains(o))).FirstOrDefaultAsync();
                if (existingChat != null)
                {
                    // Повторное добавление контакта возвращает скрытый диалог в список
                    var update = Builders<ChatModelDto>.Update
                        .Set(u => u.ActiveDate, DateTime.UtcNow)
                        .Pull(u => u.HiddenForUserObjectIds, userId);
                    await _chats.FindOneAndUpdateAsync(x => x.ObjectId == existingChat.ObjectId, update);
                    chat.ActiveDate = DateTime.UtcNow;
                    chat.ObjectId = existingChat.ObjectId;
                    return;
                }
                await _chats.InsertOneAsync(chat);
            }
            else
            {
                throw new ArgumentNullException(nameof(chat.UserObjectIds));
            }
        }

        public async Task SendMessageAsync(MessageModelDto message)
        {
            if (message.FromUserObjectId == ObjectId.Empty || message.ChatId == ObjectId.Empty)
            {
                throw new ArgumentException("Need concret FromUserObjectId or ChatId to send message");
            }

            await _messages.InsertOneAsync(message);
            await UpdateChatAvtiveDateAsync(message.ChatId);
        }

        public async Task<MessageModelDto?> ReadMessageAsync(ObjectId userId, ObjectId messageId)
        {

            var message = (await _messages.FindAsync(m => m.ObjectId == messageId))?.FirstOrDefault();
            if(message == null)
            {
                return null;
            }

            var chat = await GetChatAsync(message.ChatId);
            if (chat == null)
            {
                return null;
            }

            if(chat.UserObjectIds.Contains(userId))
            {
                if (message.FromUserObjectId != userId)
                {
                    // mark as read
                }
                return message;
            }

            return null;
        }

        public async Task<IEnumerable<MessageModelDto>> GetMessagesAsync(ObjectId userId, ObjectId chatId, int? messageCount = null)
        {
            var chat = await GetChatAsync(chatId);
            if (!chat.UserObjectIds.Contains(userId))
            {
                return [];
            }

            var messages = await _messages.FindAsync(m => m.ChatId == chatId && !m.IsDeleted);
            return messages.ToList();
        }

        public async Task<ChatModelDto> GetChatByUserOjectIdsAsync(ObjectId userId, ObjectId contactUserId)
        {
            var chat = await _chats.Find(x => x.UserObjectIds.Contains(userId) && x.UserObjectIds.Contains(contactUserId) && x.ChatType == ChatType.Dialog).FirstOrDefaultAsync();
            return chat;
        }

        public async Task<ChatModelDto> GetChatAsync(ObjectId chatId)
        {
            var chat = await _chats.Find(x => x.ObjectId == chatId).FirstOrDefaultAsync();
            return chat;
        }

        public async Task<IEnumerable<ChatModelDto>> GetChatsAsync(ObjectId userId)
        {
            // Диалоги, которые пользователь удалил у себя, не показываем (у старых чатов поля нет — это «не скрыт»)
            var chats = await _chats
                .Find(x => x.UserObjectIds.Contains(userId) && !x.HiddenForUserObjectIds.Contains(userId))
                .ToListAsync();
            return chats.OrderByDescending(x => x.ActiveDate);
        }

        public async Task HideChatForUserAsync(ObjectId userId, ObjectId chatId)
        {
            var update = Builders<ChatModelDto>.Update.AddToSet(u => u.HiddenForUserObjectIds, userId);
            await _chats.UpdateOneAsync(x => x.ObjectId == chatId && x.UserObjectIds.Contains(userId), update);
        }

        private async Task UpdateChatAvtiveDateAsync(ObjectId chatId)
        {
            // Новое сообщение возвращает диалог всем, кто его скрыл
            var update = Builders<ChatModelDto>.Update
                .Set(u => u.ActiveDate, DateTime.UtcNow)
                .Set(u => u.HiddenForUserObjectIds, new List<ObjectId>());
            var chat = await _chats.FindOneAndUpdateAsync(x => x.ObjectId == chatId, update);
        }

        public async Task<AccessInfo> GetChatAccessInfoAsync(string userId, string chatId)
        {
            var chat = await GetChatAsync(ObjectId.Parse(chatId));
            if (chat != null && chat.UserObjectIds.Any(x => x == ObjectId.Parse(userId)))
            {
                return new AccessInfo { Type = AccessType.General, Recipients = chat.UserObjectIds.Where(x => x != ObjectId.Parse(userId)).Select(x => x.ToString()) };
            }

            return new AccessInfo();
        }

        public async Task<string> GetMessageByIdAsync(ObjectId userId, ObjectId messageId)
        {
            var message = await _messages.Find(x=>x.ObjectId == messageId).FirstOrDefaultAsync();
            return message.MessageBody;
        }

        public async Task RemoveOldMessagesAsync(ObjectId userId)
        {
            var chats = await _chats.Find(x => x.UserObjectIds.Contains(userId) && x.ChatType != ChatType.Note).ToListAsync();
            foreach (var chat in chats)
            {
                await _messages.DeleteManyAsync(x => x.ChatId == chat.ObjectId && x.SentAt < DateTime.UtcNow.Date.AddDays(-7));
            }
        }

        public async Task<ChatModelDto?> MarkChatAsReadAsync(ObjectId userId, ObjectId chatId, DateTime readUpTo)
        {
            // $max: отметка не уменьшается, даже если ответы на запросы с разных устройств придут не по порядку
            var readMark = new StringFieldDefinition<ChatModelDto, DateTime>($"{nameof(ChatModelDto.LastReadAtByUser)}.{userId}");
            return await _chats.FindOneAndUpdateAsync<ChatModelDto>(
                x => x.ObjectId == chatId && x.UserObjectIds.Contains(userId),
                Builders<ChatModelDto>.Update.Max(readMark, readUpTo),
                new FindOneAndUpdateOptions<ChatModelDto> { ReturnDocument = ReturnDocument.After });
        }

        public async Task<Dictionary<ObjectId, int>> GetUnreadCountsAsync(ObjectId userId, IEnumerable<ChatModelDto> chats)
        {
            var filter = Builders<MessageModelDto>.Filter;
            var userKey = userId.ToString();

            // У каждого чата своя отметка прочтения — поэтому $or по чатам, но всё одним запросом
            var unreadByChat = chats
                .Select(chat => chat.LastReadAtByUser.TryGetValue(userKey, out var readUpTo)
                    ? filter.Eq(m => m.ChatId, chat.ObjectId) & filter.Gt(m => m.SentAt, readUpTo)
                    : filter.Eq(m => m.ChatId, chat.ObjectId))
                .ToList();
            if (unreadByChat.Count == 0)
            {
                return new Dictionary<ObjectId, int>();
            }

            var unread = filter.Or(unreadByChat)
                & filter.Ne(m => m.FromUserObjectId, userId)
                & filter.Ne(m => m.IsDeleted, true);

            var counts = await _messages.Aggregate()
                .Match(unread)
                .Group(m => m.ChatId, g => new { ChatId = g.Key, Count = g.Count() })
                .ToListAsync();

            return counts.ToDictionary(x => x.ChatId, x => x.Count);
        }

        public async Task DeleteMessagesAsync(ObjectId userId, IEnumerable<ObjectId> messageIds)
        {
            var ids = messageIds.ToList();
            var update = Builders<MessageModelDto>.Update
                .Set(m => m.IsDeleted, true)
                .Set(m => m.DeletedAt, DateTime.UtcNow);

            // Soft delete — только свои сообщения
            await _messages.UpdateManyAsync(
                m => ids.Contains(m.ObjectId) && m.FromUserObjectId == userId,
                update);
        }
    }
}
