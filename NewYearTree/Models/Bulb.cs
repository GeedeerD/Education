namespace NewYearTree;

/// <summary>
/// Одна лампочка гирлянды. Координаты — в «пространстве ёлки» (см. <see cref="TreeGeometry"/>).
/// </summary>
public class Bulb
{
    public Bulb(float x, float y, int tier, Color baseColor)
    {
        X = x;
        Y = y;
        Tier = tier;
        BaseColor = baseColor;
        Color = baseColor;
    }

    public float X { get; }
    public float Y { get; }

    /// <summary>Номер яруса, на котором висит лампочка (0 — верхний).</summary>
    public int Tier { get; }

    /// <summary>Собственный цвет лампочки.</summary>
    public Color BaseColor { get; }

    /// <summary>Цвет, которым лампочка горит сейчас (в режиме «случайные цвета» меняется).</summary>
    public Color Color { get; set; }

    public bool IsLit { get; set; }
}
