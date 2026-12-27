using System.Text.Json;
using System.Text.Json.Serialization;

namespace NewYearTree;

/// <summary>
/// Сохраняет игрушки в файл toys.json и загружает их при следующем запуске.
/// Файл лежит в папке данных приложения (FileSystem.AppDataDirectory) — своей на каждой платформе.
/// </summary>
public static class ToyStorage
{
    public static string FilePath => Path.Combine(FileSystem.AppDataDirectory, "toys.json");

    public static List<Toy> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return [];

            string json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize(json, ToyJsonContext.Default.ListToy) ?? [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Файл повреждён или недоступен — начинаем с пустой ёлки, а не падаем.
            return [];
        }
    }

    /// <returns>true, если файл записан.</returns>
    public static bool Save(List<Toy> toys)
    {
        try
        {
            string json = JsonSerializer.Serialize(toys, ToyJsonContext.Default.ListToy);
            File.WriteAllText(FilePath, json);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

/// <summary>
/// Описание JSON-формата, которое генерируется при компиляции.
/// Нужно, чтобы сохранение работало и в Release-сборке для Android/iOS,
/// где «обычная» сериализация через рефлексию отключена ради уменьшения размера приложения.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(List<Toy>))]
internal partial class ToyJsonContext : JsonSerializerContext
{
}
