using Configurations;
using DataBase.Interfaces;
using DataBase.Models;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace DataBase
{
    public class UserRepository : IUserRepository
    {
        private readonly IMongoDatabase _db;
        private readonly IMongoCollection<UserDto> _users;

        public UserRepository(IOptions<MongoDbSettings> mongoDbSettings)
        {
            var client = new MongoClient(mongoDbSettings.Value.ConnectionString);

            _db = client.GetDatabase(mongoDbSettings.Value.DatabaseName);
            _users = _db.GetCollection<UserDto>("Users");
        }

        public UserRepository(IMongoDatabase db)
        {
            _db = db;
            _users = _db.GetCollection<UserDto>("Users");
        }
        public async Task<ObjectId> CreateUserAsync(string username, string passwordHash, string publicUserName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(publicUserName);

            var user = new UserDto
            {
                UserName = username,
                PasswordHash = passwordHash,
                PublicUserName = publicUserName,
                ContactListId = ObjectId.GenerateNewId(),
            };
            await _users.InsertOneAsync(user);
            return user.Id;
        }

        public async Task UpdateUserInfoAsync(ObjectId userId, string phoneNumber, string email, string publicUserName)
        {
            var update = Builders<UserDto>.Update.Combine();
            if (!string.IsNullOrWhiteSpace(phoneNumber))
            {
                update = update.Set(u => u.PhoneNumber, phoneNumber);
            }

            if (!string.IsNullOrWhiteSpace(email))
            {
                update = update.Set(u => u.Email, email);
            }

            if (!string.IsNullOrWhiteSpace(publicUserName))
            {
                var existsUser = await _users.Find(u => u.PublicUserName == publicUserName && u.Id != userId).FirstOrDefaultAsync();
                if (existsUser != null)
                {
                    throw new Exception("User with public user name already exists");
                }

                update = update.Set(u => u.PublicUserName, publicUserName);
            }

            var user = await _users.FindOneAndUpdateAsync(x => x.Id == userId, update);
        }

        public async Task<UserDto?> GetByUsernameAsync(string username)
        {
            return await _users.Find(u => u.UserName == username).FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<UserSearchResultDto>> SearchByPublicUserNameAsync(string publicUserName)
        {
            if (string.IsNullOrWhiteSpace(publicUserName))
            {
                return Enumerable.Empty<UserSearchResultDto>();
            }
            var users = await _users.Find(u => u.PublicUserName == publicUserName).ToListAsync();
            return users.Select(UserSearchResultDto.WrapModel);
        }

        public async Task<IEnumerable<UserSearchResultDto>> SearchByPhoneAsync(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone))
            {
                return Enumerable.Empty<UserSearchResultDto>();
            }

            var users = await _users.Find(u => u.PhoneNumber == phone).ToListAsync();
            return users.Select(UserSearchResultDto.WrapModel);
        }

        public async Task<IEnumerable<UserSearchResultDto>> SearchByEmailAsync(string email)
        {
            if(string.IsNullOrWhiteSpace(email))
            {
                return Enumerable.Empty<UserSearchResultDto>();
            }


            var users = await _users.Find(u => u.Email == email).ToListAsync();
            return users.Select(UserSearchResultDto.WrapModel);
        }

        public async Task<ObjectId> GetContactListIdAsync(ObjectId userId)
        {
            var user = await _users.Find(u => u.Id == userId).FirstAsync();
            return user.ContactListId;
        }

        public async Task SetUserPublicKeyAsync(ObjectId userId, string publicKey)
        {
            var update = Builders<UserDto>.Update.Set(u => u.PublicKey, publicKey);
            var user = await _users.FindOneAndUpdateAsync(x => x.Id == userId, update);
        }

        public async Task<string> GetUserPublicKeyAsync(ObjectId userId)
        {
            var user = await _users.Find(u => u.Id == userId).FirstAsync();
            return user.PublicKey;
        }

        public async Task<string> GetUserPublicNameByUserIdAsync(ObjectId userId)
        {
            var user = await _users.Find(u => u.Id == userId).FirstAsync();
            return user.PublicUserName;
        }

        public async Task SetAvatarUrlAsync(ObjectId userId, string? avatarUrl)
        {
            // У старых пользователей AvatarUrls в базе равен null, а $push в null-поле падает —
            // поэтому собираем новый список сами и перезаписываем поле целиком.
            List<string> avatars = [];
            if (avatarUrl != null)
            {
                var user = await _users.Find(u => u.Id == userId).FirstAsync();
                avatars = user.AvatarUrls?.Where(a => !string.IsNullOrEmpty(a)).ToList() ?? [];
                avatars.Add(avatarUrl);
            }

            var update = Builders<UserDto>.Update.Set(u => u.AvatarUrls, avatars);
            await _users.UpdateOneAsync(u => u.Id == userId, update);
        }

        public async Task<string?> GetAvatarUrlAsync(ObjectId userId)
        {
            var user = await _users.Find(u => u.Id == userId).FirstOrDefaultAsync();
            return user?.AvatarUrls?.LastOrDefault(a => !string.IsNullOrEmpty(a));
        }

        public async Task<IReadOnlyDictionary<ObjectId, UserSearchResultDto>> GetUserSummariesAsync(IEnumerable<ObjectId> userIds)
        {
            var ids = userIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new Dictionary<ObjectId, UserSearchResultDto>();
            }

            var users = await _users.Find(u => ids.Contains(u.Id)).ToListAsync();
            return users.ToDictionary(u => u.Id, UserSearchResultDto.WrapModel);
        }
    }
}
