using System.Windows;
using ControlzEx.Theming;
using ARDM.Core;
using ARDM.WPF.Infrastructure;

namespace ARDM.WPF
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            AppServices.Initialize();
            LocalizationManager.Instance.SetCulture(AppServices.Settings.Language);
            ApplyTheme(AppServices.Settings.Theme);
            var main = new Views.MainWindow();
            main.Show();
            ParseCliArgs(e.Args, main);
        }

        public static void ApplyTheme(string theme)
        {
            var baseTheme = theme == "Light" ? "Light" : "Dark";
            ThemeManager.Current.ChangeThemeBaseColor(Application.Current, baseTheme);
            ThemeManager.Current.ChangeTheme(Application.Current, $"{baseTheme}.Blue");
        }

        public static void ApplyLanguage(string language)
        {
            LocalizationManager.Instance.SetCulture(language);
            AppServices.ApplyCulture(language);
        }

        private static void ParseCliArgs(string[] args, Views.MainWindow main)
        {
            if (args == null || args.Length == 0) return;
            main.ViewModel.ApplyCliArgs(args);
        }
    }
}
