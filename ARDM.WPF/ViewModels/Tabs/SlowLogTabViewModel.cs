using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using ARDM.Core;
using ARDM.Core.Models;
using ARDM.Core.Redis;
using ARDM.WPF.Infrastructure;

namespace ARDM.WPF.ViewModels.Tabs
{
    public class SlowLogTabViewModel : TabItemViewModel
    {
        public ObservableCollection<SlowLogEntry> Entries { get; } = new ObservableCollection<SlowLogEntry>();

        private readonly RedisSession _session;

        public SlowLogTabViewModel(ConnectionModel connection, RedisSession session)
        {
            Connection = connection;
            _session = session;
            Title = LocalizationManager.Instance.Format("SlowLogTabTitleFormat", connection.Name);
            TabType = TabType.SlowLog;
            TabKey = $"slowlog:{connection.Id}";
            RefreshCommand = new AsyncRelayCommand(LoadAsync);
            _ = LoadAsync();
        }

        public override void RefreshLocalizedTitle() =>
            Title = LocalizationManager.Instance.Format("SlowLogTabTitleFormat", Connection.Name);

        public override async void Refresh() => await LoadAsync();

        private async Task LoadAsync()
        {
            if (_session == null) return;
            Entries.Clear();
            var logs = await AppServices.ServerInfo.GetSlowLogAsync(_session);
            foreach (var log in logs) Entries.Add(log);
        }
    }
}
