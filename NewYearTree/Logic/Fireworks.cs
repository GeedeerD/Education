namespace NewYearTree;

/// <summary>Частица салюта: искра после взрыва ракеты.</summary>
public class Particle
{
    public float X { get; set; }
    public float Y { get; set; }
    public float SpeedX { get; set; }
    public float SpeedY { get; set; }

    /// <summary>1 — только появилась, 0 — погасла.</summary>
    public float Life { get; set; } = 1f;

    public Color Color { get; set; } = Colors.White;
}

/// <summary>Ракета: летит вверх и взрывается на заданной высоте.</summary>
public class Rocket : Particle
{
    public float ExplodeAtY { get; set; }
}

/// <summary>
/// Салют. Координаты — в пикселях всего холста (небо шире ёлки).
/// Страница вызывает <see cref="Launch"/> и <see cref="Update"/> по таймеру.
/// </summary>
public class Fireworks
{
    const float FlightTime = 1.1f;   // сколько секунд ракета летит до взрыва
    const float SparkLifetime = 1.6f; // сколько секунд живёт искра
    const int SparksPerRocket = 60;

    static readonly Color[] SparkColors =
    [
        Color.FromArgb("#FF5252"), Color.FromArgb("#FFD740"), Color.FromArgb("#69F0AE"),
        Color.FromArgb("#40C4FF"), Color.FromArgb("#E040FB"), Color.FromArgb("#FFFFFF"),
    ];

    readonly List<Rocket> _rockets = [];
    readonly List<Particle> _sparks = [];

    // Зависят от размера холста, чтобы салют выглядел одинаково на телефоне и на большом мониторе.
    float _gravity = 60f;
    float _sparkSpeed = 150f;

    public IReadOnlyList<Rocket> Rockets => _rockets;
    public IReadOnlyList<Particle> Sparks => _sparks;

    /// <summary>Есть ли ещё что рисовать.</summary>
    public bool IsActive => _rockets.Count > 0 || _sparks.Count > 0;

    public void Launch(float width, float height)
    {
        if (width <= 0 || height <= 0)
            return;

        float size = Math.Min(width, height);
        _gravity = size * 0.12f;
        _sparkSpeed = size * 0.35f;

        float startX = width * (0.1f + 0.8f * Random.Shared.NextSingle());
        float explodeY = height * (0.08f + 0.3f * Random.Shared.NextSingle());

        _rockets.Add(new Rocket
        {
            X = startX,
            Y = height,
            SpeedX = (Random.Shared.NextSingle() - 0.5f) * width * 0.1f,
            SpeedY = -(height - explodeY) / FlightTime,
            ExplodeAtY = explodeY,
            Color = RandomColor(),
        });
    }

    /// <summary>Сдвигает все частицы на dt секунд вперёд.</summary>
    public void Update(float dt)
    {
        // Идём с конца списка, чтобы можно было удалять элементы прямо в цикле.
        for (int i = _rockets.Count - 1; i >= 0; i--)
        {
            Rocket rocket = _rockets[i];
            rocket.X += rocket.SpeedX * dt;
            rocket.Y += rocket.SpeedY * dt;

            if (rocket.Y <= rocket.ExplodeAtY)
            {
                Explode(rocket);
                _rockets.RemoveAt(i);
            }
        }

        float drag = 1f - 0.6f * dt; // сопротивление воздуха
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            Particle spark = _sparks[i];
            spark.SpeedY += _gravity * dt;
            spark.SpeedX *= drag;
            spark.SpeedY *= drag;
            spark.X += spark.SpeedX * dt;
            spark.Y += spark.SpeedY * dt;
            spark.Life -= dt / SparkLifetime;

            if (spark.Life <= 0)
                _sparks.RemoveAt(i);
        }
    }

    void Explode(Rocket rocket)
    {
        bool multicolor = Random.Shared.Next(3) == 0; // каждая третья ракета — разноцветная

        for (int k = 0; k < SparksPerRocket; k++)
        {
            double angle = 2 * Math.PI * k / SparksPerRocket; // искры разлетаются по кругу
            float speed = _sparkSpeed * (0.5f + 0.5f * Random.Shared.NextSingle());

            _sparks.Add(new Particle
            {
                X = rocket.X,
                Y = rocket.Y,
                SpeedX = (float)Math.Cos(angle) * speed,
                SpeedY = (float)Math.Sin(angle) * speed,
                Color = multicolor ? RandomColor() : rocket.Color,
            });
        }
    }

    static Color RandomColor() => SparkColors[Random.Shared.Next(SparkColors.Length)];
}
