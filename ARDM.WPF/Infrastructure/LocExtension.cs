using System;
using System.Windows.Data;
using System.Windows.Markup;

namespace ARDM.WPF.Infrastructure
{
    [MarkupExtensionReturnType(typeof(BindingExpression))]
    public class LocExtension : MarkupExtension
    {
        public string Key { get; set; }

        public LocExtension() { }

        public LocExtension(string key) => Key = key;

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            if (string.IsNullOrEmpty(Key))
                return string.Empty;

            var binding = new Binding(nameof(LocalizationManager.RefreshToken))
            {
                Source = LocalizationManager.Instance,
                Mode = BindingMode.OneWay,
                Converter = LocConverter.Instance,
                ConverterParameter = Key
            };

            return binding.ProvideValue(serviceProvider);
        }
    }
}
