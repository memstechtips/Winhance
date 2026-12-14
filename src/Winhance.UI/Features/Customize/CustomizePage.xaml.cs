using Microsoft.Extensions.DependencyInjection;
using Winhance.UI.Features.Common.Controls;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Customize.ViewModels;

namespace Winhance.UI.Features.Customize;

public sealed partial class CustomizePage : SectionPage
{
    public CustomizeViewModel ViewModel { get; }

    protected override ISectionPageViewModel PageViewModel => ViewModel;

    public CustomizePage()
    {
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<CustomizeViewModel>();
        InitializeSectionPage(Shell);
    }
}
