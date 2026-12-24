using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using AwesomeAssertions;
using PayBeat.App.Models;
using PayBeat.App.Services;
using PayBeat.App.Tests.Fakes;
using PayBeat.App.ViewModels;
using Xunit;

namespace PayBeat.App.Tests.Services;

/// <summary>
/// Tests for the earnings text <see cref="TrayIconService"/> shows next to the tray icon.
/// </summary>
public sealed class TrayIconServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "PayBeatTests", Guid.NewGuid().ToString("N"));
    private readonly FakeMenuBarTitle _title = new();

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [AvaloniaFact]
    public void MenuBarTitle_Enabled_ShowsEarnings()
    {
        using var vm = CreateViewModel(new SalarySettings());
        using var tray = new TrayIconService(vm, () => { }, _title);

        _title.Title.Should().Be(vm.EarnedFormatted);
    }

    [AvaloniaFact]
    public void MenuBarTitle_EarningsChange_IsUpdated()
    {
        var settings = CreateSettings(new SalarySettings { Currency = "¥" });
        using var vm = new MainViewModel(settings, new FakeWindowService());
        using var tray = new TrayIconService(vm, () => { }, _title);

        settings.Save(new SalarySettings { Currency = "$" });
        vm.ReloadSettings();

        _title.Title.Should().StartWith("$").And.Be(vm.EarnedFormatted);
    }

    [AvaloniaFact]
    public void MenuBarTitle_Disabled_IsEmpty()
    {
        using var vm = CreateViewModel(new SalarySettings { ShowAmountInMenuBar = false });
        using var tray = new TrayIconService(vm, () => { }, _title);

        _title.Title.Should().BeNull();
    }

    [AvaloniaFact]
    public void MenuBarTitle_HiddenAndShownAgain_IsClearedAndRestored()
    {
        using var vm = CreateViewModel(new SalarySettings());
        using var tray = new TrayIconService(vm, () => { }, _title);

        tray.SetHidden(true);
        _title.Title.Should().BeNull();

        tray.SetHidden(false);
        _title.Title.Should().Be(vm.EarnedFormatted);
    }

    [AvaloniaFact]
    public void MenuBarTitle_SettingChanged_FollowsReload()
    {
        var settings = CreateSettings(new SalarySettings());
        using var vm = new MainViewModel(settings, new FakeWindowService());
        using var tray = new TrayIconService(vm, () => { }, _title);

        settings.Save(new SalarySettings { ShowAmountInMenuBar = false });
        vm.ReloadSettings();

        _title.Title.Should().BeNull();
    }

    [AvaloniaFact]
    public void AmountMenuItem_Click_TogglesTitleCheckMarkAndSetting()
    {
        var settings = CreateSettings(new SalarySettings());
        using var vm = new MainViewModel(settings, new FakeWindowService());
        using var tray = new TrayIconService(vm, () => { }, _title);
        var item = TrayIcon.GetIcons(Application.Current!)![0].Menu!.Items
            .OfType<NativeMenuItem>()
            .Single(i => i.Command == vm.ToggleAmountInMenuBarCommand);

        item.IsChecked.Should().BeTrue();
        item.Command!.Execute(null);

        item.IsChecked.Should().BeFalse();
        _title.Title.Should().BeNull();
        settings.Load().ShowAmountInMenuBar.Should().BeFalse();

        item.Command.Execute(null);

        item.IsChecked.Should().BeTrue();
        _title.Title.Should().Be(vm.EarnedFormatted);
    }

    [AvaloniaFact]
    public void AmountMenuItem_UnsupportedPlatform_IsNotInTheMenu()
    {
        using var vm = CreateViewModel(new SalarySettings());
        using var tray = new TrayIconService(vm, () => { }, new FakeMenuBarTitle { IsSupported = false });

        TrayIcon.GetIcons(Application.Current!)![0].Menu!.Items
            .OfType<NativeMenuItem>()
            .Should().NotContain(i => i.Command == vm.ToggleAmountInMenuBarCommand);
    }

    [AvaloniaFact]
    public void AmountToggle_WhileSettingsOpen_SurvivesSave()
    {
        var settings = CreateSettings(new SalarySettings());
        using var vm = new MainViewModel(settings, new FakeWindowService());
        using var settingsVm = new SettingsViewModel(settings, vm, new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());

        vm.ToggleAmountInMenuBarCommand.Execute(null);
        settingsVm.ShowAmountInMenuBar.Should().BeFalse();
        settingsVm.SaveCommand.Execute(null);

        settings.Load().ShowAmountInMenuBar.Should().BeFalse();
    }

    [AvaloniaFact]
    public void UnsavedCheckBoxEdit_SurvivesReloadFromTheMenu()
    {
        var settings = CreateSettings(new SalarySettings());
        using var vm = new MainViewModel(settings, new FakeWindowService());
        using var settingsVm = new SettingsViewModel(settings, vm, new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());
        settingsVm.ShowAmountInMenuBar = false;

        vm.SetMiniModeCommand.Execute(null);

        settingsVm.ShowAmountInMenuBar.Should().BeFalse();
    }

    [AvaloniaFact]
    public void AmountToggle_SaveFails_LeavesTheTitle()
    {
        var settings = CreateSettings(new SalarySettings());
        using var vm = new MainViewModel(settings, new FakeWindowService());
        using var tray = new TrayIconService(vm, () => { }, _title);
        var path = Path.Combine(_dir, "settings.json");
        File.Delete(path);
        Directory.CreateDirectory(path);

        vm.ToggleAmountInMenuBarCommand.Execute(null);

        vm.ShowAmountInMenuBar.Should().BeTrue();
        _title.Title.Should().Be(vm.EarnedFormatted);
    }

    private MainViewModel CreateViewModel(SalarySettings seed) =>
        new(CreateSettings(seed), new FakeWindowService());

    private SettingsService CreateSettings(SalarySettings seed)
    {
        var service = new SettingsService(Path.Combine(_dir, "settings.json"));
        service.Save(seed);
        return service;
    }
}
