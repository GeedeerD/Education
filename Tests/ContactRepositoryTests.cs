using DataBase;
using DataBase.Models;
using Microsoft.VisualStudio.TestPlatform.CommunicationUtilities;
using Mongo2Go;
using MongoDB.Bson;
using MongoDB.Driver;
using NUnit.Framework;

namespace Tests
{
    public class ContactRepositoryTests
    {
        private MongoDbRunner _runner;
        private MongoClient _client;
        private ContactRepository _repo;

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
            _repo = new ContactRepository(database);
        }

        [Test]
        public async Task CreateNewContact_ForUser_ShouldReturnNewObjectId()
        {
            // Arrange
            var contact = new ContactDto { ChatId = ObjectId.GenerateNewId(), Name  = "Test" , UserId = ObjectId.GenerateNewId(), ContactListId = ObjectId.GenerateNewId() };

            // Action
            await _repo.CreateContactAsync(contact);

            // Assert
            Assert.That(contact.Id, Is.Not.EqualTo(ObjectId.Empty));
        }


        [Test]
        public async Task GetContact_ForUser_ShouldReturnCreatedContact()
        {
            var userId = ObjectId.GenerateNewId();
            // Arrange
            var contact = new ContactDto { Name = "Test", UserId = userId, ContactListId = ObjectId.GenerateNewId(), ChatId = ObjectId.GenerateNewId() };
            await _repo.CreateContactAsync(contact);

            // Action
            var newContact = await _repo.GetContactByObjectIdAsync(contact.ContactListId, contact.Id);

            // Assert
            Assert.That(contact.Id, Is.Not.EqualTo(ObjectId.Empty));
            Assert.That(newContact.Name, Is.EqualTo(contact.Name));
        }

        [Test]
        public async Task DeleteContact_ByContact_ShouldNotReturnContactAfterDeletion()
        {
            var userId = ObjectId.GenerateNewId();
            // Arrange
            var contact = new ContactDto { Name = "Test", UserId = userId, ContactListId = ObjectId.GenerateNewId(), ChatId = ObjectId.GenerateNewId() };
            await _repo.CreateContactAsync(contact);

            // Action
            await _repo.DeleteContactAsync(contact);

            // Assert
            var contactAfterRemove = await _repo.GetContactByObjectIdAsync(contact.ContactListId, contact.Id);
            Assert.That(contactAfterRemove, Is.Null);
        }

        [Test]
        public async Task UpdateContact_ByContact_ShouldReturnContactWithNewName()
        {
            var userId = ObjectId.GenerateNewId();
            // Arrange
            var contact = new ContactDto { Name = "Test", UserId = userId, ContactListId = ObjectId.GenerateNewId(), ChatId = ObjectId.GenerateNewId() };
            await _repo.CreateContactAsync(contact);
            const string newContactName = "Test - Udated";
            contact.Name = newContactName;

            // Action
            await _repo.UpdateContactAsync(contact);

            // Assert
            var contactAfterUpdate = await _repo.GetContactByObjectIdAsync(contact.ContactListId, contact.Id);
            Assert.That(contactAfterUpdate, Is.Not.Null);
            Assert.That(contactAfterUpdate.Name, Is.EqualTo(newContactName));
        }

        [Test]
        public async Task GetContactsByContactListId_ByContactListId_ShouldReturnContacts()
        {
            var contactListId = ObjectId.GenerateNewId();
            // Arrange
            var contact1 = new ContactDto { Name = "Test1", UserId = ObjectId.GenerateNewId(), ContactListId = contactListId, ChatId = ObjectId.GenerateNewId() };
            var contact2 = new ContactDto { Name = "Test2", UserId = ObjectId.GenerateNewId(), ContactListId = contactListId, ChatId = ObjectId.GenerateNewId() };
            var contact3 = new ContactDto { Name = "Test2", UserId = ObjectId.GenerateNewId(), ContactListId = contactListId, ChatId = ObjectId.GenerateNewId() };
            await _repo.CreateContactAsync(contact1);
            await _repo.CreateContactAsync(contact2);
            await _repo.CreateContactAsync(contact3);

            // Action
            var contacts = await _repo.GetContactsByContactListIdAsync(contactListId);

            // Assert
            Assert.That(contact1.Name, Is.EqualTo(contacts.First(x => x.Id == contact1.Id).Name));
            Assert.That(contact2.Name, Is.EqualTo(contacts.First(x => x.Id == contact2.Id).Name));
            Assert.That(contact3.Name, Is.EqualTo(contacts.First(x => x.Id == contact3.Id).Name));
        }

