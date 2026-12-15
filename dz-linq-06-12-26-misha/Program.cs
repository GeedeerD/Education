using System;
using System.Collections.Generic;
using System.Linq;

record Song(string Title, string Artist, int Year, int DurationSeconds);

class Program
{
    static void Main()
    {
        List<Song> playlist = new()
        {
            new("Animal I Have Become", "Three Days Grace", 2006, 231),
            new("Nookie", "Limp Bizkit", 1999, 289),
            new("Song 2", "Blur", 1997, 122),
            new("Y'All Want a Single", "Korn", 2003, 198),
            new("Faint", "Linkin Park", 2003, 162),
            new("Toxicity", "System of a Down", 2001, 219)
        };
        var modernTracks = playlist.Where(s => s.Year >= 2003);
        var shortTracksFormatted = playlist
            .Where(s => s.DurationSeconds < 240)
            .OrderBy(s => s.DurationSeconds)
            .Select(s => $"{s.Artist} — {s.Title} ({s.DurationSeconds} сек.)");
        var longestTrack = playlist
            .OrderByDescending(s => s.DurationSeconds)
            .First();
        var countByYear = playlist
            .GroupBy(s => s.Year)
            .Select(g => new { Year = g.Key, Count = g.Count() });
       int totalDuration = playlist.Sum(s => s.DurationSeconds);
        Console.WriteLine("Треки с 2003 года и новее:");
        foreach (var s in modernTracks)
            Console.WriteLine($"  - {s.Artist} — {s.Title} ({s.Year})");

        Console.WriteLine("\nТреки короче 4 минут (по возрастанию длительности):");
        foreach (var line in shortTracksFormatted)
            Console.WriteLine($"  - {line}");

        Console.WriteLine($"\nСамый длинный трек: {longestTrack.Artist} — {longestTrack.Title} ({longestTrack.DurationSeconds} сек.)");

        Console.WriteLine("\nКоличество треков по годам:");
        foreach (var item in countByYear)
            Console.WriteLine($"  - {item.Year}: {item.Count}");

        Console.WriteLine($"\nОбщая длительность плейлиста: {totalDuration} сек. ({totalDuration / 60} мин. {totalDuration % 60} сек.)");
    }
}