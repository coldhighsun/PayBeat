using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PayBeat.App.Models;
using PayBeat.App.Platform;
using PayBeat.App.Services;
using PayBeat.App.Tests.Fakes;
using PayBeat.App.ViewModels;
using PayBeat.App.Views;

namespace PayBeat.App.Tests.Views;

/// <summary>
/// Headless smoke tests: every window must load its XAML, bind to its view model and render a frame.
/// Set <c>PAYBEAT_TEST_SHOTS</c> to a directory to also save the rendered frames as PNG files.
/// </summary>
public sealed class ViewSmokeTests : IDisposable
{
    /// <summary>
    /// Temporary settings location so tests never touch the real user settings.
    /// </summary>
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"PayBeatTests-{Guid.NewGuid():N}");

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    /// <summary>
    /// Verifies the widget renders in every visible display mode.
    /// </summary>
    /// <param name="mode">Display mode to render.</param>
    [AvaloniaTheory]
    [InlineData(DisplayMode.Normal)]
    [InlineData(DisplayMode.Mini)]
    [InlineData(DisplayMode.Flex)]
    public void MainWindow_DisplayMode_RendersFrame(DisplayMode mode)
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = mode, DailySalary = 596.25m, Currency = "$" });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };

        window.Show();
        if (mode == DisplayMode.Flex)
        {
            window.Width = 1280;
            window.Height = 720;
        }

        var frame = Render(window, $"main-{mode}");

        frame.Should().NotBeNull();
        frame!.PixelSize.Width.Should().BeGreaterThan(0);
        window.Close();
    }

    /// <summary>
    /// Verifies the mini widget is only as wide as the full daily salary text, so it never resizes during the day.
    /// </summary>
    [AvaloniaFact]
    public void MainWindow_MiniMode_WidthFollowsDailySalaryText()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = DisplayMode.Mini, DailySalary = 596.25m, Currency = "$" });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        window.Bounds.Width.Should().BeLessThan(120);
        window.Close();
    }

    /// <summary>
    /// Verifies the mini widget settles on its content width right away instead of shrinking step by step
    /// from its initial size (the progress bar's indicator width used to feed back into the window width).
    /// </summary>
    [AvaloniaFact]
    public void MainWindow_MiniMode_FirstLayout_SettlesWithoutStepwiseShrink()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));

        // A work window around the clock on every day keeps the progress strictly between 0 and 1.
        settings.Save(new SalarySettings
        {
            DisplayMode = DisplayMode.Mini,
            DailySalary = 596.25m,
            Currency = "$",
            WorkStart = new TimeOnly(0, 0),
            WorkEnd = new TimeOnly(23, 59),
            WorkOnWeekends = true,
        });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };

        var widths = new List<double>();
        window.SizeChanged += (_, e) => widths.Add(e.NewSize.Width);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        // The first entry is the platform's default window size; the window must then settle on its content
        // width in a couple of layout passes instead of shrinking step by step.
        widths.Count.Should().BeLessThanOrEqualTo(3, $"the widths were {string.Join(", ", widths)}");        window.Bounds.Width.Should().BeLessThan(120);
        window.Close();
    }

    /// <summary>
    /// Verifies the mini progress fill is scaled to the view model's workday progress.
    /// </summary>
    [AvaloniaFact]
    public void MiniView_ProgressChanges_ScalesProgressFill()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings
        {
            DisplayMode = DisplayMode.Mini,
            DailySalary = 596.25m,
            Currency = "$",
            WorkStart = new TimeOnly(0, 0),
            WorkEnd = new TimeOnly(23, 59),
            WorkOnWeekends = true,
        });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        var fill = window.GetVisualDescendants().OfType<MiniView>().Single().FindControl<Border>("ProgressFill")!;
        var scale = (Avalonia.Media.ScaleTransform)fill.RenderTransform!;

        viewModel.Progress.Should().BeInRange(0.0001, 0.9999);
        scale.ScaleX.Should().BeApproximately(viewModel.Progress, 0.0001);
        window.Close();
    }

    /// <summary>
    /// Verifies the settings window renders with its view model and every tab.
    /// </summary>
    /// <param name="tabIndex">Index of the tab to select.</param>
    /// <param name="language">Language code to apply.</param>
    /// <param name="theme">Theme code to apply.</param>
    [AvaloniaTheory]
    [InlineData(0, "en", "dark")]
    [InlineData(1, "en", "dark")]
    [InlineData(2, "en", "dark")]
    [InlineData(3, "en", "dark")]
    [InlineData(0, "zh-CN", "light")]
    [InlineData(1, "zh-CN", "light")]
    [InlineData(2, "zh-CN", "light")]
    [InlineData(3, "zh-CN", "light")]
    public void SettingsWindow_EachTab_RendersFrame(int tabIndex, string language, string theme)
    {
        PrepareApplication(language, theme);
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        var viewModel = new SettingsViewModel(settings, new FakeSettingsApplier(), new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());
        var window = new SettingsWindow { DataContext = viewModel };

        window.Show();
        window.FindControl<TabControl>("SettingsTabs")!.SelectedIndex = tabIndex;
        var frame = Render(window, $"settings-{tabIndex}-{language}-{theme}");

        frame.Should().NotBeNull();
        window.Close();
    }

    /// <summary>
    /// Verifies clicking a drop-down opens it instead of starting a window drag.
    /// </summary>
    /// <param name="tabIndex">Tab that hosts the combo box.</param>
    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(3)]
    public void SettingsWindow_ClickComboBox_OpensDropDown(int tabIndex)
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        var viewModel = new SettingsViewModel(settings, new FakeSettingsApplier(), new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());
        var window = new SettingsWindow { DataContext = viewModel };
        window.Show();
        window.FindControl<TabControl>("SettingsTabs")!.SelectedIndex = tabIndex;
        Dispatcher.UIThread.RunJobs();
        var combo = window.GetVisualDescendants().OfType<ComboBox>().First(c => c.IsEffectivelyVisible);
        var center = CenterInWindow(combo, window);

        window.MouseDown(center, Avalonia.Input.MouseButton.Left);
        window.MouseUp(center, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        combo.IsDropDownOpen.Should().BeTrue();
        window.Close();
    }

    /// <summary>
    /// Verifies each notification kind renders a toast and tags it with the matching style class.
    /// </summary>
    /// <param name="kind">Notification kind under test.</param>
    /// <param name="expectedClass">Style class expected on the toast root.</param>
    [AvaloniaTheory]
    [InlineData(NotificationKind.Success, "success")]
    [InlineData(NotificationKind.Reminder, "reminder")]
    [InlineData(NotificationKind.Info, "info")]
    public void ToastWindow_Kind_AppliesMatchingClass(NotificationKind kind, string expectedClass)
    {
        PrepareApplication("en", "dark");
        var window = new ToastWindow("Title", "Body", TimeSpan.FromSeconds(30), kind);

        window.Show();
        var root = window.FindControl<Border>("RootBorder")!;
        var frame = Render(window, $"toast-{expectedClass}");

        root.Classes.Should().Contain(expectedClass);
        frame.Should().NotBeNull();
        window.Close();
    }

    /// <summary>
    /// Verifies the widget options are disabled only while no widget is shown.
    /// </summary>
    [AvaloniaFact]
    public void SettingsWindow_NoneMode_DisablesWidgetOptions()
    {
        PrepareApplication("zh-CN", "light");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        var viewModel = new SettingsViewModel(settings, new FakeSettingsApplier(), new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());
        var window = new SettingsWindow { DataContext = viewModel };
        window.Show();
        window.FindControl<TabControl>("SettingsTabs")!.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();
        var options = window.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Classes.Contains("widgetOptions"));

        options.IsEnabled.Should().BeTrue();

        viewModel.IsNoneMode = true;
        Render(window, "settings-2-none-zh-CN-light");

        options.IsEnabled.Should().BeFalse();
        // The theme applies to every window, so it stays available.
        window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.IsVisible).IsEffectivelyEnabled.Should().BeTrue();
        window.Close();
    }

    /// <summary>
    /// Verifies the window is shortened only on a screen too small for it.
    /// </summary>
    [AvaloniaFact]
    public void SettingsWindow_FitToWorkArea_ShrinksOnlyWhenTooTall()
    {
        PrepareApplication("zh-CN", "light");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        var viewModel = new SettingsViewModel(settings, new FakeSettingsApplier(), new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());
        var window = new SettingsWindow { DataContext = viewModel };
        window.Show();
        var fullHeight = window.Height;

        window.FitToWorkArea(new Avalonia.PixelRect(0, 0, 1920, 1600), 1.5);
        window.Height.Should().Be(fullHeight);

        window.FitToWorkArea(new Avalonia.PixelRect(0, 0, 1920, 1008), 1.5);
        window.Height.Should().Be(672);
        Render(window, "settings-0-short-zh-CN-light");

        window.Close();
    }

    /// <summary>
    /// Verifies the settings title-bar close button runs the cancel command.
    /// </summary>
    [AvaloniaFact]
    public void SettingsWindow_TitleCloseButton_UsesCancelCommand()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        var viewModel = new SettingsViewModel(settings, new FakeSettingsApplier(), new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());
        var window = new SettingsWindow { DataContext = viewModel };

        window.Show();
        var button = window.FindControl<Button>("TitleCloseButton")!;

        button.Command.Should().BeSameAs(viewModel.CancelCommand);
        window.Close();
    }

    /// <summary>
    /// Verifies keyboard focus draws a visible ring on check boxes, radio buttons and tab headers.
    /// </summary>
    [AvaloniaFact]
    public void SettingsWindow_KeyboardFocus_ShowsFocusRing()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        var viewModel = new SettingsViewModel(settings, new FakeSettingsApplier(), new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());
        var window = new SettingsWindow { DataContext = viewModel };

        window.Show();
        var tabs = window.FindControl<TabControl>("SettingsTabs")!;
        tabs.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();
        var radio = window.GetVisualDescendants().OfType<RadioButton>().First(r => r.IsVisible);
        var checkBox = window.GetVisualDescendants().OfType<CheckBox>().First(c => c.IsVisible);

        radio.Focus(Avalonia.Input.NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();
        var ring = radio.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().First(e => e.Name == "OuterEllipse");
        ring.StrokeThickness.Should().Be(2);

        checkBox.Focus(Avalonia.Input.NavigationMethod.Tab);
        Dispatcher.UIThread.RunJobs();
        var box = checkBox.GetVisualDescendants().OfType<Border>().First(b => b.Name == "NormalRectangle");
        box.BorderThickness.Left.Should().Be(2);
        window.Close();
    }

    /// <summary>
    /// Verifies the live amount in every display mode uses tabular digits so it does not jitter.
    /// </summary>
    /// <param name="mode">Display mode under test.</param>
    [AvaloniaTheory]
    [InlineData(DisplayMode.Normal)]
    [InlineData(DisplayMode.Mini)]
    [InlineData(DisplayMode.Flex)]
    public void MainWindow_AmountText_UsesTabularDigits(DisplayMode mode)
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = mode, DailySalary = 596.25m, Currency = "$" });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        var amount = window.GetVisualDescendants().OfType<TextBlock>()
            .First(t => t.IsEffectivelyVisible && t.Text == viewModel.EarnedFormatted);

        amount.FontFeatures.Should().NotBeNull();
        amount.FontFeatures!.Select(f => f.Tag).Should().Contain("tnum");
        window.Close();
    }

    /// <summary>
    /// Verifies the opacity setting fades only the widget background, never the window and its text.
    /// </summary>
    /// <param name="mode">Display mode under test.</param>
    [AvaloniaTheory]
    [InlineData(DisplayMode.Normal)]
    [InlineData(DisplayMode.Mini)]
    [InlineData(DisplayMode.Flex)]
    public void MainWindow_Opacity_AppliesToBackgroundOnly(DisplayMode mode)
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = mode, Opacity = 0.4 });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        var amount = window.GetVisualDescendants().OfType<TextBlock>()
            .First(t => t.IsEffectivelyVisible && t.Text == viewModel.EarnedFormatted);

        window.Opacity.Should().Be(1.0);
        amount.GetSelfAndVisualAncestors().Should().OnlyContain(v => v.Opacity == 1.0);
        window.GetVisualDescendants().Should().Contain(v => v.IsEffectivelyVisible && v.Opacity == 0.4);
        window.Close();
    }

    /// <summary>
    /// Verifies the glyph-only buttons of the settings window have screen reader names.
    /// </summary>
    [AvaloniaFact]
    public void SettingsWindow_GlyphButtons_HaveAutomationNames()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        var viewModel = new SettingsViewModel(settings, new FakeSettingsApplier(), new FakeStartupService(), new FakeWindowService(), new FakeAppearanceService());
        var window = new SettingsWindow { DataContext = viewModel };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        var buttons = window.GetVisualDescendants().OfType<Button>()
            .Where(b => b.Content is "✕" or "▲" or "▼")
            .ToList();

        buttons.Should().HaveCountGreaterThan(1);
        buttons.Should().OnlyContain(b => !string.IsNullOrEmpty(AutomationProperties.GetName(b)));
        window.Close();
    }

    /// <summary>
    /// Verifies the message window renders its text.
    /// </summary>
    [AvaloniaFact]
    public void MessageWindow_WithText_RendersFrame()
    {
        PrepareApplication("zh-CN", "light");
        var window = new MessageWindow("PayBeat", LocalizationService.Get("Error.AlreadyRunning"));

        window.Show();
        var frame = Render(window, "message-light");

        frame.Should().NotBeNull();
        window.Close();
    }

    /// <summary>
    /// Verifies the about window renders in both themes.
    /// </summary>
    [AvaloniaTheory]
    [InlineData("dark")]
    [InlineData("light")]
    public void AboutWindow_RendersFrame(string theme)
    {
        PrepareApplication("en", theme);
        var window = new AboutWindow();

        window.Show();
        var frame = Render(window, $"about-{theme}");

        frame.Should().NotBeNull();
        window.Close();
    }

    /// <summary>
    /// Verifies the toast window renders its title and body.
    /// </summary>
    [AvaloniaFact]
    public void ToastWindow_WithText_RendersFrame()
    {
        PrepareApplication("en", "dark");
        var window = new ToastWindow("Title", "Body text", TimeSpan.FromSeconds(30));

        window.Show();
        var frame = Render(window, "toast-dark");

        frame.Should().NotBeNull();
        window.Close();
    }

    /// <summary>
    /// Verifies the message window button label is localized instead of hard-coded.
    /// </summary>
    [AvaloniaTheory]
    [InlineData("en", "OK")]
    [InlineData("zh-CN", "确定")]
    public void MessageWindow_OkButton_IsLocalized(string language, string expected)
    {
        PrepareApplication(language, "dark");

        LocalizationService.Get("Message.Ok").Should().Be(expected);
    }

    /// <summary>
    /// Verifies the new settings section headers exist in every language.
    /// </summary>
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("zh-CN")]
    public void Localization_SettingsSectionHeaders_Exist(string language)
    {
        PrepareApplication(language, "dark");

        foreach (var key in new[] { "Reminders", "Widget", "General" })
        {
            var id = $"Settings.Section.{key}";
            LocalizationService.Get(id).Should().NotBe(id);
        }
    }

    /// <summary>
    /// Verifies a window dropped near each screen edge snaps flush to that edge when auto-hide is on.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(DockEdgeCase.Left)]
    [InlineData(DockEdgeCase.Right)]
    [InlineData(DockEdgeCase.Top)]
    [InlineData(DockEdgeCase.Bottom)]
    public void MainWindow_AutoHide_DroppedNearEdge_SnapsFlush(DockEdgeCase edge)
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = DisplayMode.Normal, AutoHideAtEdge = true });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var area = window.Screens.ScreenFromWindow(window)!.Bounds;
        var size = PayBeat.App.Helpers.ScreenHelper.GetPixelSize(window);
        var (start, expected) = edge switch
        {
            DockEdgeCase.Left => (new Avalonia.PixelPoint(3, 300), new Avalonia.PixelPoint(area.X, 300)),
            DockEdgeCase.Right => (new Avalonia.PixelPoint(area.Right - size.Width - 3, 300), new Avalonia.PixelPoint(area.Right - size.Width, 300)),
            DockEdgeCase.Top => (new Avalonia.PixelPoint(500, 3), new Avalonia.PixelPoint(500, area.Y)),
            _ => (new Avalonia.PixelPoint(500, area.Bottom - size.Height - 3), new Avalonia.PixelPoint(500, area.Bottom - size.Height)),
        };
        window.Position = start;

        window.ApplyAutoHide();

        window.Position.Should().Be(expected);
    }

    /// <summary>
    /// Verifies a docked window slides off-screen after the delay when the pointer is not over it.
    /// </summary>
    [AvaloniaFact]
    public void MainWindow_AutoHide_DockedAndPointerAway_CollapsesToStrip()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = DisplayMode.Normal, AutoHideAtEdge = true });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var area = window.Screens.ScreenFromWindow(window)!.Bounds;
        var size = PayBeat.App.Helpers.ScreenHelper.GetPixelSize(window);
        window.Position = new Avalonia.PixelPoint(area.Right - size.Width - 3, 300);
        window.ApplyAutoHide();

        window.Collapse();

        window.Position.X.Should().Be(area.Right - 4);
        window.CapturePosition().Left.Should().Be(area.Right - size.Width);
    }

    /// <summary>
    /// Verifies startup restore at an edge hides the window at once, while a window at the default spot is not docked.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void MainWindow_ApplyAutoHideAtStartup_HidesOnlyRestoredWindow(bool restored, bool expectCollapsed)
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = DisplayMode.Normal });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var area = window.Screens.ScreenFromWindow(window)!.Bounds;
        var size = PayBeat.App.Helpers.ScreenHelper.GetPixelSize(window);
        var docked = new Avalonia.PixelPoint(area.Right - size.Width, 300);
        window.Position = docked;

        window.ApplyAutoHide(dock: restored, collapseNow: restored);

        (window.Position != docked).Should().Be(expectCollapsed);
        window.CapturePosition().Left.Should().Be(docked.X);
    }

    /// <summary>
    /// Verifies a tray click brings a window collapsed at a screen edge back to its docked position instead of flashing.
    /// </summary>
    [AvaloniaFact]
    public void MainWindow_ActivateFromTray_CollapsedWindow_RevealsAndReturnsTrue()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = DisplayMode.Normal, AutoHideAtEdge = true });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var area = window.Screens.ScreenFromWindow(window)!.Bounds;
        var size = PayBeat.App.Helpers.ScreenHelper.GetPixelSize(window);
        var docked = new Avalonia.PixelPoint(area.Right - size.Width, 300);
        window.Position = docked;
        window.ApplyAutoHide(dock: true, collapseNow: true);
        window.Position.Should().NotBe(docked);

        var revealed = window.ActivateFromTray();

        revealed.Should().BeTrue();
        window.Position.Should().Be(docked);
    }

    /// <summary>
    /// Verifies a tray click on a window that is already in sight only flashes it and leaves it where it is.
    /// </summary>
    [AvaloniaFact]
    public void MainWindow_ActivateFromTray_VisibleWindow_ReturnsFalseAndKeepsPosition()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = DisplayMode.Normal, AutoHideAtEdge = true });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var position = new Avalonia.PixelPoint(500, 300);
        window.Position = position;

        var revealed = window.ActivateFromTray();

        revealed.Should().BeFalse();
        window.Position.Should().Be(position);
    }

    /// <summary>
    /// Verifies the default spot is the bottom-right corner of the primary screen's work area, and that a window
    /// docked and hidden elsewhere returns there.
    /// </summary>
    [AvaloniaFact]
    public void MainWindow_PlaceAtDefault_DockedWindow_MovesToPrimaryCorner()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        settings.Save(new SalarySettings { DisplayMode = DisplayMode.Normal });
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var screen = window.Screens.Primary!;
        var size = PayBeat.App.Helpers.ScreenHelper.GetPixelSize(window);
        window.Position = new Avalonia.PixelPoint(screen.Bounds.Right - size.Width - 3, 300);
        window.ApplyAutoHide();
        window.Collapse();

        window.PlaceAtDefault();

        var expected = PayBeat.App.Helpers.WindowPlacement.BottomRight(size, screen.WorkingArea, (int)(8 * screen.Scaling));
        window.Position.Should().Be(expected);
        window.CapturePosition().Left.Should().Be(expected.X);
    }

    /// <summary>
    /// Verifies a saved screen name that no monitor has is reported as missing, while no name or a real name is not.
    /// </summary>
    [AvaloniaFact]
    public void ScreenExists_SavedScreenName_ReportsWhetherMonitorIsPresent()
    {
        PrepareApplication("en", "dark");
        var settings = new SettingsService(Path.Combine(_dir, "settings.json"));
        using var viewModel = new MainViewModel(settings, new FakeWindowService());
        var window = new MainWindow(new NullTopmostEnforcer()) { DataContext = viewModel, IsRestoringStartupPosition = true };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var present = window.Screens.All[0].DisplayName;

        PayBeat.App.Helpers.ScreenHelper.ScreenExists(window, null).Should().BeTrue();
        PayBeat.App.Helpers.ScreenHelper.ScreenExists(window, "NoSuchMonitor-123").Should().BeFalse();
        if (!string.IsNullOrEmpty(present))
        {
            PayBeat.App.Helpers.ScreenHelper.ScreenExists(window, present).Should().BeTrue();
        }
    }

    /// <summary>
    /// Screen edge used by the docking theory data.
    /// </summary>
    public enum DockEdgeCase
    {
        /// <summary>Left edge.</summary>
        Left,

        /// <summary>Right edge.</summary>
        Right,

        /// <summary>Top edge.</summary>
        Top,

        /// <summary>Bottom edge.</summary>
        Bottom,
    }

    /// <summary>
    /// Verifies the auto-hide setting label exists in every language.
    /// </summary>
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("zh-CN")]
    public void Localization_AutoHideAtEdge_Exists(string language)
    {
        PrepareApplication(language, "dark");

        LocalizationService.Get("Settings.AutoHideAtEdge").Should().NotBe("Settings.AutoHideAtEdge");
    }

    /// <summary>
    /// Applies the language and theme the same way production start-up does.
    /// </summary>
    private static void PrepareApplication(string language, string theme)
    {
        LocalizationService.Apply(language);
        ThemeService.Apply(theme);
    }

    /// <summary>
    /// Returns the center of <paramref name="control"/> in window coordinates by summing ancestor offsets.
    /// </summary>
    private static Avalonia.Point CenterInWindow(Control control, Window window)
    {
        var x = control.Bounds.Width / 2;
        var y = control.Bounds.Height / 2;
        for (Avalonia.Visual? v = control; v is not null && v != window; v = v.GetVisualParent())
        {
            x += v.Bounds.X;
            y += v.Bounds.Y;
        }

        return new Avalonia.Point(x, y);
    }

    /// <summary>
    /// Pumps the UI thread, renders one frame and optionally saves it.
    /// </summary>
    private static Avalonia.Media.Imaging.WriteableBitmap? Render(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var frame = window.CaptureRenderedFrame();

        if (Environment.GetEnvironmentVariable("PAYBEAT_TEST_SHOTS") is { Length: > 0 } shots && frame is not null)
        {
            Directory.CreateDirectory(shots);
            frame.Save(Path.Combine(shots, $"{name}.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }

        return frame;
    }
}
