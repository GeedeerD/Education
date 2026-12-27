namespace NewYearTree;

/// <summary>Один ярус ёлки — равнобедренный треугольник с вершиной сверху.</summary>
public readonly record struct Tier(float CenterX, float Top, float Bottom, float HalfWidth)
{
    /// <summary>Лежит ли точка внутри треугольника.</summary>
    public bool Contains(PointF point)
    {
        if (point.Y < Top || point.Y > Bottom)
            return false;

        // Чем ниже точка, тем шире ярус: у вершины ширина 0, у основания — 2 * HalfWidth.
        float progress = (point.Y - Top) / (Bottom - Top);
        float halfWidthHere = HalfWidth * progress;
        return Math.Abs(point.X - CenterX) <= halfWidthHere;
    }
}

/// <summary>
/// Размеры ёлки. Всё задано в своём «пространстве ёлки» 400 × 520 единиц,
/// а при рисовании масштабируется под реальный размер окна (<see cref="Fit"/>).
/// Поэтому игрушки, сохранённые в файл, остаются на своих местах при любом размере окна.
/// </summary>
public static class TreeGeometry
{
    public const float Width = 400;
    public const float Height = 520;
    public const float CenterX = Width / 2;

    public const int TierCount = 4;
    const float FirstTierTop = 70;       // вершина верхнего яруса
    const float TierHeight = 120;        // высота каждого яруса
    const float TierStep = 80;           // насколько ниже начинается следующий ярус (ярусы перекрываются)
    const float FirstTierHalfWidth = 70; // полуширина верхнего яруса
    const float HalfWidthGrowth = 35;    // насколько каждый следующий ярус шире

    public static readonly PointF StarCenter = new(CenterX, FirstTierTop - 8);
    public const float StarOuterRadius = 28;
    public const float StarInnerRadius = 12;

    static float TreeBottom => GetTier(TierCount - 1).Bottom;

    public static RectF Trunk => new(CenterX - 25, TreeBottom - 5, 50, 65);

    /// <summary>Ярус номер i (0 — верхний) вычисляется по формуле, поэтому ярусы легко рисовать в цикле.</summary>
    public static Tier GetTier(int i)
    {
        float top = FirstTierTop + i * TierStep;
        return new Tier(CenterX, top, top + TierHeight, FirstTierHalfWidth + i * HalfWidthGrowth);
    }

    /// <summary>Можно ли повесить игрушку в эту точку: она должна попасть хотя бы в один ярус.</summary>
    public static bool IsOnTree(PointF point)
    {
        for (int i = 0; i < TierCount; i++)
        {
            if (GetTier(i).Contains(point))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Лампочки гирлянды: на каждом ярусе провисающая нитка, на ярусе i — (3 + i) лампочек,
    /// всего 3 + 4 + 5 + 6 = 18. Нитки идут «змейкой», чтобы бегущий огонёк не прыгал через всю ёлку.
    /// </summary>
    public static List<Bulb> CreateBulbs()
    {
        var bulbs = new List<Bulb>();

        for (int i = 0; i < TierCount; i++)
        {
            Tier tier = GetTier(i);
            int count = 3 + i;

            for (int k = 0; k < count; k++)
            {
                float t = -1 + 2f * k / (count - 1); // от -1 (левый край) до 1 (правый)
                if (i % 2 == 1)
                    t = -t; // нечётные ярусы — справа налево

                float x = tier.CenterX + t * tier.HalfWidth * 0.62f;
                float y = tier.Bottom - 32 + 14 * (1 - t * t); // посередине нитка провисает ниже
                Color color = Garland.BulbColors[bulbs.Count % Garland.BulbColors.Length];

                bulbs.Add(new Bulb(x, y, i, color));
            }
        }

        return bulbs;
    }

    /// <summary>Масштаб и сдвиг, чтобы ёлка целиком поместилась в холст и стояла по центру.</summary>
    public static (float Scale, float OffsetX, float OffsetY) Fit(float viewWidth, float viewHeight)
    {
        float scale = Math.Min(viewWidth / Width, viewHeight / Height);
        float offsetX = (viewWidth - Width * scale) / 2;
        float offsetY = (viewHeight - Height * scale) / 2;
        return (scale, offsetX, offsetY);
    }

    /// <summary>Переводит точку клика из координат холста в «пространство ёлки».</summary>
    public static PointF ToTreeSpace(PointF viewPoint, float viewWidth, float viewHeight)
    {
        var (scale, offsetX, offsetY) = Fit(viewWidth, viewHeight);
        if (scale <= 0)
            return new PointF(-1, -1);

        return new PointF((viewPoint.X - offsetX) / scale, (viewPoint.Y - offsetY) / scale);
    }
}
