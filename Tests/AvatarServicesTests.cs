using DataBase;
using DataBase.Models;
using fiwe.Services;
using Mongo2Go;
using MongoDB.Bson;
using MongoDB.Driver;
using NUnit.Framework;

namespace Tests
{
    /// <summary>Аватары на уровне сервисов: UserService (ставит/читает аватар) и ImageService (чья картинка).</summary>
    public class AvatarServicesTests
    {
        private MongoDbRunner _runner;
        private MongoClient _client;
        private UserRepository _userRepository;
        private ImageRepository _imageRepository;
        private UserService _userService;
        private ImageService _imageService;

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
            _imageRepository = new ImageRepository(database);
            _userService = new UserService(_userRepository);
            _imageService = new ImageService(_imageRepository);
        }

        private async Task<ObjectId> SaveImageAsync(ObjectId uploadedBy)
        {
            byte[] data = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            return await _imageRepository.SaveImageAsync(new ImageModelDto
            {
                UploadedByUserObjectId = uploadedBy,
                FileName = "avatar.png",
                ContentType = "image/png",
                Data = data,
                SizeInBytes = data.Length,
                UploadedAt = DateTime.UtcNow
            });
        }

        [Test]
        public async Task SetAvatar_ByImageId_ShouldReturnDownloadUrl()
        {
            // Arrange
            var userId = await _userRepository.CreateUserAsync("user@mail.com", "test", "User");
            var imageId = await SaveImageAsync(userId);

            // Action
            await _userService.SetAvatarAsync(userId.ToString(), imageId.ToString());

            // Assert
            Assert.That(await _userService.GetAvatarUrlAsync(userId.ToString()), Is.EqualTo($"Images/{imageId}/Download"));
        }

        [Test]
        public async Task SetAvatar_ToNull_ShouldRemoveAvatar()
        {
            // Arrange
            var userId = await _userRepository.CreateUserAsync("user@mail.com", "test", "User");
            await _userService.SetAvatarAsync(userId.ToString(), (await SaveImageAsync(userId)).ToString());

            // Action
            await _userService.SetAvatarAsync(userId.ToString(), null);

            // Assert
            Assert.That(await _userService.GetAvatarUrlAsync(userId.ToString()), Is.Null);
        }

        [TestCase("")]
        [TestCase("not-an-object-id")]
        [TestCase("000000000000000000000000")]
        public async Task GetAvatarUrl_ByInvalidUserId_ShouldReturnNull(string userId)
        {
            // Action
            var result = await _userService.GetAvatarUrlAsync(userId);

            // Assert
            Assert.That(result, Is.Null);
        }

        [Test]
        public async Task IsUploadedBy_ByOwner_ShouldReturnTrue()
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            var imageId = await SaveImageAsync(userId);

            // Action
            var result = await _imageService.IsUploadedByAsync(imageId.ToString(), userId.ToString());

            // Assert
            Assert.That(result, Is.True);
        }

        [Test]
        public async Task IsUploadedBy_ByAnotherUser_ShouldReturnFalse()
        {
            // Arrange — чужую картинку поставить аватаром нельзя (Users/SetAvatar вернёт 403)
            var imageId = await SaveImageAsync(ObjectId.GenerateNewId());

            // Action
            var result = await _imageService.IsUploadedByAsync(imageId.ToString(), ObjectId.GenerateNewId().ToString());

            // Assert
            Assert.That(result, Is.False);
        }

        [TestCase("")]
        [TestCase("not-an-object-id")]
        public async Task IsUploadedBy_ByInvalidImageId_ShouldReturnFalse(string imageId)
        {
            // Arrange
            var userId = ObjectId.GenerateNewId();
            await SaveImageAsync(userId);

            // Action
            var result = await _imageService.IsUploadedByAsync(imageId, userId.ToString());

            // Assert
            Assert.That(result, Is.False);
        }

        [TestCase("")]
        [TestCase("not-an-object-id")]
        public async Task IsUploadedBy_ByInvalidUserId_ShouldReturnFalse(string userId)
        {
            // Arrange
            var imageId = await SaveImageAsync(ObjectId.GenerateNewId());

            // Action
            var result = await _imageService.IsUploadedByAsync(imageId.ToString(), userId);

            // Assert
            Assert.That(result, Is.False);
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _client.Dispose();
            _runner.Dispose();
        }
    }
}
