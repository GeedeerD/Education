namespace NewYearTree;

/// <summary>
/// Игрушка на ёлке. Хранится в файле, поэтому только простые свойства:
/// координаты в «пространстве ёлки» и цвет строкой вида "#E53935".
/// </summary>
public class Toy
{
    public float X { get; set; }
    public float Y { get; set; }
    public string ColorHex { get; set; } = "#E53935";
}
