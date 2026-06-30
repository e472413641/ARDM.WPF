using System.Windows;
using System.Windows.Controls;
using ARDM.Core.Models;
using ARDM.WPF.Infrastructure;

namespace ARDM.WPF.Views.Dialogs
{
    public partial class ConnectionDialog : Window
    {
        public ConnectionModel Connection { get; private set; }

        public ConnectionDialog(ConnectionModel existing = null)
        {
            InitializeComponent();
            Connection = existing?.Clone() ?? new ConnectionModel();
            if (existing != null) Connection.Id = existing.Id;
            DataContext = Connection;
            Title = existing == null
                ? LocalizationManager.Instance.Get("ConnectionNew")
                : LocalizationManager.Instance.Get("ConnectionEdit");
            if (!string.IsNullOrEmpty(Connection.Password))
                PasswordBox.Password = Connection.Password;
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (Connection != null && sender is PasswordBox pb)
                Connection.Password = pb.Password;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(Connection.Name))
            {
                MessageBox.Show(LocalizationManager.Instance.Get("NameRequired"));
                return;
            }
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
