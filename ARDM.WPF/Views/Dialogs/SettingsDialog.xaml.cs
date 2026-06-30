using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using ARDM.Core;
using ARDM.WPF.Infrastructure;
using Newtonsoft.Json.Linq;

namespace ARDM.WPF.Views.Dialogs
{
    public partial class SettingsDialog : Window
    {
        public SettingsDialog()
        {
            InitializeComponent();
            DataContext = AppServices.Settings;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            AppServices.SaveSettings();
            App.ApplyTheme(AppServices.Settings.Theme);
            App.ApplyLanguage(AppServices.Settings.Language);
            DialogResult = true;
            Close();
        }

        private void ExportConnections_Click(object sender, RoutedEventArgs e)
        {
            var connections = AppServices.Storage.LoadConnections();
            var ano = AppServices.Storage.ExportConnectionsToAno(connections);
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "ANO files|*.ano", FileName = "connections.ano" };
            if (dlg.ShowDialog() == true)
                System.IO.File.WriteAllText(dlg.FileName, ano);
        }

        private void ImportConnections_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "ANO files|*.ano|All|*.*" };
            if (dlg.ShowDialog() != true) return;
            var ano = System.IO.File.ReadAllText(dlg.FileName);
            var imported = AppServices.Storage.ImportConnectionsFromAno(ano);
            var existing = AppServices.Storage.LoadConnections();
            existing.AddRange(imported);
            AppServices.Storage.SaveConnections(existing);
            MessageBox.Show(
                LocalizationManager.Instance.Format("ImportSuccess", imported.Count),
                LocalizationManager.Instance.Get("Import"),
                MessageBoxButton.OK);
        }

        private void ClearCache_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(
                    LocalizationManager.Instance.Get("ClearCacheConfirm"),
                    LocalizationManager.Instance.Get("Confirm"),
                    MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                AppServices.Storage.ClearCache();
        }

        private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Add("User-Agent", "ARDM-WPF");
                    var json = await client.GetStringAsync("https://api.github.com/repos/qishibo/AnotherRedisDesktopManager/releases/latest");
                    var tag = JObject.Parse(json)["tag_name"]?.ToString();
                    MessageBox.Show(
                        LocalizationManager.Instance.Format("UpdateCheckMessage", tag),
                        LocalizationManager.Instance.Get("UpdateCheckTitle"),
                        MessageBoxButton.OK);
                }
            }
            catch
            {
                MessageBox.Show(
                    LocalizationManager.Instance.Get("UpdateCheckFailed"),
                    LocalizationManager.Instance.Get("UpdateCheckTitle"),
                    MessageBoxButton.OK);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
