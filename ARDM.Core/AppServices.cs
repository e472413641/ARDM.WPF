using System;
using System.Globalization;
using System.Threading;
using ARDM.Core.Formatters;
using ARDM.Core.Models;
using ARDM.Core.Redis;
using ARDM.Core.Storage;

namespace ARDM.Core
{
    public static class AppServices
    {
        private static readonly Lazy<SettingsStorageService> StorageLazy = new Lazy<SettingsStorageService>(() => new SettingsStorageService());
        private static readonly Lazy<CommandLogService> CommandLogLazy = new Lazy<CommandLogService>(() => new CommandLogService());
        private static readonly Lazy<RedisConnectionService> RedisLazy = new Lazy<RedisConnectionService>(() => new RedisConnectionService(CommandLog));
        private static readonly Lazy<KeyScanService> ScanLazy = new Lazy<KeyScanService>(() => new KeyScanService());
        private static readonly Lazy<KeyOperationsService> KeyOpsLazy = new Lazy<KeyOperationsService>(() => new KeyOperationsService());
        private static readonly Lazy<ServerInfoService> ServerInfoLazy = new Lazy<ServerInfoService>(() => new ServerInfoService());
        private static readonly Lazy<ValueFormatterService> FormattersLazy = new Lazy<ValueFormatterService>(() => new ValueFormatterService());

        public static SettingsStorageService Storage => StorageLazy.Value;
        public static CommandLogService CommandLog => CommandLogLazy.Value;
        public static RedisConnectionService Redis => RedisLazy.Value;
        public static KeyScanService KeyScan => ScanLazy.Value;
        public static KeyOperationsService KeyOps => KeyOpsLazy.Value;
        public static ServerInfoService ServerInfo => ServerInfoLazy.Value;
        public static ValueFormatterService Formatters => FormattersLazy.Value;

        public static AppSettings Settings { get; private set; }

        public static void Initialize()
        {
            Settings = Storage.LoadSettings();
            Formatters.LoadCustomFormatters(Storage.LoadCustomFormatters());
            ApplyCulture(Settings.Language);
        }

        public static void SaveSettings()
        {
            Storage.SaveSettings(Settings);
        }

        public static void ApplyCulture(string language)
        {
            try
            {
                var culture = new CultureInfo(string.IsNullOrEmpty(language) ? "en-US" : language);
                Thread.CurrentThread.CurrentCulture = culture;
                Thread.CurrentThread.CurrentUICulture = culture;
                CultureInfo.DefaultThreadCurrentCulture = culture;
                CultureInfo.DefaultThreadCurrentUICulture = culture;
            }
            catch
            {
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            }
        }
    }
}
