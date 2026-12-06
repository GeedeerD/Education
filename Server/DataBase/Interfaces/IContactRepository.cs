using DataBase.Models;
using MongoDB.Bson;

namespace DataBase.Interfaces
{
    public interface IContactRepository
    {
        Task CreateContactAsync(ContactDto contact);
        Task UpdateContactAsync(ContactDto contact);
        Task DeleteContactAsync(ContactDto contact);

        /// <summary>Помечает удалёнными контакты из списка contactListId, которые ведут в чат chatId.</summary>
        Task DeleteContactsByChatAsync(ObjectId contactListId, ObjectId chatId);
        Task<ContactDto> GetContactByObjectIdAsync(ObjectId contactListId, ObjectId contactId);
        Task<IEnumerable<ContactDto>> GetContactsByContactListIdAsync(ObjectId contactListId);
    }
}
