using DataBase.Models;

namespace fiwe.Models
{
    public class ChatViewModel
    {
        public string ChatId { get; set; }
        public string Name { get; set; }
        public string PictureUrl { get; set; }
        public DateTime LastActiveDateTime { get; set; }
        public string LastMessagePreview { get; set; }
        public string RecipientId { get; set; }

        /// <summary>Публичное имя собеседника — им можно поделиться, чтобы другие нашли этого человека.</summary>
        public string? RecipientPublicName { get; set; }

        /// <summary>Сколько в чате непрочитанных пользователем сообщений (#56).</summary>
        public int UnreadCount { get; set; }

        public static ChatViewModel WrapModel(ChatModelDto modelDto, string userId) {
            return new ChatViewModel
            {
                ChatId = modelDto.ObjectId.ToString(),
                Name = modelDto.Name,
                LastActiveDateTime = modelDto.ActiveDate,
                RecipientId = modelDto.UserObjectIds.Where(u => u.ToString() != userId).FirstOrDefault().ToString()
            };
        }
    }
}