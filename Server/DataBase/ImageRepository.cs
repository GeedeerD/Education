using Configurations;
using DataBase.Interfaces;
using DataBase.Models;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace DataBase
{
    public class ImageRepository : IImageRepository
    {
        private readonly IMongoCollection<ImageModelDto> _images;

        public ImageRepository(IOptions<MongoDbSettings> mongoDbSettings)
        {
            var client = new MongoClient(mongoDbSettings.Value.ConnectionString);
            var db = client.GetDatabase(mongoDbSettings.Value.DatabaseName);
            _images = db.GetCollection<ImageModelDto>("Images");
        }

        public ImageRepository(IMongoDatabase db)
        {
            _images = db.GetCollection<ImageModelDto>("Images");
        }

        public async Task<ObjectId> SaveImageAsync(ImageModelDto image)
        {
            await _images.InsertOneAsync(image);
            return image.ObjectId;
        }

        public async Task<ImageModelDto?> GetImageByIdAsync(ObjectId imageId)
        {
            return await _images.Find(x => x.ObjectId == imageId).FirstOrDefaultAsync();
        }

        public async Task<bool> IsUploadedByAsync(ObjectId imageId, ObjectId userId)
        {
            // Считаем, а не читаем документ: в нём лежит сама картинка (до 10 МБ)
            var count = await _images.CountDocumentsAsync(
                x => x.ObjectId == imageId && x.UploadedByUserObjectId == userId,
                new CountOptions { Limit = 1 });
            return count > 0;
        }
    }
}
