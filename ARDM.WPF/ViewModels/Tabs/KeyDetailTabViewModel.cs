using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;
using ARDM.Core;
using ARDM.Core.Models;
using ARDM.Core.Redis;
using ARDM.WPF.Infrastructure;

namespace ARDM.WPF.ViewModels.Tabs
{
    public class KeyDetailTabViewModel : TabItemViewModel
    {
        private RedisKeyInfo _keyInfo;
        private string _stringValue;
        private string _jsonValue;
        private string _formattedValue;
        private string _selectedFormatter = "Text";
        private string _ttlInput;
        private string _renameInput;
        private bool _autoRefresh;
        private string _dumpOutput;

        public RedisKeyInfo KeyInfo { get => _keyInfo; set => SetProperty(ref _keyInfo, value); }
        public string StringValue { get => _stringValue; set => SetProperty(ref _stringValue, value); }
        public string JsonValue { get => _jsonValue; set => SetProperty(ref _jsonValue, value); }
        public string FormattedValue { get => _formattedValue; set => SetProperty(ref _formattedValue, value); }
        public string SelectedFormatter
        {
            get => _selectedFormatter;
            set { if (SetProperty(ref _selectedFormatter, value)) ApplyFormatter(); }
        }
        public string TtlInput { get => _ttlInput; set => SetProperty(ref _ttlInput, value); }
        public string RenameInput { get => _renameInput; set => SetProperty(ref _renameInput, value); }
        public bool AutoRefresh
        {
            get => _autoRefresh;
            set
            {
                if (!SetProperty(ref _autoRefresh, value)) return;
                if (value) _refreshTimer.Start();
                else _refreshTimer.Stop();
            }
        }
        public string DumpOutput { get => _dumpOutput; set => SetProperty(ref _dumpOutput, value); }

        public ObservableCollection<HashFieldViewModel> HashFields { get; } = new ObservableCollection<HashFieldViewModel>();
        public ObservableCollection<ListItemViewModel> ListItems { get; } = new ObservableCollection<ListItemViewModel>();
        public ObservableCollection<string> SetMembers { get; } = new ObservableCollection<string>();
        public ObservableCollection<ZSetMemberViewModel> ZSetMembers { get; } = new ObservableCollection<ZSetMemberViewModel>();
        public ObservableCollection<StreamEntryViewModel> StreamEntries { get; } = new ObservableCollection<StreamEntryViewModel>();
        public ObservableCollection<string> Formatters { get; } = new ObservableCollection<string>();

        public ICommand SaveStringCommand { get; }
        public ICommand DeleteKeyCommand { get; }
        public ICommand RenameKeyCommand { get; }
        public ICommand SetTtlCommand { get; }
        public ICommand DumpKeyCommand { get; }
        public ICommand ApplyFormatterCommand { get; }

        private readonly RedisSession _session;
        private readonly string _key;
        private readonly DispatcherTimer _refreshTimer;

        public KeyDetailTabViewModel(ConnectionModel connection, RedisSession session, string key)
        {
            Connection = connection;
            _session = session;
            _key = key;
            Title = key;
            TabType = TabType.KeyDetail;
            TabKey = $"key:{connection.Id}:{key}";
            RenameInput = key;

            foreach (var f in AppServices.Formatters.Formatters)
                Formatters.Add(f.Name);

            RefreshCommand = new AsyncRelayCommand(LoadAsync);
            SaveStringCommand = new AsyncRelayCommand(SaveStringAsync);
            DeleteKeyCommand = new AsyncRelayCommand(DeleteKeyAsync);
            RenameKeyCommand = new AsyncRelayCommand(RenameKeyAsync);
            SetTtlCommand = new AsyncRelayCommand(SetTtlAsync);
            DumpKeyCommand = new AsyncRelayCommand(DumpKeyAsync);
            ApplyFormatterCommand = new RelayCommand(ApplyFormatter);

            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _refreshTimer.Tick += async (_, __) => await LoadAsync();

            _ = LoadAsync();
        }

        public override async void Refresh() => await LoadAsync();

