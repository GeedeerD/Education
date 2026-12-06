using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Media.Imaging;
using FiweClient.Services.Api;
using SkiaSharp;

namespace FiweClient.Services.Avatars;

/// <summary>
/// Аватары пользователей (issue #42): скачивание с кэшем и подготовка своей фотографии к загрузке.
/// Аватары — публичные картинки на сервере (как и вложения), поэтому не шифруются.
/// </summary>
public interface IAvatarService
{
    /// <summary>Картинка аватара по относительному URL от сервера; null — URL пустой или скачать не удалось.</summary>
    Task<Bitmap?> GetAsync(string? avatarUrl);

    /// <summary>Положить уже известную картинку в кэш (свой новый аватар — чтобы не скачивать его заново).</summary>
    void Put(string avatarUrl, Bitmap bitmap);
}

public class AvatarService : IAvatarService
{
    /// <summary>Сторона квадратного аватара в пикселях: хватает для 64px на экранах с плотностью 3x и весит немного.</summary>
    public const int AvatarSize = 320;

    private readonly IImageApiService _imageApi;

    // Кэшируем задачу, а не результат: несколько строк списка с одним аватаром не скачают его по нескольку раз
    private readonly ConcurrentDictionary<string, Task<Bitmap?>> _cache = new();

    public AvatarService(IImageApiService imageApi) => _imageApi = imageApi;

    public Task<Bitmap?> GetAsync(string? avatarUrl)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl))
            return Task.FromResult<Bitmap?>(null);

        return _cache.GetOrAdd(avatarUrl, DownloadAsync);
    }

    public void Put(string avatarUrl, Bitmap bitmap) => _cache[avatarUrl] = Task.FromResult<Bitmap?>(bitmap);

    private async Task<Bitmap?> DownloadAsync(string avatarUrl)
    {
        try
        {
            var bytes = await _imageApi.DownloadByUrlAsync(avatarUrl);
            using var ms = new MemoryStream(bytes);
            return Bitmap.DecodeToWidth(ms, AvatarSize);
        }
        catch
        {
            // Не скачалось (нет сети, картинку удалили) — показываем инициалы и попробуем в следующий раз
            _cache.TryRemove(avatarUrl, out _);
            return null;
        }
    }

    /// <summary>
    /// Обрезает фото по центру до квадрата и уменьшает до <see cref="AvatarSize"/>×<see cref="AvatarSize"/> PNG.
    /// Так на сервер уходит ~100 КБ вместо многомегабайтного снимка с камеры.
    /// Учитывает поворот из EXIF: Avalonia его не применяет, и снимки с телефона иначе ложились бы на бок.
    /// Вызывать из UI-потока (рисование через RenderTargetBitmap).
    /// </summary>
    public static (byte[] Png, Bitmap Preview) PrepareForUpload(byte[] sourceImage)
    {
        var (width, height, origin) = ReadImageInfo(sourceImage);

        // Сразу декодируем уменьшенную копию (короткая сторона ≈ AvatarSize): снимок с камеры
        // целиком — это десятки мегабайт в памяти и заметная пауза UI-потока
        using var input = new MemoryStream(sourceImage);
        var shortSide = Math.Min(width, height);
        using var original = shortSide > AvatarSize
            ? Bitmap.DecodeToWidth(input, (int)Math.Ceiling((double)width * AvatarSize / shortSide), BitmapInterpolationMode.HighQuality)
            : new Bitmap(input);

        var side = Math.Min(original.Size.Width, original.Size.Height);
        var sourceRect = new Rect(
            (original.Size.Width - side) / 2,
            (original.Size.Height - side) / 2,
            side,
            side);

        var target = new RenderTargetBitmap(new PixelSize(AvatarSize, AvatarSize), new Vector(96, 96));
        using (var context = target.CreateDrawingContext())
        // Центральный квадрат при повороте остаётся центральным, поэтому режем как есть, а поворачиваем при рисовании
        using (context.PushTransform(GetOrientationTransform(origin, AvatarSize)))
            context.DrawImage(original, sourceRect, new Rect(0, 0, AvatarSize, AvatarSize));

        using var output = new MemoryStream();
        target.Save(output);
        return (output.ToArray(), target);
    }

    /// <summary>Размер снимка в файле и ориентация из EXIF; (0, 0) — формат не распознан, декодируем как есть.</summary>
    private static (int Width, int Height, SKEncodedOrigin Origin) ReadImageInfo(byte[] image)
    {
        using var data = SKData.CreateCopy(image);
        using var codec = SKCodec.Create(data);
        return codec is null
            ? (0, 0, SKEncodedOrigin.TopLeft)
            : (codec.Info.Width, codec.Info.Height, codec.EncodedOrigin);
    }

    /// <summary>
    /// Поворот/отражение вокруг центра квадрата со стороной <paramref name="side"/>, которое ставит снимок
    /// так, как его показывают просмотрщики. Матрицы Avalonia применяются слева направо: A * B — сначала A, потом B.
    /// </summary>
    private static Matrix GetOrientationTransform(SKEncodedOrigin origin, double side)
    {
        var turn = origin switch
        {
            SKEncodedOrigin.TopRight => Matrix.CreateScale(-1, 1),                                           // отражение по горизонтали
            SKEncodedOrigin.BottomRight => Matrix.CreateRotation(Math.PI),                                  // 180°
            SKEncodedOrigin.BottomLeft => Matrix.CreateScale(1, -1),                                         // отражение по вертикали
            SKEncodedOrigin.LeftTop => Matrix.CreateRotation(Math.PI / 2) * Matrix.CreateScale(-1, 1),       // транспонирование
            SKEncodedOrigin.RightTop => Matrix.CreateRotation(Math.PI / 2),                                 // 90° по часовой (обычный «портрет» с камеры)
            SKEncodedOrigin.RightBottom => Matrix.CreateRotation(Math.PI / 2) * Matrix.CreateScale(1, -1),   // поперечное отражение
            SKEncodedOrigin.LeftBottom => Matrix.CreateRotation(-Math.PI / 2),                              // 90° против часовой
            _ => Matrix.Identity,
        };

        var center = side / 2;
        return Matrix.CreateTranslation(-center, -center) * turn * Matrix.CreateTranslation(center, center);
    }
}
