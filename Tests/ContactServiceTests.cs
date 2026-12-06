using DataBase;
using fiwe.Services;
using Mongo2Go;
using MongoDB.Bson;
using MongoDB.Driver;
using NUnit.Framework;

namespace Tests
{
    public class ContactServiceTests
    {
        private MongoDbRunner _runner;
        private MongoClient _client;
        private UserRepository _userRepository;
        private MessageRepository _messageRepository;
        private ContactRepository _contactRepository;
        private ContactService _service;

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
            _contactRepository = new ContactRepository(database);
            _service = new ContactService(_contactRepository, _userRepository, _messageRepository);
        }

        /// <summary>Пользователь добавляет собеседника в контакты — как через Contacts/AddContact.</summary>
        private async Task<(ObjectId UserId, ObjectId ContactUserId, ObjectId ContactId, ObjectId ChatId)> AddContactAsync()
        {
            var userId = await _userRepository.CreateUserAsync("user@mail.com", "test", "User");
            var contactUserId = await _userRepository.CreateUserAsync("contact@mail.com", "test", "Contact");
            var contactId = await _service.AddContatAsync(userId.ToString(), contactUserId.ToString(), "Contact");
            var chat = await _messageRepository.GetChatByUserOjectIdsAsync(userId, contactUserId);
            return (userId, contactUserId, ObjectId.Parse(contactId), chat.ObjectId);
        }

        private async Task<IEnumerable<ObjectId>> GetChatIdsAsync(ObjectId userId)
            => (await _messageRepository.GetChatsAsync(userId)).Select(x => x.ObjectId);

        [Test]
        public async Task DeleteContactByChat_ByParticipant_ShouldHideChatOnlyForUserAndDeleteContact()
        {
            // Arrange
            var (userId, contactUserId, contactId, chatId) = await AddContactAsync();

            // Action
            var result = await _service.DeleteContactByChatAsync(userId.ToString(), chatId.ToString());

            // Assert
            var contactListId = await _userRepository.GetContactListIdAsync(userId);
            Assert.That(result, Is.True);
            Assert.That(await GetChatIdsAsync(userId), Does.Not.Contain(chatId));
            Assert.That(await GetChatIdsAsync(contactUserId), Does.Contain(chatId));
            Assert.That(await _contactRepository.GetContactByObjectIdAsync(contactListId, contactId), Is.Null);
        }

        [Test]
        public async Task DeleteContactByChat_ByNotParticipant_ShouldReturnFalseAndKeepChat()
        {
            // Arrange
            var (userId, contactUserId, _, chatId) = await AddContactAsync();
            var strangerId = await _userRepository.CreateUserAsync("stranger@mail.com", "test", "Stranger");

            // Action
            var result = await _service.DeleteContactByChatAsync(strangerId.ToString(), chatId.ToString());

            // Assert
            var chat = await _messageRepository.GetChatAsync(chatId);
            Assert.That(result, Is.False);
            Assert.That(chat.HiddenForUserObjectIds, Is.Empty);
            Assert.That(await GetChatIdsAsync(userId), Does.Contain(chatId));
            Assert.That(await GetChatIdsAsync(contactUserId), Does.Contain(chatId));
        }

        [TestCase("")]
        [TestCase("not-an-object-id")]
        public async Task DeleteContactByChat_ByInvalidChatId_ShouldReturnFalse(string chatId)
        {
            // Arrange
            var (userId, _, _, _) = await AddContactAsync();

            // Action
            var result = await _service.DeleteContactByChatAsync(userId.ToString(), chatId);

            // Assert
            Assert.That(result, Is.False);
        }

        [Test]
        public async Task DeleteContactByChat_ByNotExistingChat_ShouldReturnFalse()
        {
            // Arrange
            var (userId, _, _, _) = await AddContactAsync();

            // Action
            var result = await _service.DeleteContactByChatAsync(userId.ToString(), ObjectId.GenerateNewId().ToString());

            // Assert
            Assert.That(result, Is.False);
        }

        [Test]
        public async Task AddContact_AfterDeleteContact_ShouldReturnChatAndRestoreContact()
        {
            // Arrange
            var (userId, contactUserId, contactId, chatId) = await AddContactAsync();
            await _service.DeleteContactByChatAsync(userId.ToString(), chatId.ToString());

            // Action
            var contactIdAgain = await _service.AddContatAsync(userId.ToString(), contactUserId.ToString(), "Contact again");

            // Assert
            var contactListId = await _userRepository.GetContactListIdAsync(userId);
            var contact = await _contactRepository.GetContactByObjectIdAsync(contactListId, contactId);
            Assert.That(ObjectId.Parse(contactIdAgain), Is.EqualTo(contactId));
            Assert.That(contact, Is.Not.Null);
            Assert.That(contact.Name, Is.EqualTo("Contact again"));
            Assert.That(await GetChatIdsAsync(userId), Does.Contain(chatId));
        }

        [Test]
        public async Task FindUsersByUserName_WhenUserHasAvatar_ShouldReturnAvatarUrl()
        {
            // Arrange
            var userId = await _userRepository.CreateUserAsync("user@mail.com", "test", "With avatar");
            await _userRepository.SetAvatarUrlAsync(userId, "Images/avatar1/Download");

            // Action
            var result = (await _service.FindUsersByUserNameAsync("With avatar")).ToList();

            // Assert
            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].UserId, Is.EqualTo(userId.ToString()));
            Assert.That(result[0].AvatarUrl, Is.EqualTo("Images/avatar1/Download"));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _client.Dispose();
            _runner.Dispose();
        }
    }
}
