using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace DataBase.Models
{
    public class ChatModelDto
    {
        [BsonId]
        public ObjectId ObjectId { get; set; }
        public string Name { get; set; }
        public IEnumerable<ObjectId> UserObjectIds { get; set; } = [];
        public DateTime CreatedAt { get; set; }
        public ChatType ChatType { get; set; }
        public DateTime ActiveDate { get; set; }
        public bool IsPrivate { get; set; }

        /// <summary>
        /// Кто удалил этот диалог у себя («Удалить контакт»). Чат общий, поэтому он не удаляется,
        /// а только скрывается из списка этих пользователей — до нового сообщения или повторного добавления.
        /// </summary>
        public List<ObjectId> HiddenForUserObjectIds { get; set; } = [];

        /// <summary>
        /// До какого места каждый участник дочитал чат (#56): ключ — ObjectId пользователя строкой,
        /// значение — SentAt последнего прочитанного сообщения. Непрочитанные — чужие сообщения новее этой отметки;
        /// если отметки нет (в том числе у чатов, созданных до появления поля), непрочитанными считаются все чужие.
        /// </summary>
        public Dictionary<string, DateTime> LastReadAtByUser { get; set; } = new();
    }

    public enum ChatType : byte
    {
        Dialog = 0,
        Note = 1,
        Room = 2
    }
}