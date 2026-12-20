using System;
using System.Text.Unicode;

public class Program
{
    static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        
        int waterinpool = 500;
        int wateroutpool = 100;
        Console.WriteLine($"Сколько литров воды в час добавляется в бассейн с учетом утечки - {waterinpool - wateroutpool} литров");

        int time = 10000 / 2 / (waterinpool - wateroutpool);
        Console.WriteLine($"Сколько времени понадобится, чтобы пустой бассейн наполнистся на половину - {time} часов");
        int waterout = time * wateroutpool;
        Console.WriteLine($"Сколько литров воды вытечет за это время - {waterout} литров");

        int wateroutpool2 = 200;
        int time2 = 10000 / 2 / (waterinpool - wateroutpool2);
        Console.WriteLine($"После того как утечка увеличилась время наполнения 2 половины {time2} часов");
    }
}