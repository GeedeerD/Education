using AndroidX.Core.View;
using Avalonia.Media;
using Avalonia.Styling;
using AndroidColor = Android.Graphics.Color;
using AndroidView = Android.Views.View;

namespace FiweClient.Droid;

/// <summary>
/// Android 15+ рисует приложение под строкой состояния и навигацией (edge-to-edge),
/// а AdjustResize больше не поднимает содержимое над клавиатурой.
/// Здесь содержимое отодвигается от системных панелей и клавиатуры,
/// а их фон и цвет значков следуют теме приложения.
/// </summary>
internal sealed class SystemBarsHelper : Java.Lang.Object, IOnApplyWindowInsetsListener
{
    private readonly Activity _activity;
    private readonly AndroidView _content;

    private SystemBarsHelper(Activity activity, AndroidView content)
    {
        _activity = activity;
        _content = content;
    }

    public static SystemBarsHelper? Attach(Activity activity)
    {
        var content = activity.FindViewById(Android.Resource.Id.Content);
        if (content is null) return null;

        var helper = new SystemBarsHelper(activity, content);
        ViewCompat.SetOnApplyWindowInsetsListener(content, helper);
        ViewCompat.RequestApplyInsets(content);

        if (Avalonia.Application.Current is { } app)
        {
            app.ActualThemeVariantChanged += helper.OnThemeChanged;
            helper.ApplyTheme(app);
        }

        return helper;
    }

    public void Detach()
    {
        if (Avalonia.Application.Current is { } app)
            app.ActualThemeVariantChanged -= OnThemeChanged;
    }

    public WindowInsetsCompat OnApplyWindowInsets(AndroidView? view, WindowInsetsCompat? insets)
    {
        if (view is null || insets is null) return insets!;

        var area = insets.GetInsets(
            WindowInsetsCompat.Type.SystemBars()
            | WindowInsetsCompat.Type.DisplayCutout()
            | WindowInsetsCompat.Type.Ime());

        if (area is not null)
            view.SetPadding(area.Left, area.Top, area.Right, area.Bottom);

        return insets;
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (sender is Avalonia.Application app) ApplyTheme(app);
    }

    private void ApplyTheme(Avalonia.Application app)
    {
        var isLight = app.ActualThemeVariant != ThemeVariant.Dark;

        if (app.TryGetResource("AppBackgroundBrush", app.ActualThemeVariant, out var resource)
            && resource is ISolidColorBrush brush)
        {
            var c = brush.Color;
            _content.SetBackgroundColor(new AndroidColor(c.R, c.G, c.B));
        }

        if (_activity.Window is { } window
            && WindowCompat.GetInsetsController(window, window.DecorView) is { } controller)
        {
            controller.AppearanceLightStatusBars = isLight;
            controller.AppearanceLightNavigationBars = isLight;
        }
    }
}
