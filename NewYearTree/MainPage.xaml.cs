namespace NewYearTree;

public partial class MainPage : ContentPage
{
    /// <summary>Цвета игрушек: название (для подсказки) и цвет.</summary>
    static readonly (string Name, string Hex)[] ToyColors =
    [
        ("красный", "#E53935"),
        ("золотой", "#FFC107"),
        ("синий", "#1E88E5"),
        ("серебряный", "#CFD8DC"),
        ("фиолетовый", "#8E24AA"),
        ("розовый", "#EC407A"),
    ];

    const int CelebrationSeconds = 30; // сколько длится салют

    readonly Garland _garland = new(TreeGeometry.CreateBulbs());
    readonly List<Toy> _toys = ToyStorage.Load();
    readonly Fireworks _fireworks = new();

    readonly IDispatcherTimer _garlandTimer;   // шаги гирлянды, интервал зависит от скорости
    readonly IDispatcherTimer _clockTimer;     // обратный отсчёт
    readonly IDispatcherTimer _fireworksTimer; // кадры салюта, работает только во время салюта

    readonly List<Button> _colorButtons = [];
    int _selectedColor;

    DateTime _newYearMoment;  // когда наступит Новый год (или проверочная «полночь»)
    int _newYearNumber;       // какой год встречаем
    DateTime _celebrateUntil; // до какого момента идёт салют; DateTime.MinValue — салюта нет

    bool? _isNarrowLayout;

    public MainPage()
    {
        InitializeComponent();

        TreeCanvas.Drawable = new TreeDrawable(_garland, _toys, _fireworks);
        CreateColorButtons();

        _garlandTimer = Dispatcher.CreateTimer();
        _garlandTimer.Tick += (_, _) =>
        {
            _garland.Tick();
            TreeCanvas.Invalidate();
        };

        _fireworksTimer = Dispatcher.CreateTimer();
        _fireworksTimer.Interval = TimeSpan.FromMilliseconds(30);
        _fireworksTimer.Tick += OnFireworksTick;

        _clockTimer = Dispatcher.CreateTimer();
        _clockTimer.Interval = TimeSpan.FromMilliseconds(250);
        _clockTimer.Tick += (_, _) => UpdateCountdown();

        // Эти события подписываем здесь, а не в XAML: при загрузке XAML они срабатывают
        // (Slider получает Value="5"), когда таймеры ещё не созданы.
        SpeedSlider.ValueChanged += (_, _) => ApplySpeed();
        BlinkRadio.CheckedChanged += OnModeChanged;
        RunningRadio.CheckedChanged += OnModeChanged;
        RandomRadio.CheckedChanged += OnModeChanged;

        BlinkRadio.IsChecked = true;
        ApplySpeed();

        SetRealNewYear();
        UpdateCountdown();
        _clockTimer.Start();

        UpdateUndoButton();
        ShowStatus(_toys.Count > 0
            ? $"Загружено игрушек из файла: {_toys.Count}"
            : "Выберите цвет и щёлкните по ёлке, чтобы повесить игрушку");
    }

    // ───────────── Гирлянда ─────────────

    void OnPowerClicked(object? sender, EventArgs e)
    {
        if (_garland.IsOn)
        {
            _garland.TurnOff();
            _garlandTimer.Stop();
            PowerButton.Text = "Включить гирлянду";
        }
        else
        {
            _garland.TurnOn();
            _garlandTimer.Start();
            PowerButton.Text = "Выключить гирлянду";
        }

        TreeCanvas.Invalidate();
    }

    void OnModeChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (!e.Value)
            return; // это событие пришло от кнопки, с которой сняли отметку

        if (sender == RunningRadio)
            _garland.Mode = GarlandMode.RunningLight;
        else if (sender == RandomRadio)
            _garland.Mode = GarlandMode.RandomColors;
        else
            _garland.Mode = GarlandMode.AllBlink;

