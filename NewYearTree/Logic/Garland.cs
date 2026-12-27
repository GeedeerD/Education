namespace NewYearTree;

public enum GarlandMode
{
    /// <summary>Все лампочки мигают одновременно.</summary>
    AllBlink,

    /// <summary>По гирлянде бежит один огонёк.</summary>
    RunningLight,

    /// <summary>Все лампочки горят, каждый шаг меняя цвет на случайный.</summary>
    RandomColors,
}

/// <summary>
/// Гирлянда: список лампочек и правила, по которым они зажигаются.
/// Сама гирлянда ничего не рисует и не знает про таймер: страница вызывает <see cref="Tick"/>
/// с выбранной скоростью, а <see cref="TreeDrawable"/> рисует лампочки по их состоянию.
/// </summary>
public class Garland
{
    public static readonly Color[] BulbColors =
    [
        Color.FromArgb("#FF3B30"), // красный
        Color.FromArgb("#FFD60A"), // жёлтый
        Color.FromArgb("#0A84FF"), // синий
        Color.FromArgb("#30D158"), // зелёный
        Color.FromArgb("#FF9F0A"), // оранжевый
        Color.FromArgb("#FF2DD1"), // малиновый
    ];

    int _step;

    public Garland(List<Bulb> bulbs)
    {
        Bulbs = bulbs;
    }

    public List<Bulb> Bulbs { get; }

    public bool IsOn { get; private set; }

    public GarlandMode Mode { get; set; } = GarlandMode.AllBlink;

    public void TurnOn()
    {
        IsOn = true;
        _step = 0;
        Tick(); // сразу показываем первый шаг, не дожидаясь таймера
    }

    public void TurnOff()
    {
        IsOn = false;
        foreach (Bulb bulb in Bulbs)
        {
            bulb.IsLit = false;
            bulb.Color = bulb.BaseColor;
        }
    }

    /// <summary>Один шаг анимации: решает, какие лампочки горят и каким цветом.</summary>
    public void Tick()
    {
        if (!IsOn || Bulbs.Count == 0)
            return;

        switch (Mode)
        {
            case GarlandMode.AllBlink:
                bool lit = _step % 2 == 0; // чётный шаг — горят все, нечётный — все погашены
                foreach (Bulb bulb in Bulbs)
                {
                    bulb.IsLit = lit;
                    bulb.Color = bulb.BaseColor;
                }
                break;

            case GarlandMode.RunningLight:
                int current = _step % Bulbs.Count; // номер лампочки, на которой сейчас огонёк
                for (int i = 0; i < Bulbs.Count; i++)
                {
                    Bulbs[i].IsLit = i == current;
                    Bulbs[i].Color = Bulbs[i].BaseColor;
                }
                break;

            case GarlandMode.RandomColors:
                foreach (Bulb bulb in Bulbs)
                {
                    bulb.IsLit = true;
                    bulb.Color = BulbColors[Random.Shared.Next(BulbColors.Length)];
                }
                break;
        }

        _step++;
    }
}
