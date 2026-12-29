using System;
using System.IO;
using System.Linq;
using WorldView.Desktop.Rendering;
using WorldView.Desktop.Settings;
using WorldView.Desktop.ViewModels;
using Xunit;

namespace WorldView.Desktop.Tests.Settings;

public sealed class AppSettingsTests
{
    [Fact]
    public void JsonStore_DefaultsToOffAndFallsBackOnCorruptFile()
    {
        var root = Path.Combine(Path.GetTempPath(), "worldview-app-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new JsonAppSettingsStore(root);
            var defaults = store.Load();
            Assert.False(defaults.LowZoomPerformanceModeEnabled);
            Assert.Equal(AppSettingsService.DefaultVisibleSetBudget, defaults.LowZoomMaxDrawItems);

            var preferencesDir = Path.Combine(root, "preferences");
            Directory.CreateDirectory(preferencesDir);
            File.WriteAllText(Path.Combine(preferencesDir, "app-settings.json"), "{ invalid json");
            Assert.False(new JsonAppSettingsStore(root).Load().LowZoomPerformanceModeEnabled);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void JsonStore_NormalizesUnsupportedBudgetToDefault()
    {
        var root = Path.Combine(Path.GetTempPath(), "worldview-app-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            var preferencesDir = Path.Combine(root, "preferences");
            Directory.CreateDirectory(preferencesDir);
            File.WriteAllText(
                Path.Combine(preferencesDir, "app-settings.json"),
                "{\"LowZoomPerformanceModeEnabled\":true,\"LowZoomMaxDrawItems\":1234}");
            var loaded = new JsonAppSettingsStore(root).Load();
            Assert.True(loaded.LowZoomPerformanceModeEnabled);
            Assert.Equal(AppSettingsService.DefaultVisibleSetBudget, loaded.LowZoomMaxDrawItems);
            var service = new AppSettingsService(new JsonAppSettingsStore(root));
            Assert.Equal(AppSettingsService.DefaultVisibleSetBudget, service.EffectiveVisibleSetPolicy!.MaxDrawItems);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Service_RejectsUnsupportedBudget()
    {
        var root = Path.Combine(Path.GetTempPath(), "worldview-app-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = new AppSettingsService(new JsonAppSettingsStore(root));
            Assert.Throws<ArgumentOutOfRangeException>(() => service.SetLowZoomMaxDrawItems(1234));
            Assert.Equal(AppSettingsService.DefaultVisibleSetBudget, service.LowZoomMaxDrawItems);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Service_TogglesPolicyAndRoundTripsPersistedBudget()
    {
        var root = Path.Combine(Path.GetTempPath(), "worldview-app-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new JsonAppSettingsStore(root);
            var service = new AppSettingsService(store);
            Assert.False(service.LowZoomPerformanceModeEnabled);
            Assert.Null(service.EffectiveVisibleSetPolicy);
            service.SetLowZoomPerformanceModeEnabled(true);
            service.SetLowZoomMaxDrawItems(20_000);
            var policy = service.EffectiveVisibleSetPolicy;
            Assert.NotNull(policy);
            Assert.Equal(PreparedViewportRuntimeConfig.OverviewVisibleSetPolicyVersion, policy!.PolicyVersion);
            Assert.Equal(20_000, policy.MaxDrawItems);

            var reloaded = new AppSettingsService(new JsonAppSettingsStore(root));
            Assert.True(reloaded.LowZoomPerformanceModeEnabled);
            Assert.Equal(20_000, reloaded.LowZoomMaxDrawItems);
            Assert.Equal(20_000, reloaded.EffectiveVisibleSetPolicy!.MaxDrawItems);

            reloaded.SetLowZoomPerformanceModeEnabled(false);
            Assert.Null(reloaded.EffectiveVisibleSetPolicy);
            Assert.False(new AppSettingsService(new JsonAppSettingsStore(root)).LowZoomPerformanceModeEnabled);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ViewModel_SettingsPageChangesPersistAndFeedNewMapPreparedConfig()
    {
        var root = Path.Combine(Path.GetTempPath(), "worldview-app-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = new AppSettingsService(new JsonAppSettingsStore(root));
            var vm = new ProjectWorkspaceViewModel(
                null!, null, null, null!,
                preparedPresentationConfig: PreparedViewportRuntimeConfig.BenchmarkCandidate,
                appSettings: service);

            Assert.False(vm.IsLowZoomPerformanceModeEnabled);
            Assert.Null(vm.CreateEffectivePreparedConfig()!.OverviewVisibleSetPolicy);

            vm.IsLowZoomPerformanceModeEnabled = true;
            Assert.Equal(50_000, vm.CreateEffectivePreparedConfig()!.OverviewVisibleSetPolicy!.MaxDrawItems);

            vm.SelectedLowZoomBudget = vm.LowZoomBudgetOptions.Single(o => o.MaxDrawItems == 20_000);
            Assert.Equal(20_000, vm.CreateEffectivePreparedConfig()!.OverviewVisibleSetPolicy!.MaxDrawItems);
            Assert.True(new AppSettingsService(new JsonAppSettingsStore(root)).LowZoomPerformanceModeEnabled);
            Assert.Equal(20_000, new AppSettingsService(new JsonAppSettingsStore(root)).LowZoomMaxDrawItems);

            // Explicit env override (non-null policy already on the base config) wins over settings.
            var envVm = new ProjectWorkspaceViewModel(
                null!, null, null, null!,
                preparedPresentationConfig: PreparedViewportRuntimeConfig.BenchmarkCandidate with
                {
                    OverviewVisibleSetPolicy = PreparedViewportRuntimeConfig.ParseVisibleSetBudget("1234"),
                },
                appSettings: service);
            Assert.Equal(1234, envVm.CreateEffectivePreparedConfig()!.OverviewVisibleSetPolicy!.MaxDrawItems);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}