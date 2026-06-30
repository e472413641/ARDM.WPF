using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using ARDM.Core;
using ARDM.Core.Models;
using ARDM.Core.Redis;
using ARDM.WPF.Infrastructure;

namespace ARDM.WPF.ViewModels.Tabs
{
    public class MemoryAnalysisTabViewModel : TabItemViewModel
    {
        private string _status;
        private bool _isAnalyzing;

        public string Status { get => _status; set => SetProperty(ref _status, value); }
        public bool IsAnalyzing { get => _isAnalyzing; set => SetProperty(ref _isAnalyzing, value); }

        public ObservableCollection<MemoryAnalysisEntry> Entries { get; } = new ObservableCollection<MemoryAnalysisEntry>();
        public ICommand AnalyzeCommand { get; }

        private readonly RedisSession _session;
        private readonly string _pattern;
        private CancellationTokenSource _cts;

        public MemoryAnalysisTabViewModel(ConnectionModel connection, RedisSession session, string pattern)
        {
            Connection = connection;
            _session = session;
            _pattern = pattern ?? "*";
            Title = LocalizationManager.Instance.Format("MemoryTabTitleFormat", connection.Name);
            TabType = TabType.MemoryAnalysis;
            TabKey = $"memory:{connection.Id}";
            AnalyzeCommand = new AsyncRelayCommand(AnalyzeAsync);
        }

        public override void RefreshLocalizedTitle() =>
            Title = LocalizationManager.Instance.Format("MemoryTabTitleFormat", Connection.Name);

        private async Task AnalyzeAsync()
        {
            if (_session == null || IsAnalyzing) return;
            _cts = new CancellationTokenSource();
            IsAnalyzing = true;
            Entries.Clear();
            try
            {
                var progress = new Progress<int>(c => Status = LocalizationManager.Instance.Format("AnalyzedKeysFormat", c));
                var results = await AppServices.ServerInfo.AnalyzeMemoryAsync(
                    _session, _pattern, 10000, progress, _cts.Token);
                foreach (var r in results) Entries.Add(r);
                Status = LocalizationManager.Instance.Format("AnalyzedKeysDoneFormat", Entries.Count);
            }
            finally
            {
                IsAnalyzing = false;
            }
        }

        public override void Dispose()
        {
            _cts?.Cancel();
            base.Dispose();
        }
    }
}
