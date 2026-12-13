using System;
using DataBase;
using DataBase.Models;
using Microsoft.VisualStudio.TestPlatform.CommunicationUtilities;
using Mongo2Go;
using MongoDB.Bson;
using MongoDB.Driver;
using NUnit.Framework;

namespace Tests
{
    public class MessageRepositoryTests
    {
        private MongoDbRunner _runner;
        private MongoClient _client;
        private MessageRepository _repo;
        private IMongoDatabase _database;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _runner = MongoDbRunner.Start();
            _client = new MongoClient(_runner.ConnectionString);
        }

        [SetUp]
        public void SetUp()
        {
            // Один mongod на класс, но своя база на каждый тест
            _database = _client.GetDatabase($"test-db-{Guid.NewGuid():N}");
            _repo = new MessageRepository(_database);
        }

        /// <summary>Делает чат похожим на созданный до появления HiddenForUserObjectIds: поля в документе нет.</summary>
        private async Task RemoveHiddenFieldAsync(ObjectId chatId)
        {
            await _database.GetCollection<BsonDocument>("Chats").UpdateOneAsync(
                Builders<BsonDocument>.Filter.Eq("_id", chatId),
                Builders<BsonDocument>.Update.Unset(nameof(ChatModelDto.HiddenForUserObjectIds)));
        }

        /// <summary>Делает чат похожим на созданный до появления отметок прочтения: поля LastReadAtByUser в документе нет.</summary>
        private async Task RemoveReadMarksFieldAsync(ObjectId chatId)
        {
            await _database.GetCollection<BsonDocument>("Chats").UpdateOneAsync(
                Builders<BsonDocument>.Filter.Eq("_id", chatId),
                Builders<BsonDocument>.Update.Unset(nameof(ChatModelDto.LastReadAtByUser)));
        }

        private async Task<ChatModelDto> CreateDialogAsync(ObjectId userId, ObjectId contactUserId)
        {
            var chat = new ChatModelDto() { UserObjectIds = [userId, contactUserId] };
            await _repo.CreateChatAsync(userId, chat);
            return chat;
        }

        private async Task<MessageModelDto> SendAtAsync(ObjectId chatId, ObjectId fromUserId, DateTime sentAt)
        {
            var message = new MessageModelDto() { FromUserObjectId = fromUserId, ChatId = chatId, MessageBody = "Message", SentAt = sentAt };
            await _repo.SendMessageAsync(message);
            return message;
        }

        private async Task<int> GetUnreadCountAsync(ObjectId userId, ObjectId chatId)
        {
            var counts = await _repo.GetUnreadCountsAsync(userId, [await _repo.GetChatAsync(chatId)]);
            return counts.GetValueOrDefault(chatId);
        }

        [Test]
        public async Task CreateChatIfNotExists_ByNewChat_ShouldReturnChatId()
        {
            var userId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [userId] };

            await _repo.CreateChatAsync(userId, chat);

