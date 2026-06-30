using System;
using System.Windows.Input;
using ARDM.Core.Models;
using ARDM.WPF.Infrastructure;

namespace ARDM.WPF.ViewModels
{
    public abstract class TabItemViewModel : NotifyBase, IDisposable
    {
        private string _title;

        public string Title
        {
            get => _title;
            protected set => SetProperty(ref _title, value);
        }

        public TabType TabType { get; protected set; }
        public string TabKey { get; protected set; }
        public ConnectionModel Connection { get; protected set; }
        public ICommand RefreshCommand { get; protected set; }

        public virtual void RefreshLocalizedTitle() { }
        public virtual void Refresh() { RefreshCommand?.Execute(null); }
        public virtual void Dispose() { }
    }
}
