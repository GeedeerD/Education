using System;

class Program
{
    static void Main()
    {
        const double v = 1200.0;
        const double t1 = 2.0, t2 = 3.0, t3 = 6.0;

        double r1H = v / t1, r2H = v / t2, r3H = v / t3;
        double r1M = r1H / 60.0, r2M = r2H / 60.0, r3M = r3H / 60.0;


        Console.WriteLine($"{r1M:F2}");
        Console.WriteLine($"{r2M:F2}");
        Console.WriteLine($"{r3M:F2}");

        double allM = r1M + r2M + r3M;
        double time2M=v/allM;
        Console.WriteLine($"{time2M}");

        double filled20 = allM * 20;
        double remV = v - filled20;
        double time3M = remV / (r1M + r3M);
        Console.WriteLine($"{time3M:F2}");

        double netH = r1H + r2H - 100;
        double time4H = v/netH;
        Console.WriteLine($"{time4H:F2}");
    }
}

