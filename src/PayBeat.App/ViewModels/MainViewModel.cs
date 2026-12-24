using Avalonia.Threading;
using PayBeat.App.Helpers;
using PayBeat.App.Models;
using PayBeat.App.Services;

namespace PayBeat.App.ViewModels;

/// <summary>
/// Primary view model for the floating widget. Owns the refresh timer, drives earned/progress
/// state, and exposes commands for display mode switching and settings.
/// </summary>
public class MainViewModel : ViewModelBase, ISettingsApplier, IDisposable
{
    private readonly SettingsService _settingsService;
    /// <summary>
    /// Opens application windows and shuts the app down on behalf of the commands.
    /// </summary>
    private readonly IWindowService _windowService;
    private readonly DispatcherTimer _timer;
    private decimal _earned;
    private TimeSpan _elapsed;
    private double _progress;
    private TimeSpan _remaining;
    private SalarySettings _settings;
    private DispatcherTimer? _wakeTimer;
    private DateOnly _notifiedDate;
    private decimal _nextMilestoneThreshold;
    private bool _endOfDayReminderSent;
    private bool _notificationsSuspended;

    /// <summary>
    /// Initializes a new instance of <see cref="MainViewModel"/>, loads settings, starts the refresh timer,
    /// and performs an immediate <see cref="Refresh"/> to populate the initial display.
    /// </summary>
    /// <param name="settingsService">Service used to load and save salary settings.</param>
    /// <param name="windowService">Service used to open application windows and shut the app down.</param>
    public MainViewModel(SettingsService settingsService, IWindowService windowService)
    {
        _settingsService = settingsService;
        _windowService = windowService;
        _settings = _settingsService.Load();
        _notifiedDate = DateOnly.FromDateTime(DateTime.Now);
        _nextMilestoneThreshold = _settings.MilestoneAmount;

        OpenSettingsCommand = new RelayCommand(_windowService.OpenSettings);
        OpenAboutCommand = new RelayCommand(_windowService.OpenAbout);
        ExitCommand = new RelayCommand(_windowService.Shutdown);
        SetNormalModeCommand = new RelayCommand(() => SetDisplayMode(DisplayMode.Normal));
        SetMiniModeCommand = new RelayCommand(() => SetDisplayMode(DisplayMode.Mini));
        SetNoneModeCommand = new RelayCommand(() => SetDisplayMode(DisplayMode.None));
        SetFlexModeCommand = new RelayCommand(() => SetDisplayMode(DisplayMode.Flex));
        ToggleAmountInMenuBarCommand = new RelayCommand(ToggleAmountInMenuBar);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_settings.RefreshInterval) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();