        [Test]
        public async Task CreateContactAsync_WhenContactAlreadyExists_ShouldEnterExistingContact()
        {
            // Arrange
            var contact = new ContactDto
            {
                Name = "Test",
                UserId = ObjectId.GenerateNewId(),
                ContactListId = ObjectId.GenerateNewId(),
                ChatId = ObjectId.GenerateNewId()
            };
            await _repo.CreateContactAsync(contact);
            var duplicate = new ContactDto { Name = "New Name", UserId = contact.UserId, ContactListId = contact.ContactListId, ChatId = contact.ChatId };

            // Act
            await _repo.CreateContactAsync(duplicate);

            // Assert
            Assert.That(duplicate.Id, Is.EqualTo(contact.Id));
        }

        [Test]
        public async Task DeleteContactsByChat_ByContactListAndChat_ShouldDeleteOnlyThisChatContact()
        {
            // Arrange
            var contactListId = ObjectId.GenerateNewId();
            var chatId = ObjectId.GenerateNewId();
            var contact = new ContactDto { Name = "Deleted", UserId = ObjectId.GenerateNewId(), ContactListId = contactListId, ChatId = chatId };
            var otherChatContact = new ContactDto { Name = "Other chat", UserId = ObjectId.GenerateNewId(), ContactListId = contactListId, ChatId = ObjectId.GenerateNewId() };
            // Контакт собеседника: тот же чат, но в его собственном списке контактов
            var otherListContact = new ContactDto { Name = "Other list", UserId = ObjectId.GenerateNewId(), ContactListId = ObjectId.GenerateNewId(), ChatId = chatId };
            await _repo.CreateContactAsync(contact);
            await _repo.CreateContactAsync(otherChatContact);
            await _repo.CreateContactAsync(otherListContact);

            // Action
            await _repo.DeleteContactsByChatAsync(contactListId, chatId);

            // Assert
            Assert.That(await _repo.GetContactByObjectIdAsync(contactListId, contact.Id), Is.Null);
            Assert.That(await _repo.GetContactByObjectIdAsync(contactListId, otherChatContact.Id), Is.Not.Null);
            Assert.That(await _repo.GetContactByObjectIdAsync(otherListContact.ContactListId, otherListContact.Id), Is.Not.Null);
        }

        [Test]
        public async Task CreateContactAsync_WhenContactWasDeleted_ShouldRestoreContact()
        {
            // Arrange
            var contact = new ContactDto { Name = "Test", UserId = ObjectId.GenerateNewId(), ContactListId = ObjectId.GenerateNewId(), ChatId = ObjectId.GenerateNewId() };
            await _repo.CreateContactAsync(contact);
            await _repo.DeleteContactsByChatAsync(contact.ContactListId, contact.ChatId);
            var addedAgain = new ContactDto { Name = "Added again", UserId = contact.UserId, ContactListId = contact.ContactListId, ChatId = contact.ChatId };

            // Action
            await _repo.CreateContactAsync(addedAgain);

            // Assert
            var restored = await _repo.GetContactByObjectIdAsync(contact.ContactListId, contact.Id);
            Assert.That(addedAgain.Id, Is.EqualTo(contact.Id));
            Assert.That(restored, Is.Not.Null);
            Assert.That(restored.Name, Is.EqualTo(addedAgain.Name));
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _client.Dispose();
            _runner.Dispose();
        }
    }
}
