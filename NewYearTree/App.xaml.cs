using Microsoft.Extensions.DependencyInjection;

namespace NewYearTree
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell())
            {
                Title = "Умная ёлка",
                Width = 1100,  // размер окна учитывается только на компьютере
                Height = 760,
            };
        }
    }
}