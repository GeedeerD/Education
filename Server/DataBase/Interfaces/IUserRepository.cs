using DataBase.Models;
using MongoDB.Bson;

namespace DataBase.Interfaces
{
    public interface IUserRepository
    {
        Task<ObjectId> CreateUserAsync(string username, string passwordHash, string publicUserName);
        Task UpdateUserInfoAsync(ObjectId userId, string phoneNumber, string email, string publicUserName);
        Task<UserDto?> GetByUsernameAsync(string username);
        Task<IEnumerable<UserSearchResultDto>> SearchByPublicUserNameAsync(string publicUserName);
        Task<IEnumerable<UserSearchResultDto>> SearchByPhoneAsync(string phone);
        Task<IEnumerable<UserSearchResultDto>> SearchByEmailAsync(string email);
        Task<ObjectId> GetContactListIdAsync(ObjectId userId);
        Task SetUserPublicKeyAsync(ObjectId userId, string publicKey);
        Task<string> GetUserPublicKeyAsync(ObjectId userId);
        Task<string> GetUserPublicNameByUserIdAsync(ObjectId userId);

        /// <summary>Ставит аватар (относительный URL картинки) или убирает его, если avatarUrl == null.</summary>
        Task SetAvatarUrlAsync(ObjectId userId, string? avatarUrl);

        /// <summary>Текущий аватар пользователя (последний из AvatarUrls) или null.</summary>
        Task<string?> GetAvatarUrlAsync(ObjectId userId);

        /// <summary>Публичные имена и аватары нескольких пользователей одним запросом. Ненайденных в словаре нет.</summary>
        Task<IReadOnlyDictionary<ObjectId, UserSearchResultDto>> GetUserSummariesAsync(IEnumerable<ObjectId> userIds);
    }
}
