using DataBase;
using DataBase.Models;
using fiwe.Services;
using Mongo2Go;
using MongoDB.Bson;
using MongoDB.Driver;
using NUnit.Framework;

namespace Tests
{
    public class MessageServiceTests
    {
        private MongoDbRunner _runner;
        private MongoClient _client;
        private UserRepository _userRepository;
        private MessageRepository _messageRepository;
        private MessageService _service;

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
            var database = _client.GetDatabase($"test-db-{Guid.NewGuid():N}");
            _userRepository = new UserRepository(database);
            _messageRepository = new MessageRepository(database);
            _service = new MessageService(_messageRepository, _userRepository);
        }

        private async Task<ObjectId> CreateChatAsync(ObjectId ownerUserId, params ObjectId[] otherUserIds)
        {
            var chat = new ChatModelDto() { UserObjectIds = [ownerUserId, .. otherUserIds] };
            await _messageRepository.CreateChatAsync(ownerUserId, chat);
            return chat.ObjectId;
        }

        [Test]
        public async Task GetChatsByUserId_ForDialogs_ShouldReturnRecipientNamesAndAvatars()
        {
            // Arrange — у одного собеседника есть аватар, у другого нет
            var userId = await _userRepository.CreateUserAsync("user@mail.com", "test", "User");
            var withAvatarId = await _userRepository.CreateUserAsync("contact1@mail.com", "test", "With avatar");
            var withoutAvatarId = await _userRepository.CreateUserAsync("contact2@mail.com", "test", "Without avatar");
            await _userRepository.SetAvatarUrlAsync(withAvatarId, "Images/avatar1/Download");
            var chatWithAvatarId = await CreateChatAsync(userId, withAvatarId);
            var chatWithoutAvatarId = await CreateChatAsync(userId, withoutAvatarId);

            // Action
            var result = (await _service.GetChatsByUserIdAsync(userId.ToString())).ToList();

            // Assert
            var chatWithAvatar = result.Single(x => x.ChatId == chatWithAvatarId.ToString());
            var chatWithoutAvatar = result.Single(x => x.ChatId == chatWithoutAvatarId.ToString());
            Assert.That(result, Has.Count.EqualTo(2));
            Assert.That(chatWithAvatar.RecipientId, Is.EqualTo(withAvatarId.ToString()));
            Assert.That(chatWithAvatar.Name, Is.EqualTo("With avatar"));
            Assert.That(chatWithAvatar.RecipientPublicName, Is.EqualTo("With avatar"));
            Assert.That(chatWithAvatar.PictureUrl, Is.EqualTo("Images/avatar1/Download"));
            Assert.That(chatWithoutAvatar.Name, Is.EqualTo("Without avatar"));
            Assert.That(chatWithoutAvatar.RecipientPublicName, Is.EqualTo("Without avatar"));
            Assert.That(chatWithoutAvatar.PictureUrl, Is.Null);
        }

        [Test]
        public async Task GetChatsByUserId_ForNotes_ShouldReturnNotesWithoutRecipient()
        {
            // Arrange — «Notes»: чат пользователя с самим собой
            var userId = await _userRepository.CreateUserAsync("user@mail.com", "test", "User");
            await _userRepository.SetAvatarUrlAsync(userId, "Images/own-avatar/Download");
            await CreateChatAsync(userId);

            // Action
            var result = (await _service.GetChatsByUserIdAsync(userId.ToString())).Single();

            // Assert
            Assert.That(result.Name, Is.EqualTo("Notes"));
            Assert.That(result.RecipientPublicName, Is.Null);
            Assert.That(result.PictureUrl, Is.Null);
        }

        [Test]
        public async Task GetChatsByUserId_WhenRecipientNotInDatabase_ShouldReturnChatWithoutName()
        {
            // Arrange — собеседника нет в базе: раньше FirstAsync ронял весь список чатов
            var userId = await _userRepository.CreateUserAsync("user@mail.com", "test", "User");
            var chatId = await CreateChatAsync(userId, ObjectId.GenerateNewId());

            // Action
            var result = (await _service.GetChatsByUserIdAsync(userId.ToString())).Single();

            // Assert
            Assert.That(result.ChatId, Is.EqualTo(chatId.ToString()));
            Assert.That(result.Name, Is.Empty);
            Assert.That(result.RecipientPublicName, Is.Null);
            Assert.That(result.PictureUrl, Is.Null);
        }

        [Test]
        public async Task GetChatsByUserId_ForNamedChat_ShouldKeepChatNameAndFillRecipientName()
        {
            // Arrange
            var userId = await _userRepository.CreateUserAsync("user@mail.com", "test", "User");
            var contactUserId = await _userRepository.CreateUserAsync("contact@mail.com", "test", "Contact");
            var chat = new ChatModelDto() { Name = "Project", UserObjectIds = [userId, contactUserId] };
            await _messageRepository.CreateChatAsync(userId, chat);

            // Action
            var result = (await _service.GetChatsByUserIdAsync(userId.ToString())).Single();

            // Assert
            Assert.That(result.Name, Is.EqualTo("Project"));
            Assert.That(result.RecipientPublicName, Is.EqualTo("Contact"));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _client.Dispose();
            _runner.Dispose();
        }
    }
}
