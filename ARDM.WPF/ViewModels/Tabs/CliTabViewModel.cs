using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using ARDM.Core.Models;
using ARDM.Core.Redis;
using ARDM.WPF.Infrastructure;
using StackExchange.Redis;

namespace ARDM.WPF.ViewModels.Tabs
{
    public class CliTabViewModel : TabItemViewModel
    {
        private string _input = string.Empty;
        private string _output = string.Empty;
        private bool _isMonitoring;

        public string Input { get => _input; set => SetProperty(ref _input, value); }
        public string Output { get => _output; set => SetProperty(ref _output, value); }
        public bool IsMonitoring { get => _isMonitoring; set => SetProperty(ref _isMonitoring, value); }

        public ICommand ExecuteCommand { get; }
        public ICommand ClearCommand { get; }

        private readonly RedisSession _session;

        public CliTabViewModel(ConnectionModel connection, RedisSession session)
        {
            Connection = connection;
            _session = session;
            Title = LocalizationManager.Instance.Format("CliTabTitleFormat", connection.Name);
            TabType = TabType.Cli;
            TabKey = $"cli:{connection.Id}";
            ExecuteCommand = new AsyncRelayCommand(ExecuteAsync);
            ClearCommand = new RelayCommand(() => Output = string.Empty);
        }

        public override void RefreshLocalizedTitle() =>
            Title = LocalizationManager.Instance.Format("CliTabTitleFormat", Connection.Name);

        private async Task ExecuteAsync()
        {
            if (_session == null || string.IsNullOrWhiteSpace(Input)) return;
            var cmd = Input.Trim();
            Input = string.Empty;

            if (cmd.Equals("MONITOR", StringComparison.OrdinalIgnoreCase))
            {
                await StartMonitorAsync();
                return;
            }

            try
            {
                var result = _session.ExecuteRaw(cmd);
                AppendOutput($"> {cmd}\r\n{FormatResult(result)}\r\n");
            }
            catch (Exception ex)
            {
                AppendOutput($"> {cmd}\r\n(error) {ex.Message}\r\n");
            }
        }

        private async Task StartMonitorAsync()
        {
            if (IsMonitoring) return;
            IsMonitoring = true;
            AppendOutput("> MONITOR\r\nNote: Full MONITOR streaming uses a dedicated connection. Sending MONITOR command...\r\n");
            try
            {
                _session.ExecuteRaw("MONITOR");
            }
            catch (Exception ex)
            {
                AppendOutput($"Monitor: {ex.Message}\r\n");
            }
            finally { IsMonitoring = false; }
            await Task.CompletedTask;
        }

        private static string FormatResult(RedisResult result)
        {
            if (result.IsNull) return "(nil)";
            if (result.Resp2Type == ResultType.Array)
            {
                var sb = new StringBuilder();
                foreach (var item in (RedisResult[])result)
                    sb.AppendLine(FormatResult(item));
                return sb.ToString();
            }
            return result.ToString();
        }

        private void AppendOutput(string text) => Output += text;

        public override void Dispose() => base.Dispose();
    }
}
