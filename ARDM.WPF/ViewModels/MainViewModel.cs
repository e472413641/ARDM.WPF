using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using ARDM.Core;
using ARDM.Core.Models;
using ARDM.WPF.Infrastructure;
using ARDM.WPF.Views.Dialogs;

namespace ARDM.WPF.ViewModels
{
    public class MainViewModel : NotifyBase
    {
        private TabItemViewModel _selectedTab;
        private double _asideWidth = 280;
        private bool _showCommandLog;
        private bool _showHotkeys;
        private string _connectionFilter;
        private readonly ICollectionView _filteredConnections;

        public ObservableCollection<ConnectionPanelViewModel> Connections { get; } = new ObservableCollection<ConnectionPanelViewModel>();
        public ICollectionView FilteredConnections => _filteredConnections;
        public ObservableCollection<TabItemViewModel> Tabs { get; } = new ObservableCollection<TabItemViewModel>();
        public ObservableCollection<CommandLogEntry> CommandLog { get; } = new ObservableCollection<CommandLogEntry>();

        public TabItemViewModel SelectedTab
        {
            get => _selectedTab;
            set => SetProperty(ref _selectedTab, value);
        }

        public double AsideWidth
        {
            get => _asideWidth;
            set => SetProperty(ref _asideWidth, value);
        }

        public bool ShowCommandLog
        {
            get => _showCommandLog;
            set => SetProperty(ref _showCommandLog, value);
        }

        public bool ShowHotkeys
        {
            get => _showHotkeys;
            set => SetProperty(ref _showHotkeys, value);
        }

        public string ConnectionFilter
        {
            get => _connectionFilter;
            set
            {
                if (SetProperty(ref _connectionFilter, value))
                    _filteredConnections.Refresh();
            }
        }

        public string WindowTitle => LocalizationManager.Instance.Get("AppTitle");
        public string HotkeysHelpText => LocalizationManager.Instance.Get("HotkeysHelp");

        public ICommand NewConnectionCommand { get; }
        public ICommand OpenSettingsCommand { get; }
        public ICommand ToggleCommandLogCommand { get; }
        public ICommand ToggleHotkeysCommand { get; }
        public ICommand CloseTabCommand { get; }

        public MainViewModel()
        {
            AsideWidth = AppServices.Settings.AsideWidth;
            NewConnectionCommand = new AsyncRelayCommand(NewConnectionAsync);
            OpenSettingsCommand = new RelayCommand(OpenSettings);
            ToggleCommandLogCommand = new RelayCommand(() => ShowCommandLog = !ShowCommandLog);
            ToggleHotkeysCommand = new RelayCommand(() => ShowHotkeys = !ShowHotkeys);
            CloseTabCommand = new RelayCommand<TabItemViewModel>(CloseTab);

            AppServices.CommandLog.CommandLogged += (_, __) =>
            {
                Application.Current?.Dispatcher.Invoke(RefreshCommandLog);
            };

            LocalizationManager.Instance.LanguageChanged += OnLanguageChanged;
            _filteredConnections = CollectionViewSource.GetDefaultView(Connections);
            _filteredConnections.Filter = FilterConnection;
            LoadConnections();
        }

        private bool FilterConnection(object obj)
        {
            if (string.IsNullOrWhiteSpace(ConnectionFilter)) return true;
            if (!(obj is ConnectionPanelViewModel panel)) return false;

            var filter = ConnectionFilter.Trim();
            var comparison = StringComparison.OrdinalIgnoreCase;
            return (panel.Model.Name?.IndexOf(filter, comparison) ?? -1) >= 0
                || (panel.Model.Host?.IndexOf(filter, comparison) ?? -1) >= 0
                || (panel.StatusMessage?.IndexOf(filter, comparison) ?? -1) >= 0;
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                RaisePropertyChanged(nameof(WindowTitle));
                RaisePropertyChanged(nameof(HotkeysHelpText));
                foreach (var tab in Tabs)
                    tab.RefreshLocalizedTitle();
            });
        }

        private void LoadConnections()
        {
            foreach (var conn in AppServices.Storage.LoadConnections())
                Connections.Add(new ConnectionPanelViewModel(conn, this));
        }

        public void SaveConnections()
        {
            AppServices.Storage.SaveConnections(Connections.Select(c => c.Model));
        }

        private Task NewConnectionAsync()
        {
            var dialog = new ConnectionDialog();
            if (dialog.ShowDialog() != true || dialog.Connection == null) return Task.CompletedTask;
            var panel = new ConnectionPanelViewModel(dialog.Connection, this);
            Connections.Add(panel);
            SaveConnections();
            panel.IsExpanded = true;
            return Task.CompletedTask;
        }

        public async Task EditConnectionAsync(ConnectionPanelViewModel panel)
        {
            var dialog = new ConnectionDialog(panel.Model);
            if (dialog.ShowDialog() != true) return;
            panel.UpdateModel(dialog.Connection);
            SaveConnections();
            await panel.ReconnectAsync();
        }

        public void DuplicateConnection(ConnectionPanelViewModel panel)
        {
            var clone = panel.Model.Clone();
            Connections.Add(new ConnectionPanelViewModel(clone, this));
            SaveConnections();
        }

        public void DeleteConnection(ConnectionPanelViewModel panel)
        {
            var msg = LocalizationManager.Instance.Format("DeleteConnectionConfirm", panel.Model.Name);
            if (MessageBox.Show(msg, LocalizationManager.Instance.Get("Confirm"), MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            panel.Disconnect();
            Connections.Remove(panel);
            SaveConnections();
        }

        public void OpenTab(TabItemViewModel tab)
        {
            var existing = Tabs.FirstOrDefault(t => t.TabKey == tab.TabKey);
            if (existing != null)
            {
                SelectedTab = existing;
                return;
            }
            Tabs.Add(tab);
            SelectedTab = tab;
        }

        public void CloseTab(TabItemViewModel tab)
        {
            if (tab == null) return;
            tab.Dispose();
            Tabs.Remove(tab);
            SelectedTab = Tabs.LastOrDefault();
        }

        private void OpenSettings()
        {
            var dialog = new SettingsDialog();
            dialog.ShowDialog();
            AsideWidth = AppServices.Settings.AsideWidth;
            App.ApplyTheme(AppServices.Settings.Theme);
            App.ApplyLanguage(AppServices.Settings.Language);
        }

        private void RefreshCommandLog()
        {
            CommandLog.Clear();
            foreach (var entry in AppServices.CommandLog.Entries.Take(500))
                CommandLog.Add(entry);
        }

        public void ApplyCliArgs(string[] args)
        {
            if (args == null || args.Length == 0) return;
            var model = new ConnectionModel();
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i].ToLowerInvariant();
                if (arg == "--host" && i + 1 < args.Length) model.Host = args[++i];
                else if (arg == "--port" && i + 1 < args.Length && int.TryParse(args[++i], out var port)) model.Port = port;
                else if (arg == "--password" && i + 1 < args.Length) model.Password = args[++i];
                else if (arg == "--cluster") model.IsCluster = true;
                else if (arg == "--readonly") model.Readonly = true;
                else if (arg == "--save")
                {
                    Connections.Add(new ConnectionPanelViewModel(model, this));
                    SaveConnections();
                }
            }
        }

        public void PersistAsideWidth()
        {
            AppServices.Settings.AsideWidth = AsideWidth;
            AppServices.SaveSettings();
        }
    }
}
