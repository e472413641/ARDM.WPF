using System;
using System.ComponentModel;
using System.Globalization;
using System.Resources;
using System.Threading;
using ARDM.WPF.Resources;

namespace ARDM.WPF.Infrastructure
{
    public sealed class LocalizationManager : INotifyPropertyChanged
    {
        public static LocalizationManager Instance { get; } = new LocalizationManager();

        private readonly ResourceManager _resourceManager = new ResourceManager(typeof(Strings));
        private CultureInfo _culture = CultureInfo.GetCultureInfo("en-US");
        private int _refreshToken;

        public int RefreshToken
        {
            get => _refreshToken;
            private set
            {
                _refreshToken = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RefreshToken)));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        public event EventHandler LanguageChanged;

        private LocalizationManager() { }

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            return _resourceManager.GetString(key, _culture) ?? key;
        }

        public string Format(string key, params object[] args)
        {
            var format = Get(key);
            return args == null || args.Length == 0 ? format : string.Format(_culture, format, args);
        }

        public void SetCulture(string cultureName)
        {
            try
            {
                _culture = new CultureInfo(string.IsNullOrEmpty(cultureName) ? "en-US" : cultureName);
            }
            catch
            {
                _culture = CultureInfo.GetCultureInfo("en-US");
            }

            Thread.CurrentThread.CurrentCulture = _culture;
            Thread.CurrentThread.CurrentUICulture = _culture;
            CultureInfo.DefaultThreadCurrentCulture = _culture;
            CultureInfo.DefaultThreadCurrentUICulture = _culture;

            RefreshToken++;
            LanguageChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
