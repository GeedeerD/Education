namespace NewYearTree;

/// <summary>
/// Рисует всю сцену на GraphicsView: небо, салют, ёлку, гирлянду, игрушки и звезду.
/// Сам ничего не меняет — только смотрит на состояние гирлянды, списка игрушек и салюта.
/// Чтобы картинка обновилась, странице достаточно вызвать TreeCanvas.Invalidate().
/// </summary>
public class TreeDrawable : IDrawable
{
    const float BulbRadius = 6;
    const float ToyRadius = 10;

    static readonly Color SkyTop = Color.FromArgb("#050A1E");
    static readonly Color SkyBottom = Color.FromArgb("#1B2A5C");
    static readonly Color Needles = Color.FromArgb("#1B6B32");
    static readonly Color NeedlesLight = Color.FromArgb("#2E8B47");
    static readonly Color NeedlesDark = Color.FromArgb("#0F4720");
    static readonly Color Wood = Color.FromArgb("#6D4C41");
    static readonly Color Snow = Color.FromArgb("#E3ECFA");
    static readonly Color Gold = Color.FromArgb("#FFD54F");
    static readonly Color GoldDark = Color.FromArgb("#FF8F00");

    readonly Garland _garland;
    readonly List<Toy> _toys;
    readonly Fireworks _fireworks;
    readonly PointF[] _skyStars;

    public TreeDrawable(Garland garland, List<Toy> toys, Fireworks fireworks)
    {
        _garland = garland;
        _toys = toys;
        _fireworks = fireworks;

        // Звёзды на небе: случайные точки в долях от размера холста (с фиксированным зерном — не «прыгают»).
        var random = new Random(2027);
        _skyStars = new PointF[60];
        for (int i = 0; i < _skyStars.Length; i++)
            _skyStars[i] = new PointF(random.NextSingle(), random.NextSingle() * 0.75f);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        DrawSky(canvas, dirtyRect);
        DrawFireworks(canvas); // салют — в координатах всего холста, позади ёлки

        // Дальше рисуем в «пространстве ёлки» 400 × 520: сдвигаем и масштабируем холст.
        var (scale, offsetX, offsetY) = TreeGeometry.Fit(dirtyRect.Width, dirtyRect.Height);
        canvas.SaveState();
        canvas.Translate(offsetX, offsetY);
        canvas.Scale(scale, scale);

        DrawSnowAndTrunk(canvas);
        DrawTiers(canvas);
        DrawGarland(canvas);
        DrawToys(canvas);
        DrawStar(canvas);

        canvas.RestoreState();
    }

    void DrawSky(ICanvas canvas, RectF rect)
    {
        canvas.SaveState();
        var gradient = new LinearGradientPaint(
            [new PaintGradientStop(0, SkyTop), new PaintGradientStop(1, SkyBottom)],
            new Point(0, 0), new Point(0, 1));
        canvas.SetFillPaint(gradient, rect);
        canvas.FillRectangle(rect);
        canvas.RestoreState();

        canvas.FillColor = Colors.White.WithAlpha(0.6f);
        foreach (PointF star in _skyStars)
            canvas.FillCircle(rect.X + star.X * rect.Width, rect.Y + star.Y * rect.Height, 1.2f);
    }

    void DrawFireworks(ICanvas canvas)
    {
        canvas.StrokeSize = 2;
        canvas.StrokeLineCap = LineCap.Round;
        foreach (Rocket rocket in _fireworks.Rockets)
        {
            // хвост ракеты — короткая линия против направления полёта
            canvas.StrokeColor = rocket.Color.WithAlpha(0.7f);
            canvas.DrawLine(rocket.X, rocket.Y, rocket.X - rocket.SpeedX * 0.06f, rocket.Y - rocket.SpeedY * 0.06f);
            canvas.FillColor = Colors.White;
            canvas.FillCircle(rocket.X, rocket.Y, 2.5f);
        }

        foreach (Particle spark in _fireworks.Sparks)
        {
            canvas.FillColor = spark.Color.WithAlpha(spark.Life); // гаснущая искра становится прозрачнее
            canvas.FillCircle(spark.X, spark.Y, 1 + 2 * spark.Life);
        }
    }

    void DrawSnowAndTrunk(ICanvas canvas)
    {
        RectF trunk = TreeGeometry.Trunk;

        canvas.FillColor = Snow;
        canvas.FillEllipse(TreeGeometry.CenterX - 190, trunk.Bottom - 18, 380, 40);

        canvas.FillColor = Wood;
        canvas.FillRoundedRectangle(trunk, 4);
    }

