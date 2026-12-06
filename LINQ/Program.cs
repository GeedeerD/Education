using LINQ;
using LINQ.Games;
using LINQ.TwoDShapes;

internal class Program
{
    private static void Main(string[] args)
    {
        var games = new List<Game>
        {
            new Game("Звёздный Патруль",    "Шутер",     8.5, 1200),
            new Game("Ферма Мечты",         "Симулятор", 7.2, 0),
            new Game("Тайны Подземелья",    "RPG",       9.1, 1500),
            new Game("Кубический Мир",      "Песочница", 8.8, 900),
            new Game("Гонки Ночного Города","Гонки",     6.9, 600),
            new Game("Драконья Сага",       "RPG",       9.4, 2000),
            new Game("Футбол Лига",         "Спорт",     7.8, 0),
        };

        // where
        var rpg = games.Where(g => g.Genre == "RPG");

        // select
        var names = games.Select(g => g.Name);

        // ordering
        var cheapFirst = games.OrderByDescending(g => g.Price);
        
        
        // Count, Sum, Average, Max — подсчёты
        int count = games.Count();                 // 7
        int total = games.Sum(g => g.Price);       // 6200
        double avg = games.Average(g => g.Rating);
        double best = games.Max(g => g.Rating);    // 9.4

        var firstFree = games.FirstOrDefault(g => g.Price == 0);

        var topNames = games.Where(g => g.Rating > 8)
                    .OrderByDescending(g => g.Rating)
                    .Select(g => g.Name);
    }




    private static void Test(string[] args)
    {
        var list = new List<Shape>();
        var testList1 = new List<Shape>();

        list.Add(new Circle());
        list.Add(new Rectandle());
        list.Add(new Ellipse());
        list.Add(new Square());

        foreach(var shape in list)
        {
            Console.WriteLine(shape);
            if (shape.ToString()!.StartsWith("C"))
            {
                testList1.Add(shape);
            }
        }

        var testList2 = from sh in list
                     where sh.ToString()!.StartsWith("C")
                     orderby sh
                     select sh;


        var testList3 = list.Where(sh => sh.ToString()!.StartsWith("C"));
    }
}