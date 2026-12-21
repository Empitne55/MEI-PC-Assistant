using System.Windows.Data;
using System.Windows.Markup;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.Localization;

/// <summary>Markup extension для статических строк: Text="{loc:Loc Nav_Home}".</summary>
[MarkupExtensionReturnType(typeof(BindingBase))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(string key) => Key = key;

    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = LocalizationManager.Instance,
            Mode = BindingMode.OneWay
        };
        return binding.ProvideValue(serviceProvider);
    }
}
