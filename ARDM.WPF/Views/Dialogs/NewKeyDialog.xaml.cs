using System.Windows;
using ARDM.WPF.Infrastructure;

namespace ARDM.WPF.Views.Dialogs
{
    public partial class NewKeyDialog : Window
    {
        public string KeyName { get; private set; }
        public string KeyType { get; private set; } = "string";

        public NewKeyDialog()
        {
            InitializeComponent();
        }

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            KeyName = KeyNameBox.Text?.Trim();
            KeyType = (KeyTypeBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? "string";
            if (string.IsNullOrWhiteSpace(KeyName))
            {
                MessageBox.Show(LocalizationManager.Instance.Get("KeyNameRequired"));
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
