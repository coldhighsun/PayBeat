using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using AwesomeAssertions;
using PayBeat.App.Platform;
using PayBeat.App.Services;
using PayBeat.App.Tests.Fakes;
using Xunit;

namespace PayBeat.App.Tests.Services;

/// <summary>
/// Tests for the windows <see cref="AppWindowService"/> opens.
/// </summary>
public sealed class AppWindowServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "PayBeatTests", Guid.NewGuid().ToString("N"));

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [AvaloniaFact]
    public void OpenSettings_WidgetHidden_OpensWithoutOwner()
    {
        using var desktop = new ClassicDesktopStyleApplicationLifetime();
        // In the None display mode the widget is never shown but keeps its always-on-top flag.
        var widget = new Window { Topmost = true };
        var service = new AppWindowService(
            new SettingsService(Path.Combine(_dir, "settings.json")),
            new FakeStartupService(),
            new NullHotkeyService(),
            new NullMenuBarTitle(),
            desktop)
        {
            MainWindow = widget,
            SettingsApplier = new FakeSettingsApplier(),
        };

        var open = () => service.OpenSettings();

        open.Should().NotThrow();
        service.CloseSettings();
    }
}
