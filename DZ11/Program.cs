using System;
using System.Collections.Generic;
using System.Linq;

class Movie
{
    public string Name;
    public string Genre;
    public int Year;
}

class Program
{
    static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        List<Movie> movies = new List<Movie>
        {
            new Movie { Name = "Матрица", Genre = "Фантастика", Year = 1999 },
            new Movie { Name = "Начало", Genre = "Фантастика", Year = 2010 },
            new Movie { Name = "Назад в Будущее", Genre = "Фантастика", Year = 1997 },
            new Movie { Name = "Шрек", Genre = "Мультик", Year = 2001 },
            new Movie { Name = "Такси", Genre = "Комедия", Year = 1998 },
            new Movie { Name = "Аватар", Genre = "Фантастика", Year = 2009 }
        };

        var newMovies = movies.Where(m => m.Year > 2000);
        Console.WriteLine("Фильмы после двухтысячныго года выпуска");
        foreach (var m in newMovies)
            Console.WriteLine(m.Name);

        var byYear = movies.OrderBy(m => m.Year);
        Console.WriteLine("\nПо году");
        foreach (var m in byYear)
            Console.WriteLine($"{m.Year} {m.Name}");

        int sciFiCount = movies.Count(m => m.Genre == "Фантастика");
        Console.WriteLine($"\nФильмов фантастики: {sciFiCount}");

        bool hasComedy = movies.Any(m => m.Genre == "Комедия");
        Console.WriteLine($"\nЕсть комедии {hasComedy}");

        
    }
}