        Refresh();
    }

    /// <summary>Raised when hotkey settings change so <c>App</c> can re-register the global hotkey.</summary>
    public event Action? HotkeySettingsChanged;

    /// <summary>
    /// Raised when a milestone, end-of-day, or update-available reminder should be shown as a toast
    /// notification. The third parameter is an optional URL to open if the notification is clicked
    /// (currently only set for "update available"; <see langword="null"/> for all others).
    /// </summary>
    public event Action<string, string, string?, NotificationKind>? NotificationRequested;

    /// <summary>Whether the window should stay above all other windows.</summary>
    public bool AlwaysOnTop => _settings.AlwaysOnTop;

    /// <summary>Whether the window hides itself when docked to a screen edge.</summary>
    public bool AutoHideAtEdge => _settings.AutoHideAtEdge;

    /// <summary>Whether the earnings are shown next to the menu bar icon.</summary>
    public bool ShowAmountInMenuBar => _settings.ShowAmountInMenuBar;

    /// <summary>Shows or hides the earnings next to the menu bar icon and saves the change.</summary>
    public ICommand ToggleAmountInMenuBarCommand
    {
        get;
    }

    /// <summary>Currency symbol shown before the earnings amount.</summary>
    public string Currency => _settings.Currency;

    /// <summary>Configured daily salary used only for display purposes in the settings summary.</summary>
    public decimal DailySalary => _settings.DailySalary;

    /// <summary>Currently active display mode; drives the view template selection in <c>MainWindow</c>.</summary>
    public DisplayMode DisplayMode => _settings.DisplayMode;

    /// <summary>Amount earned so far today. Setting this also notifies <see cref="EarnedFormatted"/>.</summary>
    public decimal Earned
    {
        get => _earned;
        private set
        {
            SetField(ref _earned, value);
            OnPropertyChanged(nameof(EarnedFormatted));
        }
    }

    /// <summary>Earned amount formatted as <c>{Currency}{Amount:N2}</c> (e.g. <c>¥123.45</c>).</summary>
    public string EarnedFormatted => FormatAmount(Earned);

    /// <summary>
    /// Widest possible earnings text (the full daily salary), used by the mini view to reserve a constant
    /// width so the window does not grow as earnings increase.
    /// </summary>
    public string MiniWidthTemplate => FormatAmount(_settings.DailySalary);

    /// <summary>
    /// Daily salary formatted with two decimals using the current culture.
    /// </summary>
    public string DailySalaryFormatted => DailySalary.ToString("N2");

    /// <summary>
    /// Workday completion formatted as a percentage with two decimals using the current culture.
    /// </summary>
    public string ProgressFormatted => Progress.ToString("P2");

    /// <summary>Time elapsed since work start, clamped to the workday window. Setting this also notifies <see cref="ElapsedFormatted"/>.</summary>
    public TimeSpan Elapsed
    {
        get => _elapsed;
        private set
        {
            SetField(ref _elapsed, value);
            OnPropertyChanged(nameof(ElapsedFormatted));
        }
    }

    /// <summary>Elapsed work time formatted as <c>hh:mm:ss</c>.</summary>
    public string ElapsedFormatted => Elapsed.ToString(@"hh\:mm\:ss");

    /// <summary>Shuts down the application.</summary>
    public ICommand ExitCommand
    {
        get;
    }

    /// <summary>Convenience flag bound to the display mode menu checkboxes.</summary>
    public bool IsFlexMode => _settings.DisplayMode == DisplayMode.Flex;

    /// <summary>Convenience flag bound to the display mode menu checkboxes.</summary>
    public bool IsMiniMode => _settings.DisplayMode == DisplayMode.Mini;

    /// <summary>Convenience flag bound to the display mode menu checkboxes.</summary>
    public bool IsNoneMode => _settings.DisplayMode == DisplayMode.None;

    /// <summary>Convenience flag bound to the display mode menu checkboxes.</summary>
    public bool IsNormalMode => _settings.DisplayMode == DisplayMode.Normal;

    /// <summary>Window opacity at idle (not hovered).</summary>
    public double Opacity => _settings.Opacity;

    /// <summary>Opens the about window, or activates it if already open.</summary>
    public ICommand OpenAboutCommand
    {
        get;
    }

    /// <summary>Opens the settings window, or activates it if already open.</summary>
    public ICommand OpenSettingsCommand
    {
        get;
    }

    /// <summary>Workday completion fraction in [0.0, 1.0], bound to the progress bar.</summary>
    public double Progress
    {
        get => _progress;
        private set
        {
            SetField(ref _progress, value);
            OnPropertyChanged(nameof(ProgressFormatted));
        }
    }

    /// <summary>Time remaining until work end, clamped to the workday window. Setting this also notifies <see cref="RemainingFormatted"/>.</summary>
    public TimeSpan Remaining
    {
        get => _remaining;
        private set
        {
            SetField(ref _remaining, value);
            OnPropertyChanged(nameof(RemainingFormatted));
        }
    }

    /// <summary>Remaining work time formatted as <c>hh:mm:ss</c>.</summary>
    public string RemainingFormatted => Remaining.ToString(@"hh\:mm\:ss");

    /// <summary>Switches the widget to <see cref="DisplayMode.Flex"/> and saves the change.</summary>
    public ICommand SetFlexModeCommand
    {
        get;
    }

    /// <summary>Switches the widget to <see cref="DisplayMode.Mini"/> and saves the change.</summary>
    public ICommand SetMiniModeCommand
    {
        get;
    }

    /// <summary>Switches the widget to <see cref="DisplayMode.None"/> and saves the change.</summary>
    public ICommand SetNoneModeCommand
    {
        get;
    }

    /// <summary>Switches the widget to <see cref="DisplayMode.Normal"/> and saves the change.</summary>
    public ICommand SetNormalModeCommand
    {
        get;
    }

    /// <summary>Work day end time, exposed for display in the settings summary.</summary>
    public TimeOnly WorkEnd => _settings.WorkEnd;

    /// <summary>Work day start time, exposed for display in the settings summary.</summary>
    public TimeOnly WorkStart => _settings.WorkStart;

    /// <inheritdoc/>
    public void Dispose()
    {
        _wakeTimer?.Stop();
        _timer.Stop();
    }

    /// <summary>Resumes end-of-day/milestone toast notifications after a prior <see cref="SuspendNotifications"/> call.</summary>
    public void ResumeNotifications() => _notificationsSuspended = false;

    /// <summary>Suppresses end-of-day/milestone toast notifications while the widget is hidden.</summary>
    public void SuspendNotifications() => _notificationsSuspended = true;

    /// <summary>
    /// Reloads settings from disk and notifies all bound properties. Called by
    /// <see cref="SettingsViewModel"/> after the user saves changes.
    /// Also raises <see cref="HotkeySettingsChanged"/> so <c>App</c> can re-register the hotkey.
    /// </summary>
    public void ReloadSettings()
    {
        _settings = _settingsService.Load();
        OnPropertyChanged(nameof(WorkStart));
        OnPropertyChanged(nameof(WorkEnd));
        OnPropertyChanged(nameof(DailySalary));
        OnPropertyChanged(nameof(DailySalaryFormatted));
        OnPropertyChanged(nameof(Currency));
        OnPropertyChanged(nameof(MiniWidthTemplate));
        OnPropertyChanged(nameof(DisplayMode));
        OnPropertyChanged(nameof(AlwaysOnTop));
        OnPropertyChanged(nameof(AutoHideAtEdge));
        OnPropertyChanged(nameof(ShowAmountInMenuBar));
        OnPropertyChanged(nameof(Opacity));
        OnPropertyChanged(nameof(IsNormalMode));
        OnPropertyChanged(nameof(IsMiniMode));
        OnPropertyChanged(nameof(IsNoneMode));
        OnPropertyChanged(nameof(IsFlexMode));
        _timer.Interval = TimeSpan.FromSeconds(_settings.RefreshInterval);
        _wakeTimer?.Stop();
        _wakeTimer = null;
        if (!_timer.IsEnabled)
        {
            _timer.Start();
        }
        _nextMilestoneThreshold = NextMilestoneThresholdAbove(Earned, _settings.MilestoneAmount);
        _endOfDayReminderSent = false;
        HotkeySettingsChanged?.Invoke();
        Refresh();
    }

    /// <summary>Formats <paramref name="amount"/> as <c>{Currency}{Amount:N2}</c> using the current currency symbol.</summary>
    private string FormatAmount(decimal amount) =>
        $"{_settings.Currency}{amount:N2}";

    /// <summary>
    /// Raises <see cref="NotificationRequested"/> with a localized "update available" message that
    /// opens <paramref name="htmlUrl"/> (the release page) if clicked.
    /// </summary>
    public void NotifyUpdateAvailable(string version, string? htmlUrl) =>
        NotificationRequested?.Invoke(
            LocalizationService.Get("Notification.UpdateAvailableTitle"),
            string.Format(LocalizationService.Get("Notification.UpdateAvailableBody"), version),
            htmlUrl,
            NotificationKind.Info);

    private void Refresh()
    {
        var now = DateTime.Now;

        var today = DateOnly.FromDateTime(now);
        if (today != _notifiedDate)
        {
            _notifiedDate = today;
            _nextMilestoneThreshold = _settings.MilestoneAmount;
            _endOfDayReminderSent = false;
        }

        Earned = EarningsCalculator.Calculate(_settings, now);
        Progress = EarningsCalculator.WorkdayProgress(_settings, now);
        Elapsed = EarningsCalculator.Elapsed(_settings, now);
        Remaining = EarningsCalculator.Remaining(_settings, now);

        CheckNotifications(now);

        var current = TimeOnly.FromDateTime(now);
        if (!EarningsCalculator.IsWithinWorkWindow(_settings, current))
        {
            _timer.Stop();
            ScheduleWakeTimer(now);
        }
    }

    /// <summary>Smallest multiple of <paramref name="milestoneAmount"/> that is strictly greater than <paramref name="earned"/>.</summary>
    private static decimal NextMilestoneThresholdAbove(decimal earned, decimal milestoneAmount)
    {
        if (milestoneAmount <= 0)
        {
            return milestoneAmount;
        }

        return (Math.Floor(earned / milestoneAmount) + 1) * milestoneAmount;
    }

    private void CheckNotifications(DateTime now)
    {
        if (_notificationsSuspended || !EarningsCalculator.IsWorkday(_settings, now))
        {
            return;
        }

        if (_settings.EnableMilestoneNotifications && _settings.MilestoneAmount > 0 && Earned >= _nextMilestoneThreshold)
        {
            // A single long tick (e.g. after sleep/resume) can jump past several milestones at
            // once; collapse them into one notification for the highest threshold reached
            // instead of firing a toast per crossed multiple.
            var reachedThreshold = _nextMilestoneThreshold;
            while (Earned >= reachedThreshold + _settings.MilestoneAmount)
            {
                reachedThreshold += _settings.MilestoneAmount;
            }

            NotificationRequested?.Invoke(
                LocalizationService.Get("Notification.MilestoneTitle"),
                string.Format(LocalizationService.Get("Notification.MilestoneBody"), $"{_settings.Currency}{reachedThreshold:N2}"),
                null,
                NotificationKind.Success);
            _nextMilestoneThreshold = NextMilestoneThresholdAbove(Earned, _settings.MilestoneAmount);
        }

        if (_settings.EnableEndOfDayReminder && !_endOfDayReminderSent
            && Remaining > TimeSpan.Zero && Remaining <= TimeSpan.FromMinutes(_settings.EndOfDayReminderMinutes))
        {
            _endOfDayReminderSent = true;
            NotificationRequested?.Invoke(
                LocalizationService.Get("Notification.EndOfDayTitle"),
                string.Format(LocalizationService.Get("Notification.EndOfDayBody"), _settings.EndOfDayReminderMinutes),
                null,
                NotificationKind.Reminder);
        }
    }

    private void ScheduleWakeTimer(DateTime now)
    {
        _wakeTimer?.Stop();

        var current = TimeOnly.FromDateTime(now);
        var nextStart = current < _settings.WorkStart
            ? now.Date + _settings.WorkStart.ToTimeSpan()
            : now.Date.AddDays(1) + _settings.WorkStart.ToTimeSpan();

        var delay = nextStart - now;
        _wakeTimer = new DispatcherTimer { Interval = delay };
        _wakeTimer.Tick += (_, _) =>
        {
            _wakeTimer!.Stop();
            _wakeTimer = null;
            _timer.Start();
            Refresh();
        };
        _wakeTimer.Start();
    }

    private void ToggleAmountInMenuBar()
    {
        // Only this flag changes, so a full reload, which would also re-arm the reminders, is not needed.
        var show = !_settings.ShowAmountInMenuBar;
        if (!_settingsService.Update(settings => settings with
        {
            ShowAmountInMenuBar = show
        }))
        {
            return;
        }

        _settings = _settings with
        {
            ShowAmountInMenuBar = show
        };
        OnPropertyChanged(nameof(ShowAmountInMenuBar));
    }

    private void SetDisplayMode(DisplayMode mode)
    {
        var current = _settingsService.Load();
        if (current.DisplayMode == mode)
        {
            return;
        }

        _settingsService.Save(current with
        {
            DisplayMode = mode
        });
        ReloadSettings();
    }
}