        private async Task LoadAsync()
        {
            if (_session == null) return;
            KeyInfo = await AppServices.KeyOps.GetKeyInfoAsync(_session, _key);
            TtlInput = KeyInfo.Ttl?.ToString() ?? "-1";

            HashFields.Clear();
            ListItems.Clear();
            SetMembers.Clear();
            ZSetMembers.Clear();
            StreamEntries.Clear();

            switch (KeyInfo.Type)
            {
                case "string":
                    StringValue = await AppServices.KeyOps.GetStringAsync(_session, _key);
                    ApplyFormatterToBytes(Encoding.UTF8.GetBytes(StringValue ?? string.Empty));
                    break;
                case "hash":
                    foreach (var kv in await AppServices.KeyOps.GetHashAsync(_session, _key))
                        HashFields.Add(new HashFieldViewModel { Field = kv.Key, Value = kv.Value });
                    break;
                case "list":
                    var list = await AppServices.KeyOps.GetListAsync(_session, _key);
                    for (var i = 0; i < list.Count; i++)
                        ListItems.Add(new ListItemViewModel { Index = i, Value = list[i] });
                    break;
                case "set":
                    foreach (var m in await AppServices.KeyOps.GetSetAsync(_session, _key))
                        SetMembers.Add(m);
                    break;
                case "zset":
                    foreach (var (member, score) in await AppServices.KeyOps.GetZSetAsync(_session, _key))
                        ZSetMembers.Add(new ZSetMemberViewModel { Member = member, Score = score });
                    break;
                case "stream":
                    foreach (var (id, fields) in await AppServices.KeyOps.GetStreamAsync(_session, _key))
                        StreamEntries.Add(new StreamEntryViewModel { Id = id, Fields = string.Join(", ", fields.Select(f => $"{f.Key}={f.Value}")) });
                    break;
                default:
                    try { JsonValue = await AppServices.KeyOps.GetJsonAsync(_session, _key); }
                    catch { StringValue = await AppServices.KeyOps.GetStringAsync(_session, _key); }
                    break;
            }
        }

        private async Task SaveStringAsync()
        {
            if (KeyInfo?.Type == "string")
                await AppServices.KeyOps.SetStringAsync(_session, _key, StringValue);
            else
                await AppServices.KeyOps.SetJsonAsync(_session, _key, JsonValue ?? StringValue);
            await LoadAsync();
        }

        private async Task DeleteKeyAsync() => await AppServices.KeyOps.DeleteKeyAsync(_session, _key);

        private async Task RenameKeyAsync()
        {
            if (string.IsNullOrWhiteSpace(RenameInput) || RenameInput == _key) return;
            await AppServices.KeyOps.RenameKeyAsync(_session, _key, RenameInput);
            Title = RenameInput;
        }

        private async Task SetTtlAsync()
        {
            long? ttl = null;
            if (long.TryParse(TtlInput, out var t)) ttl = t;
            await AppServices.KeyOps.SetTtlAsync(_session, _key, ttl);
            await LoadAsync();
        }

        private async Task DumpKeyAsync() => DumpOutput = await AppServices.KeyOps.DumpKeyAsync(_session, _key);

        private void ApplyFormatter() => ApplyFormatterToBytes(Encoding.UTF8.GetBytes(StringValue ?? string.Empty));

        private void ApplyFormatterToBytes(byte[] data) =>
            FormattedValue = AppServices.Formatters.Format(SelectedFormatter, data, _key);

        public override void Dispose()
        {
            _refreshTimer?.Stop();
            base.Dispose();
        }
    }

    public class HashFieldViewModel
    {
        public string Field { get; set; }
        public string Value { get; set; }
    }

    public class ListItemViewModel
    {
        public long Index { get; set; }
        public string Value { get; set; }
    }

    public class ZSetMemberViewModel
    {
        public string Member { get; set; }
        public double Score { get; set; }
    }

    public class StreamEntryViewModel
    {
        public string Id { get; set; }
        public string Fields { get; set; }
    }
}