        _garland.Tick();
        TreeCanvas.Invalidate();
    }

    void ApplySpeed()
    {
        int speed = (int)Math.Round(SpeedSlider.Value);
        SpeedLabel.Text = $"Скорость мигания: {speed} из 10";
        _garlandTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / speed); // 1 → раз в секунду, 10 → 10 раз в секунду
    }

    // ───────────── Игрушки ─────────────

    void CreateColorButtons()
    {
        for (int i = 0; i < ToyColors.Length; i++)
        {
            int index = i; // своя копия для лямбды
            var button = new Button
            {
                BackgroundColor = Color.FromArgb(ToyColors[i].Hex),
                WidthRequest = 38,
                HeightRequest = 38,
                MinimumWidthRequest = 0,  // в общем стиле кнопок минимум 44 — тогда шесть цветов не влезут в строку
                MinimumHeightRequest = 0,
                CornerRadius = 19,
                Padding = 0,
                BorderColor = Colors.White,
            };
            ToolTipProperties.SetText(button, ToyColors[i].Name);
            SemanticProperties.SetDescription(button, $"{ToyColors[i].Name} цвет игрушки");
            button.Clicked += (_, _) => SelectToyColor(index);

            _colorButtons.Add(button);
            ColorPalette.Children.Add(button);
        }

        SelectToyColor(0);
    }

    void SelectToyColor(int index)
    {
        _selectedColor = index;
        for (int i = 0; i < _colorButtons.Count; i++)
            _colorButtons[i].BorderWidth = i == index ? 3 : 0; // выбранный цвет обведён белой рамкой

        SelectedColorLabel.Text = $"Цвет игрушки: {ToyColors[index].Name}";
    }

    void OnTreeTouched(object? sender, TouchEventArgs e)
    {
        if (e.Touches.Length == 0)
            return;

        PointF point = TreeGeometry.ToTreeSpace(e.Touches[0], (float)TreeCanvas.Width, (float)TreeCanvas.Height);

        // Уровень 3: мимо ёлки игрушку не вешаем.
        if (!TreeGeometry.IsOnTree(point))
        {
            ShowStatus("Мимо ёлки! Игрушку можно повесить только на ветки.", isError: true);
            return;
        }

        _toys.Add(new Toy { X = point.X, Y = point.Y, ColorHex = ToyColors[_selectedColor].Hex });
        TreeCanvas.Invalidate();
        SaveToys($"Игрушка повешена. Всего на ёлке: {_toys.Count}");
    }

    void OnUndoClicked(object? sender, EventArgs e)
    {
        if (_toys.Count == 0)
            return;

        _toys.RemoveAt(_toys.Count - 1);
        TreeCanvas.Invalidate();
        SaveToys($"Последняя игрушка снята. Осталось: {_toys.Count}");
    }

    void SaveToys(string message)
    {
        UpdateUndoButton();

        if (ToyStorage.Save(_toys))
            ShowStatus(message);
        else
            ShowStatus("Не удалось сохранить игрушки в файл", isError: true);
    }

    void UpdateUndoButton() => UndoButton.IsEnabled = _toys.Count > 0;

    // ───────────── Обратный отсчёт и салют ─────────────

    void SetRealNewYear()
    {
        _newYearNumber = DateTime.Now.Year + 1;
        _newYearMoment = new DateTime(_newYearNumber, 1, 1);
    }

    void UpdateCountdown()
    {
        DateTime now = DateTime.Now;

        if (_celebrateUntil != DateTime.MinValue)
        {
            if (now < _celebrateUntil)
                return; // идёт салют — на экране поздравление

            // Салют закончился — считаем до следующего Нового года.
            _celebrateUntil = DateTime.MinValue;
            SetRealNewYear();
        }

        TimeSpan left = _newYearMoment - now;
        if (left <= TimeSpan.Zero)
        {
            StartCelebration();
            return;
        }

        string time = $"{left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
        if (left.Days > 0)
            time = $"{left.Days} дн. {time}";

        CountdownLabel.Text = $"До Нового {_newYearNumber} года: {time}";
    }

    void StartCelebration()
    {
        _celebrateUntil = DateTime.Now.AddSeconds(CelebrationSeconds);
        CountdownLabel.Text = $"С Новым {_newYearNumber} годом!";

        for (int i = 0; i < 3; i++)
            LaunchRocket();
        _fireworksTimer.Start();
    }

    void OnFireworksTick(object? sender, EventArgs e)
    {
        bool celebrating = DateTime.Now < _celebrateUntil;

        if (celebrating && Random.Shared.NextDouble() < 0.08) // примерно 2–3 ракеты в секунду
            LaunchRocket();

        _fireworks.Update((float)_fireworksTimer.Interval.TotalSeconds);
        TreeCanvas.Invalidate();

        if (!celebrating && !_fireworks.IsActive)
            _fireworksTimer.Stop(); // последние искры погасли
    }

    void LaunchRocket() => _fireworks.Launch((float)TreeCanvas.Width, (float)TreeCanvas.Height);

    void OnTestMidnightClicked(object? sender, EventArgs e)
    {
        // Подменяем момент «полуночи»: дальше срабатывает тот же код, что и 1 января.
        _celebrateUntil = DateTime.MinValue;
        _newYearNumber = DateTime.Now.Year + 1;
        _newYearMoment = DateTime.Now.AddSeconds(10);
        UpdateCountdown();
        ShowStatus("Проверка: через 10 секунд наступит «полночь»");
    }

    // ───────────── Разное ─────────────

    void ShowStatus(string text, bool isError = false)
    {
        StatusLabel.Text = text;
        StatusLabel.TextColor = isError ? Color.FromArgb("#FF8A80") : Color.FromArgb("#B0BEC5");
    }

    /// <summary>На узком экране (телефон) переносим пульт под ёлку.</summary>
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        bool narrow = width < 700;
        if (narrow == _isNarrowLayout)
            return;
        _isNarrowLayout = narrow;

        RootGrid.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(320);
        RootGrid.RowDefinitions[1].Height = narrow ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
        Grid.SetColumn(ControlPanel, narrow ? 0 : 1);
        Grid.SetRow(ControlPanel, narrow ? 1 : 0);
    }
}