            Assert.That(ObjectId.Empty, Is.Not.EqualTo(chat.ObjectId));
        }


        [Test]
        public async Task SendMessage_WithChatIdAndFromUserObjectId_ShouldSendMessage()
        {
            var message = new MessageModelDto() { FromUserObjectId = ObjectId.GenerateNewId(), ChatId = ObjectId.GenerateNewId(), MessageBody = "Message" };

            await _repo.SendMessageAsync(message);

            Assert.That(ObjectId.Empty, Is.Not.EqualTo(message.ObjectId));
        }


        [Test]
        public async Task SendMessage_WithoutChatIdAndFromUserObjectId_ShouldException()
        {
            var message = new MessageModelDto() { FromUserObjectId = ObjectId.GenerateNewId(), MessageBody = "Message" };

            Assert.ThrowsAsync<ArgumentException>(async () => await _repo.SendMessageAsync(message));
        }


        [Test]
        public async Task ReadMessage_ByObjectId_ShouldReturnMessage()
        {
            var fromUserId = ObjectId.GenerateNewId();
            var toUserId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [fromUserId, toUserId] };

            await _repo.CreateChatAsync(fromUserId, chat);

            var message = new MessageModelDto() { FromUserObjectId = fromUserId, ChatId = chat.ObjectId , MessageBody = "Message" };
            const string messageBody = "Test";
            message.MessageBody = messageBody;

            await _repo.SendMessageAsync(message);

            Assert.That(ObjectId.Empty, Is.Not.EqualTo(message.ObjectId));

            // Action
            var result = await _repo.ReadMessageAsync(toUserId, message.ObjectId);

            // Assert
            Assert.That(messageBody, Is.EqualTo(message.MessageBody));
        }


        [Test]
        public async Task ReadMessages_ByChatId_ShouldReturnMessages()
        {
            ObjectId fromUserId = ObjectId.GenerateNewId();
            ObjectId toUserId = ObjectId.GenerateNewId();

            var chat = new ChatModelDto() { UserObjectIds = [fromUserId, toUserId] };
            await _repo.CreateChatAsync(fromUserId, chat);
            ObjectId chatId = chat.ObjectId;

            var message1 = new MessageModelDto() { FromUserObjectId = fromUserId, ChatId = chatId, MessageBody = "Body 1"};
            var message2 = new MessageModelDto() { FromUserObjectId = toUserId, ChatId = chatId, MessageBody = "Body 2"};
            var message3 = new MessageModelDto() { FromUserObjectId = fromUserId, ChatId = chatId, MessageBody = "Body 3"};

            await _repo.SendMessageAsync(message1);
            await _repo.SendMessageAsync(message2);
            await _repo.SendMessageAsync(message3);

            // Action
            var result = await _repo.GetMessagesAsync(fromUserId, chatId);

            // Assert
            Assert.That(message1.MessageBody, Is.EqualTo(result.First(x=>x.ObjectId == message1.ObjectId).MessageBody));
            Assert.That(message2.MessageBody, Is.EqualTo(result.First(x=>x.ObjectId == message2.ObjectId).MessageBody));
            Assert.That(message3.MessageBody, Is.EqualTo(result.First(x=>x.ObjectId == message3.ObjectId).MessageBody));
        }

        [Test]
        public async Task GetChat_ByParticipants_ShouldReturnChat()
        {
            ObjectId fromUserId = ObjectId.GenerateNewId();
            ObjectId toUserId = ObjectId.GenerateNewId();

            var chat = new ChatModelDto() { UserObjectIds = [fromUserId, toUserId] };
            await _repo.CreateChatAsync(fromUserId, chat);

            // Action
            var result = await _repo.GetChatByUserOjectIdsAsync(fromUserId, toUserId);

            // Assert
            Assert.That(chat.ObjectId, Is.EqualTo(result.ObjectId));
        }

        [Test]
        public async Task GetChat_ById_ShouldReturnChat()
        {
            ObjectId ownerUserId = ObjectId.GenerateNewId();

            var chat = new ChatModelDto() { UserObjectIds = [ownerUserId] };
            await _repo.CreateChatAsync(ownerUserId, chat);

            // Action
            var result = await _repo.GetChatAsync(chat.ObjectId);

            // Assert
            Assert.That(chat.ObjectId, Is.EqualTo(result.ObjectId));
        }

        [Test]
        public async Task GetChats_ByUserId_ShouldReturnChats()
        {
            ObjectId ownerUserId = ObjectId.GenerateNewId();

            var chat1 = new ChatModelDto() { UserObjectIds = [ownerUserId, ObjectId.GenerateNewId()] };
            var chat2 = new ChatModelDto() { UserObjectIds = [ownerUserId, ObjectId.GenerateNewId()] };
            var chat3 = new ChatModelDto() { UserObjectIds = [ownerUserId, ObjectId.GenerateNewId()] };
            await _repo.CreateChatAsync(ownerUserId, chat1);
            await _repo.CreateChatAsync(ownerUserId, chat2);
            await _repo.CreateChatAsync(ownerUserId, chat3);

            // Action
            var result = await _repo.GetChatsAsync(ownerUserId);

            // Assert
            Assert.That(chat1.ObjectId, Is.AnyOf(result.Select(x => x.ObjectId).ToArray()));
            Assert.That(chat2.ObjectId, Is.AnyOf(result.Select(x => x.ObjectId).ToArray()));
            Assert.That(chat3.ObjectId, Is.AnyOf(result.Select(x => x.ObjectId).ToArray()));
        }


        [Test]
        public async Task CreateChatAsync_WhenExistingChatExists_ShouldUseExistingChat()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [userId] };
            var chat2 = new ChatModelDto() { UserObjectIds = [userId] };

            await _repo.CreateChatAsync(userId, chat);

            // Action
            await _repo.CreateChatAsync(userId, chat2);

            // Assert
            Assert.That(ObjectId.Empty, Is.Not.EqualTo(chat.ObjectId));
            Assert.That(ObjectId.Empty, Is.Not.EqualTo(chat2.ObjectId));
            Assert.That(chat.ObjectId, Is.EqualTo(chat2.ObjectId));
        }


        [Test]
        public async Task RemoveOldMessagesAsync_WhenSentAtMoreThan7Days_ShouldRemovedOldMessages()
        {
            // Arrange
            ObjectId ownerUserId = ObjectId.GenerateNewId();

            var chat1 = new ChatModelDto() { UserObjectIds = [ownerUserId, ObjectId.GenerateNewId()] };
            var chat2 = new ChatModelDto() { UserObjectIds = [ownerUserId, ObjectId.GenerateNewId()] };
            var chat3 = new ChatModelDto() { UserObjectIds = [ownerUserId, ObjectId.GenerateNewId()] };
            await _repo.CreateChatAsync(ownerUserId, chat1);
            await _repo.CreateChatAsync(ownerUserId, chat2);
            await _repo.CreateChatAsync(ownerUserId, chat3);

            var message1 = new MessageModelDto() { FromUserObjectId = ownerUserId, SentAt = DateTime.UtcNow.AddDays(-9), ChatId = chat1.ObjectId, MessageBody = "Message1" };
            var message2 = new MessageModelDto() { FromUserObjectId = ownerUserId, SentAt = DateTime.UtcNow.AddDays(-9), ChatId = chat2.ObjectId, MessageBody = "Message2" };
            var message3 = new MessageModelDto() { FromUserObjectId = ownerUserId, SentAt = DateTime.UtcNow.AddDays(-9), ChatId = chat3.ObjectId, MessageBody = "Message3" };

            await _repo.SendMessageAsync(message1);
            await _repo.SendMessageAsync(message2);
            await _repo.SendMessageAsync(message3);

            // Action
            await _repo.RemoveOldMessagesAsync(ownerUserId);

            var chat1Messages = await _repo.GetMessagesAsync(ownerUserId, chat1.ObjectId);
            var chat2Messages = await _repo.GetMessagesAsync(ownerUserId, chat2.ObjectId);
            var chat3Messages = await _repo.GetMessagesAsync(ownerUserId, chat3.ObjectId);

            // Assert
            Assert.That(Array.Empty<MessageModelDto>, Is.EqualTo(chat1Messages));
            Assert.That(Array.Empty<MessageModelDto>, Is.EqualTo(chat2Messages));
            Assert.That(Array.Empty<MessageModelDto>, Is.EqualTo(chat3Messages));
        }

        [Test]
        public async Task RemoveOldMessagesAsync_WhenNoteChat_ShouldNotDeleteNoteMessages()
        {
            // Arrange
            ObjectId userId = ObjectId.GenerateNewId();

            var dialogChat = new ChatModelDto() { ChatType = ChatType.Dialog, UserObjectIds = [userId, ObjectId.GenerateNewId()] };
            var noteChat = new ChatModelDto() { ChatType = ChatType.Note, UserObjectIds = [userId] };

            await _repo.CreateChatAsync(userId, dialogChat);
            await _repo.CreateChatAsync(userId, noteChat);

            var dialogMessage = new MessageModelDto() { FromUserObjectId = userId, SentAt = DateTime.UtcNow.AddDays(-9), ChatId = dialogChat.ObjectId, MessageBody = "Old dialog message" };
            var noteMessage = new MessageModelDto() { FromUserObjectId = userId, SentAt = DateTime.UtcNow.AddDays(-9), ChatId = noteChat.ObjectId, MessageBody = "Old note message" };

            await _repo.SendMessageAsync(dialogMessage);
            await _repo.SendMessageAsync(noteMessage);

            // Action
            await _repo.RemoveOldMessagesAsync(userId);

            var dialogMessages = await _repo.GetMessagesAsync(userId, dialogChat.ObjectId);
            var noteMessages = await _repo.GetMessagesAsync(userId, noteChat.ObjectId);

            // Assert
            Assert.That(dialogMessages, Is.Empty);
            Assert.That(noteMessages, Is.Not.Empty);
        }

        [Test]
        public async Task HideChatForUser_ByParticipant_ShouldHideChatOnlyForThisUser()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [userId, contactUserId] };
            await _repo.CreateChatAsync(userId, chat);

            // Action
            await _repo.HideChatForUserAsync(userId, chat.ObjectId);

            // Assert
            var userChats = await _repo.GetChatsAsync(userId);
            var contactChats = await _repo.GetChatsAsync(contactUserId);
            Assert.That(userChats.Select(x => x.ObjectId), Does.Not.Contain(chat.ObjectId));
            Assert.That(contactChats.Select(x => x.ObjectId), Does.Contain(chat.ObjectId));
        }

        [Test]
        public async Task HideChatForUser_WhenUserNotInChat_ShouldNotChangeChat()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [userId, ObjectId.GenerateNewId()] };
            await _repo.CreateChatAsync(userId, chat);

            // Action
            await _repo.HideChatForUserAsync(ObjectId.GenerateNewId(), chat.ObjectId);

            // Assert
            var result = await _repo.GetChatAsync(chat.ObjectId);
            Assert.That(result.HiddenForUserObjectIds, Is.Empty);
        }

        [Test]
        public async Task SendMessage_ToHiddenChat_ShouldReturnChatToList()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [userId, contactUserId] };
            await _repo.CreateChatAsync(userId, chat);
            await _repo.HideChatForUserAsync(userId, chat.ObjectId);

            // Action — собеседник пишет снова
            await _repo.SendMessageAsync(new MessageModelDto() { FromUserObjectId = contactUserId, ChatId = chat.ObjectId, MessageBody = "Hi again" });

            // Assert
            var userChats = await _repo.GetChatsAsync(userId);
            Assert.That(userChats.Select(x => x.ObjectId), Does.Contain(chat.ObjectId));
        }

        [Test]
        public async Task CreateChatAsync_WhenChatWasHidden_ShouldReturnSameChatToList()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [userId, contactUserId] };
            await _repo.CreateChatAsync(userId, chat);
            await _repo.HideChatForUserAsync(userId, chat.ObjectId);
            var chatAgain = new ChatModelDto() { UserObjectIds = [userId, contactUserId] };

            // Action — контакт добавили снова
            await _repo.CreateChatAsync(userId, chatAgain);

            // Assert
            var userChats = await _repo.GetChatsAsync(userId);
            Assert.That(chatAgain.ObjectId, Is.EqualTo(chat.ObjectId));
            Assert.That(userChats.Select(x => x.ObjectId), Does.Contain(chat.ObjectId));
        }

        [Test]
        public async Task GetChats_WhenChatHasNoHiddenField_ShouldReturnChatAndAllowHiding()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [userId, ObjectId.GenerateNewId()] };
            await _repo.CreateChatAsync(userId, chat);
            await RemoveHiddenFieldAsync(chat.ObjectId);

            // Action
            var chatsBeforeHide = await _repo.GetChatsAsync(userId);
            await _repo.HideChatForUserAsync(userId, chat.ObjectId);
            var chatsAfterHide = await _repo.GetChatsAsync(userId);

            // Assert
            Assert.That(chatsBeforeHide.Select(x => x.ObjectId), Does.Contain(chat.ObjectId));
            Assert.That(chatsAfterHide.Select(x => x.ObjectId), Does.Not.Contain(chat.ObjectId));
        }

        [Test]
        public async Task CreateChatAsync_WhenExistingChatHasNoHiddenField_ShouldUseExistingChat()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = new ChatModelDto() { UserObjectIds = [userId, contactUserId] };
            await _repo.CreateChatAsync(userId, chat);
            await RemoveHiddenFieldAsync(chat.ObjectId);
            var chatAgain = new ChatModelDto() { UserObjectIds = [userId, contactUserId] };

            // Action — $pull по отсутствующему полю не должен падать
            await _repo.CreateChatAsync(userId, chatAgain);

            // Assert
            Assert.That(chatAgain.ObjectId, Is.EqualTo(chat.ObjectId));
            Assert.That((await _repo.GetChatsAsync(userId)).Select(x => x.ObjectId), Does.Contain(chat.ObjectId));
        }

        [Test]
        public async Task GetUnreadCounts_WhenNothingRead_ShouldCountOnlyNotDeletedMessagesFromOthers()
        {
            // Arrange — своё и удалённое сообщения непрочитанными не считаются
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = await CreateDialogAsync(userId, contactUserId);
            var now = DateTime.UtcNow;
            await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-3));
            var deleted = await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-2));
            await SendAtAsync(chat.ObjectId, userId, now.AddMinutes(-1));
            await SendAtAsync(chat.ObjectId, contactUserId, now);
            await _repo.DeleteMessagesAsync(contactUserId, [deleted.ObjectId]);

            // Action
            var result = await _repo.GetUnreadCountsAsync(userId, await _repo.GetChatsAsync(userId));

            // Assert
            Assert.That(result[chat.ObjectId], Is.EqualTo(2));
        }

        [Test]
        public async Task GetUnreadCounts_ForSeveralChats_ShouldCountEachChatAndSkipChatsWithoutUnread()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var contact1Id = ObjectId.GenerateNewId();
            var contact2Id = ObjectId.GenerateNewId();
            var chat1 = await CreateDialogAsync(userId, contact1Id);
            var chat2 = await CreateDialogAsync(userId, contact2Id);
            var now = DateTime.UtcNow;
            await SendAtAsync(chat1.ObjectId, contact1Id, now.AddMinutes(-2));
            await SendAtAsync(chat1.ObjectId, contact1Id, now.AddMinutes(-1));
            await SendAtAsync(chat2.ObjectId, userId, now);

            // Action
            var result = await _repo.GetUnreadCountsAsync(userId, await _repo.GetChatsAsync(userId));

            // Assert
            Assert.That(result[chat1.ObjectId], Is.EqualTo(2));
            Assert.That(result.ContainsKey(chat2.ObjectId), Is.False);
        }

        [Test]
        public async Task GetUnreadCounts_WithoutChats_ShouldReturnEmpty()
        {
            // Action
            var result = await _repo.GetUnreadCountsAsync(ObjectId.GenerateNewId(), []);

            // Assert
            Assert.That(result, Is.Empty);
        }

        [Test]
        public async Task MarkChatAsRead_UpToMessage_ShouldLeaveOnlyNewerMessagesUnread()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = await CreateDialogAsync(userId, contactUserId);
            var now = DateTime.UtcNow;
            await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-3));
            var lastRead = await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-2));
            await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-1));

            // Action
            var result = await _repo.MarkChatAsReadAsync(userId, chat.ObjectId, lastRead.SentAt);

            // Assert
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.LastReadAtByUser.ContainsKey(userId.ToString()), Is.True);
            Assert.That(await GetUnreadCountAsync(userId, chat.ObjectId), Is.EqualTo(1));
        }

        [Test]
        public async Task MarkChatAsRead_WithOlderMessage_ShouldNotMoveReadMarkBack()
        {
            // Arrange — запрос со старым сообщением пришёл позже запроса с новым (другое устройство)
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = await CreateDialogAsync(userId, contactUserId);
            var now = DateTime.UtcNow;
            var older = await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-2));
            var newer = await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-1));
            await _repo.MarkChatAsReadAsync(userId, chat.ObjectId, newer.SentAt);

            // Action
            await _repo.MarkChatAsReadAsync(userId, chat.ObjectId, older.SentAt);

            // Assert
            Assert.That(await GetUnreadCountAsync(userId, chat.ObjectId), Is.EqualTo(0));
        }

        [Test]
        public async Task MarkChatAsRead_ByOneUser_ShouldNotChangeUnreadOfOtherUser()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = await CreateDialogAsync(userId, contactUserId);
            var now = DateTime.UtcNow;
            await SendAtAsync(chat.ObjectId, userId, now.AddMinutes(-2));
            var last = await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-1));

            // Action
            await _repo.MarkChatAsReadAsync(userId, chat.ObjectId, last.SentAt);

            // Assert
            Assert.That(await GetUnreadCountAsync(userId, chat.ObjectId), Is.EqualTo(0));
            Assert.That(await GetUnreadCountAsync(contactUserId, chat.ObjectId), Is.EqualTo(1));
        }

        [Test]
        public async Task MarkChatAsRead_WhenUserNotInChat_ShouldReturnNullAndNotChangeChat()
        {
            // Arrange
            var chat = await CreateDialogAsync(ObjectId.GenerateNewId(), ObjectId.GenerateNewId());

            // Action
            var result = await _repo.MarkChatAsReadAsync(ObjectId.GenerateNewId(), chat.ObjectId, DateTime.UtcNow);

            // Assert
            Assert.That(result, Is.Null);
            Assert.That((await _repo.GetChatAsync(chat.ObjectId)).LastReadAtByUser, Is.Empty);
        }

        [Test]
        public async Task MarkChatAsRead_WhenChatHasNoReadMarksField_ShouldCountAllAndThenMark()
        {
            // Arrange — чат создан до появления отметок прочтения
            var userId = ObjectId.GenerateNewId();
            var contactUserId = ObjectId.GenerateNewId();
            var chat = await CreateDialogAsync(userId, contactUserId);
            var now = DateTime.UtcNow;
            var lastRead = await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-2));
            await SendAtAsync(chat.ObjectId, contactUserId, now.AddMinutes(-1));
            await RemoveReadMarksFieldAsync(chat.ObjectId);

            // Action
            var unreadBeforeMark = await GetUnreadCountAsync(userId, chat.ObjectId);
            await _repo.MarkChatAsReadAsync(userId, chat.ObjectId, lastRead.SentAt);
            var unreadAfterMark = await GetUnreadCountAsync(userId, chat.ObjectId);

            // Assert
            Assert.That(unreadBeforeMark, Is.EqualTo(2));
            Assert.That(unreadAfterMark, Is.EqualTo(1));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _client.Dispose();
            _runner.Dispose();
        }
    }
}
