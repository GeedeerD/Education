using DataBase.Models;
using MongoDB.Bson;

namespace DataBase.Interfaces
{
    public interface IImageRepository
    {
        Task<ObjectId> SaveImageAsync(ImageModelDto image);
        Task<ImageModelDto?> GetImageByIdAsync(ObjectId imageId);

        /// <summary>Есть ли изображение с таким id, загруженное этим пользователем (сами байты не читаются).</summary>
        Task<bool> IsUploadedByAsync(ObjectId imageId, ObjectId userId);
    }
}
