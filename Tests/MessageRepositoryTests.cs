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

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _client.Dispose();
            _runner.Dispose();
        }
    }
}
