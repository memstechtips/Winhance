using System.Collections.ObjectModel;
using FluentAssertions;
using Moq;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.UI.Features.Common.Interfaces;
using Winhance.UI.Features.Optimize.ViewModels;
using Xunit;
using Winhance.TestSupport;

namespace Winhance.UI.Tests.ViewModels;

public class OptimizeViewModelTests
{
    private readonly Mock<ILogService> _mockLogService;
    private readonly Mock<ILocalizationService> _mockLocalizationService;
    private readonly Mock<IConfigReviewBadgeService> _mockBadgeService;
    private readonly Mock<IConfigReviewModeService> _mockReviewModeService;
    private readonly Mock<ICatalogSettingsRegistry> _mockRegistry = new();
    private readonly Mock<ICatalogScopeProvider> _mockScope = new();
    private readonly Mock<IApplicationModeService> _mockModeService = new();

    public OptimizeViewModelTests()
    {
        _mockLogService = new Mock<ILogService>();
        _mockLocalizationService = new Mock<ILocalizationService>();
        _mockBadgeService = new Mock<IConfigReviewBadgeService>();
        _mockReviewModeService = new Mock<IConfigReviewModeService>();

        _mockLocalizationService.PassThrough();
    }

    private OptimizeViewModel CreateSut(IEnumerable<ISettingsFeatureViewModel>? features = null) =>
        new(
            _mockLogService.Object,
            _mockLocalizationService.Object,
            features ?? CreateFeatureViewModels(),
            _mockBadgeService.Object,
            _mockReviewModeService.Object,
            _mockRegistry.Object,
            _mockScope.Object,
            _mockModeService.Object);

    private IEnumerable<ISettingsFeatureViewModel> CreateFeatureViewModels()
    {
        // One mock per required FeatureId so InitializeSectionMappings succeeds.
        var moduleIds = new[]
        {
            FeatureIds.Privacy,
            FeatureIds.Power,
            FeatureIds.GamingPerformance,
            FeatureIds.Update,
            FeatureIds.Notifications,
            FeatureIds.Sound,
        };

        var viewModels = new List<ISettingsFeatureViewModel>();
        foreach (var moduleId in moduleIds)
        {
            var mock = new Mock<ISettingsFeatureViewModel>();
            mock.Setup(vm => vm.ModuleId).Returns(moduleId);
            mock.Setup(vm => vm.DisplayName).Returns($"{moduleId} Display");
            mock.Setup(vm => vm.SettingsCount).Returns(0);
            mock.Setup(vm => vm.Settings).Returns(new ObservableCollection<SettingItemViewModel>());
            viewModels.Add(mock.Object);
        }

        return viewModels;
    }

    [Fact]
    public void Sections_AreInTheOrderTheUserSees()
    {
        OptimizeViewModel.Sections.Select(s => (s.Key, s.ModuleId)).Should().Equal(
            ("Privacy", FeatureIds.Privacy),
            ("Power", FeatureIds.Power),
            ("Gaming", FeatureIds.GamingPerformance),
            ("Update", FeatureIds.Update),
            ("Notification", FeatureIds.Notifications),
            ("Sound", FeatureIds.Sound));
    }

    [Fact]
    public void LocalizedHeaderProperties_Optimize_ReturnTranslatedStrings()
    {
        _mockLocalizationService.Setup(l => l.GetString("Category_Optimize_Title")).Returns("Optimize");
        _mockLocalizationService.Setup(l => l.GetString("Category_Optimize_StatusText")).Returns("Optimize your system");

        var vm = CreateSut();

        vm.PageTitle.Should().Be("Optimize");
        vm.PageDescription.Should().Be("Optimize your system");
        vm.BreadcrumbRootText.Should().Be("Optimize");
    }
}
