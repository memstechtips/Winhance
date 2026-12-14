using Microsoft.Extensions.DependencyInjection;
using Winhance.UI.Features.Common.Controls;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Optimize.ViewModels;

namespace Winhance.UI.Features.Optimize;

public sealed partial class OptimizePage : SectionPage
{
    public OptimizeViewModel ViewModel { get; }

    protected override ISectionPageViewModel PageViewModel => ViewModel;

    public OptimizePage()
    {
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<OptimizeViewModel>();
        InitializeSectionPage(Shell);
    }
}