    void DrawTiers(ICanvas canvas)
    {
        // Ярусы рисуем в цикле снизу вверх: так верхний ярус ложится поверх нижнего.
        for (int i = TreeGeometry.TierCount - 1; i >= 0; i--)
        {
            Tier tier = TreeGeometry.GetTier(i);
            float left = tier.CenterX - tier.HalfWidth;
            float right = tier.CenterX + tier.HalfWidth;

            var triangle = new PathF();
            triangle.MoveTo(tier.CenterX, tier.Top);
            triangle.LineTo(right, tier.Bottom);
            triangle.LineTo(left, tier.Bottom);
            triangle.Close();

            canvas.FillColor = Needles;
            canvas.FillPath(triangle);

            // левая половина светлее — получается объём
            var lightHalf = new PathF();
            lightHalf.MoveTo(tier.CenterX, tier.Top);
            lightHalf.LineTo(tier.CenterX, tier.Bottom);
            lightHalf.LineTo(left, tier.Bottom);
            lightHalf.Close();
            canvas.FillColor = NeedlesLight;
            canvas.FillPath(lightHalf);

            canvas.StrokeColor = NeedlesDark;
            canvas.StrokeSize = 2;
            canvas.DrawPath(triangle);

            // снег на нижнем краю яруса
            canvas.StrokeColor = Snow.WithAlpha(0.85f);
            canvas.StrokeSize = 4;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.DrawLine(left + 10, tier.Bottom - 1, right - 10, tier.Bottom - 1);
        }
    }

    void DrawGarland(ICanvas canvas)
    {
        List<Bulb> bulbs = _garland.Bulbs;

        // провод между соседними лампочками одного яруса
        canvas.StrokeColor = Color.FromArgb("#263226");
        canvas.StrokeSize = 1.5f;
        for (int i = 1; i < bulbs.Count; i++)
        {
            if (bulbs[i].Tier == bulbs[i - 1].Tier)
                canvas.DrawLine(bulbs[i - 1].X, bulbs[i - 1].Y, bulbs[i].X, bulbs[i].Y);
        }

        foreach (Bulb bulb in bulbs)
        {
            if (bulb.IsLit)
            {
                canvas.FillColor = bulb.Color.WithAlpha(0.3f); // свечение вокруг
                canvas.FillCircle(bulb.X, bulb.Y, BulbRadius * 2.3f);
                canvas.FillColor = bulb.Color;
                canvas.FillCircle(bulb.X, bulb.Y, BulbRadius);
                canvas.FillColor = Colors.White.WithAlpha(0.8f); // блик
                canvas.FillCircle(bulb.X - 1.8f, bulb.Y - 1.8f, BulbRadius * 0.35f);
            }
            else
            {
                canvas.FillColor = bulb.BaseColor.WithAlpha(0.3f); // погасшая лампочка — тусклое стекло
                canvas.FillCircle(bulb.X, bulb.Y, BulbRadius);
                canvas.StrokeColor = Colors.Black.WithAlpha(0.4f);
                canvas.StrokeSize = 1;
                canvas.DrawCircle(bulb.X, bulb.Y, BulbRadius);
            }
        }
    }

    void DrawToys(ICanvas canvas)
    {
        foreach (Toy toy in _toys)
        {
            // колпачок
            canvas.FillColor = Color.FromArgb("#B0BEC5");
            canvas.FillRectangle(toy.X - 3, toy.Y - ToyRadius - 4, 6, 5);

            // шар
            canvas.FillColor = Color.FromArgb(toy.ColorHex);
            canvas.FillCircle(toy.X, toy.Y, ToyRadius);
            canvas.StrokeColor = Colors.Black.WithAlpha(0.35f);
            canvas.StrokeSize = 1;
            canvas.DrawCircle(toy.X, toy.Y, ToyRadius);

            // блик
            canvas.FillColor = Colors.White.WithAlpha(0.6f);
            canvas.FillCircle(toy.X - ToyRadius * 0.35f, toy.Y - ToyRadius * 0.35f, ToyRadius * 0.3f);
        }
    }

    void DrawStar(ICanvas canvas)
    {
        PointF center = TreeGeometry.StarCenter;

        // Пятиконечная звезда: 10 вершин по кругу, через одну — дальняя и ближняя к центру.
        var star = new PathF();
        for (int i = 0; i < 10; i++)
        {
            float radius = i % 2 == 0 ? TreeGeometry.StarOuterRadius : TreeGeometry.StarInnerRadius;
            double angle = -Math.PI / 2 + i * Math.PI / 5; // начинаем с верхнего луча
            float x = center.X + radius * (float)Math.Cos(angle);
            float y = center.Y + radius * (float)Math.Sin(angle);

            if (i == 0)
                star.MoveTo(x, y);
            else
                star.LineTo(x, y);
        }
        star.Close();

        if (_garland.IsOn)
        {
            // свечение: от яркого золота в центре к полной прозрачности на краю
            float glowRadius = TreeGeometry.StarOuterRadius * 1.7f;
            var glowRect = new RectF(center.X - glowRadius, center.Y - glowRadius, glowRadius * 2, glowRadius * 2);
            var glow = new RadialGradientPaint([new PaintGradientStop(0, Gold.WithAlpha(0.6f)), new PaintGradientStop(1, Gold.WithAlpha(0))])
            {
                Center = new Point(0.5, 0.5),
                Radius = 0.5,
            };
            canvas.SaveState();
            canvas.SetFillPaint(glow, glowRect);
            canvas.FillEllipse(glowRect);
            canvas.RestoreState();
        }

        canvas.FillColor = Gold;
        canvas.FillPath(star);
        canvas.StrokeColor = GoldDark;
        canvas.StrokeSize = 2;
        canvas.DrawPath(star);
    }
}
