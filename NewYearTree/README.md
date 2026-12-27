# Умная ёлка

Пульт для городской ёлки на .NET MAUI: наряжаем ёлку игрушками, управляем гирляндой и ждём Новый год с салютом.

## Запуск

В Visual Studio выберите цель **Windows Machine** (или Android-эмулятор) и нажмите F5.

Из командной строки (Windows):

```bash
dotnet build NewYearTree/NewYearTree.csproj -t:Run -f net11.0-windows10.0.19041.0
```

## Где что сделано

| Требование | Где в коде |
|---|---|
| **Уровень 1** | |
| Ёлка из ярусов (в цикле), ствол, звезда | `Drawing/TreeDrawable.cs` → `DrawTiers`, `DrawSnowAndTrunk`, `DrawStar`; размеры ярусов — `TreeGeometry.GetTier(i)` |
| Не меньше 10 лампочек в списке | `TreeGeometry.CreateBulbs()` создаёт 18 лампочек, они хранятся в `Garland.Bulbs` (`List<Bulb>`) |
| Кнопка «Вкл/Выкл» | `MainPage.OnPowerClicked` |
| **Уровень 2** | |
| Три режима гирлянды | `Logic/Garland.cs` → `Tick()`: `AllBlink`, `RunningLight`, `RandomColors` |
| Регулятор скорости | слайдер `SpeedSlider` → `MainPage.ApplySpeed` меняет интервал таймера |
| Игрушка выбранного цвета по клику | `MainPage.OnTreeTouched` + палитра `CreateColorButtons` |
| «Отменить» убирает последнюю игрушку | `MainPage.OnUndoClicked` |
| **Уровень 3** | |
| Нельзя повесить мимо ёлки | `TreeGeometry.IsOnTree` → `Tier.Contains` (попадает ли точка в треугольник яруса) |
| Сохранение и загрузка | `Logic/ToyStorage.cs`, файл `toys.json` в `FileSystem.AppDataDirectory` |
| Обратный отсчёт и салют в полночь | `MainPage.UpdateCountdown`, `StartCelebration`; физика салюта — `Logic/Fireworks.cs` |

## Как устроено

- Всё рисуется на одном `GraphicsView` классом `TreeDrawable`. Он только читает состояние
  (гирлянда, список игрушек, салют), а страница после каждого изменения вызывает `TreeCanvas.Invalidate()`.
- Ёлка описана в своём «пространстве» 400 × 520 единиц и при рисовании масштабируется под окно
  (`TreeGeometry.Fit`). Координаты клика переводятся обратно (`TreeGeometry.ToTreeSpace`),
  поэтому сохранённые игрушки остаются на своих местах при любом размере окна.
- Три таймера (`IDispatcherTimer`): шаги гирлянды (интервал зависит от скорости), обратный отсчёт
  (4 раза в секунду) и кадры салюта (работает только во время салюта).
- Кнопка «Полночь через 10 секунд» подменяет момент Нового года, чтобы проверить салют, не дожидаясь 1 января.
  Дальше срабатывает тот же код, что и в настоящую полночь.

На Windows файл с игрушками лежит в `%LOCALAPPDATA%\User Name\com.companyname.newyeartree\Data\toys.json`.
