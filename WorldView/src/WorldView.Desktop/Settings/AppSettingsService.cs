using System;
using System.Collections.Generic;
using WorldView.Desktop.Rendering;
using WorldView.Presentation.Scene.Preparation;

namespace WorldView.Desktop.Settings;

/// <summary>One selectable low-zoom draw budget shown in the Settings page.</summary>
public sealed record LowZoomBudgetOption(int MaxDrawItems, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Product-level application settings service. Persists user preferences and projects them
/// onto Prepared runtime policies; defaults stay identity full-detail.
/// </summary>
public sealed class AppSettingsService
{
    public const int DefaultVisibleSetBudget = 50_000;

    public static IReadOnlyList<LowZoomBudgetOption> BudgetOptions { get; } = new[]
    {
        new LowZoomBudgetOption(50_000, "50,000（推荐，保留细节最多）"),
        new LowZoomBudgetOption(20_000, "20,000（更省性能）"),
    };

    internal static bool IsSupportedBudget(int maxDrawItems)
    {
        for (var index = 0; index < BudgetOptions.Count; index++)
        {
            if (BudgetOptions[index].MaxDrawItems == maxDrawItems)
                return true;
        }
        return false;
    }

    private readonly JsonAppSettingsStore _store;
    private AppSettings _current;

    public AppSettingsService(JsonAppSettingsStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _current = store.Load();
    }

    public event Action? Changed;

    public bool LowZoomPerformanceModeEnabled => _current.LowZoomPerformanceModeEnabled;

    public int LowZoomMaxDrawItems => _current.LowZoomMaxDrawItems;

    public OverviewVisibleSetPolicy? EffectiveVisibleSetPolicy
        => _current.LowZoomPerformanceModeEnabled
            ? new OverviewVisibleSetPolicy(
                PreparedViewportRuntimeConfig.OverviewVisibleSetPolicyVersion,
                _current.LowZoomMaxDrawItems)
            : null;

    public void SetLowZoomPerformanceModeEnabled(bool enabled)
    {
        if (_current.LowZoomPerformanceModeEnabled == enabled)
            return;
        _current = _current with { LowZoomPerformanceModeEnabled = enabled };
        SaveAndNotify();
    }

    public void SetLowZoomMaxDrawItems(int maxDrawItems)
    {
        if (maxDrawItems < 1)
            throw new ArgumentOutOfRangeException(nameof(maxDrawItems), "MaxDrawItems must be positive.");
        if (!IsSupportedBudget(maxDrawItems))
            throw new ArgumentOutOfRangeException(
                nameof(maxDrawItems), "MaxDrawItems must be one of the supported budget options.");
        if (_current.LowZoomMaxDrawItems == maxDrawItems)
            return;
        _current = _current with { LowZoomMaxDrawItems = maxDrawItems };
        SaveAndNotify();
    }

    private void SaveAndNotify()
    {
        _store.Save(_current);
        Changed?.Invoke();
    }
}
