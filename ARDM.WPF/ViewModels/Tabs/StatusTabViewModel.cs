using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using ARDM.Core;
using ARDM.Core.Models;
using ARDM.Core.Redis;
using ARDM.WPF.Infrastructure;

namespace ARDM.WPF.ViewModels.Tabs
{
    public class StatusTabViewModel : TabItemViewModel
    {
        private bool _autoRefresh;

        public bool AutoRefresh { get => _autoRefresh; set => SetProperty(ref _autoRefresh, value); }
        public ObservableCollection<KeyValueDisplay> InfoItems { get; } = new ObservableCollection<KeyValueDisplay>();

        private readonly RedisSession _session;

        public StatusTabViewModel(ConnectionModel connection, RedisSession session)
        {
            Connection = connection;
            _session = session;
            Title = LocalizationManager.Instance.Format("StatusTabTitleFormat", connection.Name);
            TabType = TabType.Status;
            TabKey = $"status:{connection.Id}";
            RefreshCommand = new AsyncRelayCommand(LoadAsync);
            _ = LoadAsync();
        }

        public override void RefreshLocalizedTitle() =>
            Title = LocalizationManager.Instance.Format("StatusTabTitleFormat", Connection.Name);

        public override async void Refresh() => await LoadAsync();

        private async Task LoadAsync()
        {
            if (_session == null) return;
            InfoItems.Clear();
            var info = await AppServices.ServerInfo.GetInfoAsync(_session);
            foreach (var kv in info.OrderBy(k => k.Key))
                InfoItems.Add(new KeyValueDisplay { Key = kv.Key, Value = kv.Value });
        }
    }

    public class KeyValueDisplay
    {
        public string Key { get; set; }
        public string Value { get; set; }
    }
}
