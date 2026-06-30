using System;

using System.Collections;

using System.Collections.ObjectModel;

using System.Linq;

using System.Threading;

using System.Threading.Tasks;

using System.Windows;

using System.Windows.Input;

using ARDM.Core;

using ARDM.Core.Models;

using ARDM.Core.Redis;

using ARDM.WPF.Infrastructure;

using ARDM.WPF.ViewModels.Tabs;

using ARDM.WPF.Views.Dialogs;

using Microsoft.Win32;



namespace ARDM.WPF.ViewModels

{

    public class ConnectionPanelViewModel : NotifyBase, IDisposable

    {

        private readonly MainViewModel _main;

        private CancellationTokenSource _scanCts;

        private RedisSession _session;

        private bool _suppressDbSearch;



        private bool _isExpanded;

        private bool _isConnected;

        private bool _isConnecting;

        private string _statusMessage;

        private string _searchPattern = "*";

        private bool _exactMatch;

        private bool _treeView;

        private DbInfo _selectedDb;

        private string _selectedKeyName;

        private bool _isScanning;



        public ConnectionModel Model { get; private set; }



        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (!SetProperty(ref _isExpanded, value)) return;
                if (value && !IsConnected && !IsConnecting)
                    _ = ConnectAsync();
            }
        }

        public bool IsConnected { get => _isConnected; set => SetProperty(ref _isConnected, value); }

        public bool IsConnecting { get => _isConnecting; set => SetProperty(ref _isConnecting, value); }

        public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }

        public string SearchPattern { get => _searchPattern; set => SetProperty(ref _searchPattern, value); }

        public bool ExactMatch { get => _exactMatch; set => SetProperty(ref _exactMatch, value); }

        public bool TreeView { get => _treeView; set => SetProperty(ref _treeView, value); }

        public DbInfo SelectedDb

        {

            get => _selectedDb;

            set

            {

                if (!SetProperty(ref _selectedDb, value) || value == null || _session == null) return;

                _session.ChangeDatabase(value.Index);

                Model.LastSelectedDb = value.Index;

                _main.SaveConnections();

                if (!_suppressDbSearch)

                    _ = SearchKeysAsync();

            }

        }

        public string SelectedKeyName
        {
            get => _selectedKeyName;
            set
            {
                if (SetProperty(ref _selectedKeyName, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsScanning
        {
            get => _isScanning;
            set
            {
                if (SetProperty(ref _isScanning, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }



        public ObservableCollection<DbInfo> Databases { get; } = new ObservableCollection<DbInfo>();

        public ObservableCollection<string> Keys { get; } = new ObservableCollection<string>();

        public ObservableCollection<KeyTreeNode> TreeNodes { get; } = new ObservableCollection<KeyTreeNode>();

        public ObservableCollection<string> SelectedKeys { get; } = new ObservableCollection<string>();



        public ICommand ConnectCommand { get; }

        public ICommand DisconnectCommand { get; }

        public ICommand SearchKeysCommand { get; }

        public ICommand CancelScanCommand { get; }

        public ICommand OpenStatusCommand { get; }

        public ICommand OpenCliCommand { get; }

        public ICommand OpenSlowLogCommand { get; }

        public ICommand OpenMemoryAnalysisCommand { get; }

        public ICommand OpenKeyCommand { get; }

        public ICommand NewKeyCommand { get; }

        public ICommand DeleteKeysCommand { get; }

        public ICommand FlushDbCommand { get; }

        public ICommand ImportKeysCommand { get; }

        public ICommand ExportKeysCommand { get; }

        public ICommand ImportCmdsCommand { get; }



        public ConnectionPanelViewModel(ConnectionModel model, MainViewModel main)

        {

            Model = model;

            _main = main;

            ConnectCommand = new AsyncRelayCommand(ConnectAsync);

            DisconnectCommand = new RelayCommand(Disconnect);

            SearchKeysCommand = new AsyncRelayCommand(SearchKeysAsync, () => !IsScanning);

            CancelScanCommand = new RelayCommand(CancelScan);

            OpenStatusCommand = new RelayCommand(OpenStatus, EnsureConnected);

            OpenCliCommand = new RelayCommand(OpenCli, EnsureConnected);

            OpenSlowLogCommand = new RelayCommand(OpenSlowLog, EnsureConnected);

            OpenMemoryAnalysisCommand = new RelayCommand(OpenMemoryAnalysis, EnsureConnected);

            OpenKeyCommand = new RelayCommand(OpenSelectedKey, () => !string.IsNullOrEmpty(SelectedKeyName) && _session != null);

            NewKeyCommand = new RelayCommand(CreateNewKey, EnsureConnected);

            DeleteKeysCommand = new AsyncRelayCommand(DeleteSelectedKeysAsync, EnsureConnected);

            FlushDbCommand = new AsyncRelayCommand(FlushDbAsync, EnsureConnected);

            ImportKeysCommand = new AsyncRelayCommand(ImportKeysAsync, EnsureConnected);

            ExportKeysCommand = new AsyncRelayCommand(ExportKeysAsync, EnsureConnected);

            ImportCmdsCommand = new AsyncRelayCommand(ImportCmdsAsync, EnsureConnected);

        }



        public void UpdateModel(ConnectionModel model) => Model = model;



        public void SyncSelectedKeysFromList(IList items)

        {

            SelectedKeys.Clear();

            if (items == null) return;

            foreach (var item in items)

            {

                if (item is string key)

                    SelectedKeys.Add(key);

            }

            if (SelectedKeys.Count == 1)

                SelectedKeyName = SelectedKeys[0];

            else if (SelectedKeys.Count == 0)

                SelectedKeyName = null;

        }



        public void SelectKeyFromTree(KeyTreeNode node)

        {

            if (node == null || !node.IsLeaf || string.IsNullOrEmpty(node.FullPath)) return;

            SelectedKeyName = node.FullPath;

        }



        public void OpenKeyFromTree(KeyTreeNode node)

        {

            SelectKeyFromTree(node);

            if (!string.IsNullOrEmpty(SelectedKeyName))

                OpenKeyCommand.Execute(null);

        }



        private bool EnsureConnected() => _session != null;



        private void NotifyNotConnected()

        {

            StatusMessage = LocalizationManager.Instance.Get("NotConnected");

            MessageBox.Show(

                LocalizationManager.Instance.Get("NotConnected"),

                LocalizationManager.Instance.Get("Confirm"),

                MessageBoxButton.OK,

                MessageBoxImage.Information);

        }



        public async Task ConnectAsync()

        {

            if (IsConnecting) return;

            IsConnecting = true;

            StatusMessage = LocalizationManager.Instance.Get("Connecting");

            try

            {

                _session = await AppServices.Redis.ConnectAsync(Model);

                IsConnected = true;

                StatusMessage = LocalizationManager.Instance.Get("Connected");

                await LoadDatabasesAsync();

                await SearchKeysAsync();

            }

            catch (Exception ex)

            {

                IsConnected = false;

                StatusMessage = ex.Message;

                MessageBox.Show(ex.Message, LocalizationManager.Instance.Get("ConnectionError"), MessageBoxButton.OK, MessageBoxImage.Error);

            }

            finally

            {

                IsConnecting = false;

            }

        }



        public async Task ReconnectAsync()

        {

            Disconnect();

            await ConnectAsync();

        }



        public void Disconnect()

        {

            CancelScan();

            AppServices.Redis.Disconnect(Model.Id);

            _session = null;

            IsConnected = false;

            StatusMessage = LocalizationManager.Instance.Get("Disconnected");

            Keys.Clear();

            TreeNodes.Clear();

            SelectedKeys.Clear();

            SelectedKeyName = null;

        }



        private async Task LoadDatabasesAsync()

        {

            Databases.Clear();

            var dbs = await AppServices.KeyScan.GetDatabasesAsync(_session);

            foreach (var db in dbs) Databases.Add(db);



            _suppressDbSearch = true;

            try

            {

                SelectedDb = Databases.FirstOrDefault(d => d.Index == Model.LastSelectedDb) ?? Databases.FirstOrDefault();

            }

            finally

            {

                _suppressDbSearch = false;

            }

        }



        private async Task SearchKeysAsync()

        {

            if (_session == null)

            {

                NotifyNotConnected();

                return;

            }



            CancelScan();

            _scanCts = new CancellationTokenSource();

            IsScanning = true;

            Keys.Clear();

            TreeNodes.Clear();

            SelectedKeys.Clear();

            SelectedKeyName = null;

            CommandManager.InvalidateRequerySuggested();



            if (!string.IsNullOrWhiteSpace(SearchPattern))

                AppServices.Storage.AddSearchHistory(SearchPattern);



            try

            {

                var batch = AppServices.Settings.KeyLoadBatchSize;

                var progress = new Progress<int>(c => StatusMessage = LocalizationManager.Instance.Format("LoadedKeysFormat", c));

                var keys = await AppServices.KeyScan.ScanKeysAsync(

                    _session, SearchPattern, batch, AppServices.Settings.LoadAllKeys, ExactMatch, progress, _scanCts.Token);



                foreach (var key in keys) Keys.Add(key);

                foreach (var node in AppServices.KeyScan.BuildTree(keys, Model.KeySeparator ?? ":"))

                    TreeNodes.Add(node);



                StatusMessage = LocalizationManager.Instance.Format("KeysCountFormat", keys.Count);

            }

            catch (OperationCanceledException)

            {

                StatusMessage = LocalizationManager.Instance.Get("ScanCancelled");

            }

            catch (Exception ex)

            {

                StatusMessage = ex.Message;

            }

            finally

            {

                IsScanning = false;

                CommandManager.InvalidateRequerySuggested();

            }

        }



        private void CancelScan()

        {

            _scanCts?.Cancel();

            _scanCts?.Dispose();

            _scanCts = null;

        }



        private void OpenStatus()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            _main.OpenTab(new StatusTabViewModel(Model, _session));

        }



        private void OpenCli()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            _main.OpenTab(new CliTabViewModel(Model, _session));

        }



        private void OpenSlowLog()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            _main.OpenTab(new SlowLogTabViewModel(Model, _session));

        }



        private void OpenMemoryAnalysis()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            _main.OpenTab(new MemoryAnalysisTabViewModel(Model, _session, SearchPattern));

        }



        private void OpenSelectedKey()

        {

            if (string.IsNullOrEmpty(SelectedKeyName) || _session == null) return;

            _main.OpenTab(new KeyDetailTabViewModel(Model, _session, SelectedKeyName));

        }



        private void CreateNewKey()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            var dialog = new NewKeyDialog();

            if (dialog.ShowDialog() != true) return;

            _ = CreateKeyInternalAsync(dialog.KeyName, dialog.KeyType);

        }



        private async Task CreateKeyInternalAsync(string key, string type)

        {

            try

            {

                await AppServices.KeyOps.CreateKeyAsync(_session, key, type);

                await SearchKeysAsync();

            }

            catch (Exception ex)

            {

                MessageBox.Show(ex.Message, LocalizationManager.Instance.Get("ConnectionError"), MessageBoxButton.OK, MessageBoxImage.Error);

            }

        }



        private async Task DeleteSelectedKeysAsync()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }



            var keysToDelete = SelectedKeys.Count > 0

                ? SelectedKeys.ToList()

                : !string.IsNullOrEmpty(SelectedKeyName)

                    ? new System.Collections.Generic.List<string> { SelectedKeyName }

                    : null;



            if (keysToDelete == null || keysToDelete.Count == 0)

            {

                StatusMessage = LocalizationManager.Instance.Get("SelectKeyFirst");

                MessageBox.Show(

                    LocalizationManager.Instance.Get("SelectKeyFirst"),

                    LocalizationManager.Instance.Get("Confirm"),

                    MessageBoxButton.OK,

                    MessageBoxImage.Information);

                return;

            }



            if (MessageBox.Show(

                    LocalizationManager.Instance.Format("DeleteKeysConfirm", keysToDelete.Count),

                    LocalizationManager.Instance.Get("Confirm"),

                    MessageBoxButton.YesNo) != MessageBoxResult.Yes)

                return;



            foreach (var key in keysToDelete)

                await AppServices.KeyOps.DeleteKeyAsync(_session, key);



            SelectedKeys.Clear();

            SelectedKeyName = null;

            await SearchKeysAsync();

        }



        private async Task FlushDbAsync()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            if (MessageBox.Show(

                    LocalizationManager.Instance.Get("FlushDbConfirm"),

                    LocalizationManager.Instance.Get("FlushDbTitle"),

                    MessageBoxButton.OKCancel) != MessageBoxResult.OK)

                return;

            await AppServices.KeyOps.FlushDbAsync(_session);

            await SearchKeysAsync();

        }



        private async Task ImportKeysAsync()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            var dlg = new OpenFileDialog { Filter = "Key dump files|*.txt;*.keys|All|*.*" };

            if (dlg.ShowDialog() != true) return;

            await AppServices.KeyOps.ImportKeysFromFileAsync(_session, dlg.FileName);

            await SearchKeysAsync();

        }



        private async Task ExportKeysAsync()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            if (Keys.Count == 0)

            {

                StatusMessage = LocalizationManager.Instance.Get("SelectKeyFirst");

                return;

            }

            var dlg = new SaveFileDialog { Filter = "Key dump files|*.txt|All|*.*", FileName = "keys.dump.txt" };

            if (dlg.ShowDialog() != true) return;

            await AppServices.KeyOps.ExportKeysToFileAsync(_session, Keys, dlg.FileName);

            StatusMessage = LocalizationManager.Instance.Format("ExportedKeysFormat", Keys.Count);

        }



        private async Task ImportCmdsAsync()

        {

            if (!EnsureConnected()) { NotifyNotConnected(); return; }

            var dlg = new OpenFileDialog { Filter = "Command files|*.txt;*.cmd|All|*.*" };

            if (dlg.ShowDialog() != true) return;

            await AppServices.KeyOps.ExecuteCommandsFromFileAsync(_session, dlg.FileName);

        }



        public void Dispose()

        {

            CancelScan();

            Disconnect();

        }

    }

}


