using System.Collections;
using System.ComponentModel;
using PayBeat.App.Helpers;
using PayBeat.App.Models;
using PayBeat.App.Platform;
using PayBeat.App.Services;

namespace PayBeat.App.ViewModels;

/// <summary>Represents a language choice shown in the settings language dropdown.</summary>
/// <param name="Code">Language code stored in settings (e.g. <c>"en"</c>, <c>"zh-CN"</c>, <c>"auto"</c>).</param>
/// <param name="Name">Display name shown in the UI.</param>
public record LanguageOption(string Code, string Name);

/// <summary>Represents a theme choice shown in the settings theme dropdown.</summary>
/// <param name="Code">Theme code stored in settings (e.g. <c>"auto"</c>, <c>"light"</c>, <c>"dark"</c>).</param>
/// <param name="Name">Display name shown in the UI.</param>
public record ThemeOption(string Code, string Name);

/// <summary>
/// View model for the settings window. Validates and saves user preferences,
/// then calls <see cref="ISettingsApplier.ReloadSettings"/> to apply changes immediately.
/// </summary>
public class SettingsViewModel : ViewModelBase, INotifyDataErrorInfo, IDisposable
{
    /// <summary>
    /// Receives a reload request after the settings were saved.
    /// </summary>
    private readonly ISettingsApplier _applier;

    /// <summary>
    /// Platform service that manages the "run at startup" registration.
    /// </summary>
    private readonly IStartupService _startupService;

    /// <summary>
    /// Closes the settings window and pauses the global hotkey.
    /// </summary>
    private readonly IWindowService _windowService;

    /// <summary>
    /// Applies the chosen language and theme.
    /// </summary>
    private readonly IAppearanceService _appearanceService;

    /// <summary>
    /// Loads and persists the settings.
    /// </summary>
    private readonly SettingsService _service;
    private bool _alwaysOnTop;
    private bool _autoHideAtEdge;
    private bool _showAmountInMenuBar;

    /// <summary>
    /// The menu bar option as last seen on disk, to tell a change made elsewhere from an unsaved edit here.
    /// </summary>
    private bool _savedShowAmountInMenuBar;
    private string _currencyText;
    private string _dailySalaryText;
    private DisplayMode _displayMode;
    private bool _enableEndOfDayReminder;
    private bool _enableMilestoneNotifications;
    private string _endOfDayReminderMinutesText;
    private int _hotkeyModifiers;
    private int _hotkeyVirtualKey;
    private string _language;
    private bool _lunchBreakEnabled;
    private TimeOnly _lunchBreakEnd;
    private TimeOnly _lunchBreakStart;
    private string _milestoneAmountText;
    private double _opacity;
    private int _refreshInterval;
    private bool _runAtStartup;
    private readonly bool? _initialRunAtStartup;
    private string _theme;
    private TimeOnly _workEnd;
    private bool _workOnWeekends;
    private TimeOnly _workStart;

    /// <summary>
    /// Initializes a new instance of <see cref="SettingsViewModel"/>, populating fields from the
    /// currently persisted settings.
    /// </summary>
    /// <param name="service">Service used to load and persist settings.</param>
    /// <param name="applier">Receives <see cref="ISettingsApplier.ReloadSettings"/> after saving.</param>
    /// <param name="startupService">Platform service that manages the "run at startup" registration.</param>
    /// <param name="windowService">Service used to close the settings window and pause the global hotkey.</param>
    /// <param name="appearanceService">Service that applies the chosen language and theme.</param>
    public SettingsViewModel(SettingsService service, ISettingsApplier applier, IStartupService startupService, IWindowService windowService, IAppearanceService appearanceService)
    {
        _appearanceService = appearanceService;
        _service = service;
        _applier = applier;
        _startupService = startupService;
        _windowService = windowService;

        var s = service.Load();
        _dailySalaryText = s.DailySalary.ToString("G29");
        _currencyText = s.Currency;
        _workStart = s.WorkStart;
        _workEnd = s.WorkEnd;
        _displayMode = s.DisplayMode;
        _alwaysOnTop = s.AlwaysOnTop;
        _autoHideAtEdge = s.AutoHideAtEdge;
        _showAmountInMenuBar = s.ShowAmountInMenuBar;
        _savedShowAmountInMenuBar = s.ShowAmountInMenuBar;
        _opacity = s.Opacity;
        _refreshInterval = s.RefreshInterval;
        _language = s.Language;
        _theme = s.Theme;
        _hotkeyModifiers = s.HotkeyModifiers;
        _hotkeyVirtualKey = s.HotkeyVirtualKey;
        _initialRunAtStartup = _startupService.IsEnabled();
        _runAtStartup = _initialRunAtStartup ?? false;
        _lunchBreakEnabled = s.LunchBreakEnabled;
        _lunchBreakStart = s.LunchBreakStart;
        _lunchBreakEnd = s.LunchBreakEnd;
        _workOnWeekends = s.WorkOnWeekends;
        _enableEndOfDayReminder = s.EnableEndOfDayReminder;
        _endOfDayReminderMinutesText = s.EndOfDayReminderMinutes.ToString();
        _enableMilestoneNotifications = s.EnableMilestoneNotifications;
        _milestoneAmountText = s.MilestoneAmount.ToString("G29");

        AvailableLanguages =
        [
            new("auto", LocalizationService.Get("Settings.LanguageAuto")),
            new("en", "English"),
            new("zh-CN", "中文"),
        ];
        AvailableThemes =
        [
            new("auto", LocalizationService.Get("Settings.ThemeAuto")),
            new("light", LocalizationService.Get("Settings.ThemeLight")),
            new("dark", LocalizationService.Get("Settings.ThemeDark")),
        ];

        SaveCommand = new RelayCommand(Save, CanSave);
        CancelCommand = new RelayCommand(CloseWindow);

        // The tray menu can change an option while this window is open.
        if (_applier is INotifyPropertyChanged source)
        {
            source.PropertyChanged += OnAppliedSettingsChanged;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_applier is INotifyPropertyChanged source)
        {
            source.PropertyChanged -= OnAppliedSettingsChanged;
        }
    }

    /// <inheritdoc/>
    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    /// <summary>
    /// Whether the platform supports registering the app to run at startup; hides the checkbox otherwise.
    /// </summary>
    public bool IsStartupSupported => _startupService.IsSupported;

    /// <summary>
    /// Whether the platform supports a global hotkey; hides the hotkey section otherwise.
    /// </summary>
    public bool IsHotkeySupported => _windowService.IsHotkeySupported;

    /// <summary>
    /// Whether the platform can show the earnings next to the menu bar icon; hides that option otherwise.
    /// </summary>
    public bool IsMenuBarTitleSupported => _windowService.IsMenuBarTitleSupported;

    /// <summary>
    /// Whether any per-field validation error is currently present.
    /// </summary>
    public bool HasErrors => ValidateDailySalary() is not null
        || (EnableEndOfDayReminder && ValidateEndOfDayReminderMinutes() is not null)
        || (EnableMilestoneNotifications && ValidateMilestoneAmount() is not null);

    /// <summary>
    /// Suspends the global hotkey while the hotkey box captures key input.
    /// </summary>
    public void SuspendHotkey() => _windowService.SuspendHotkey();

    /// <summary>
    /// Resumes the global hotkey after capture ends.
    /// </summary>
    public void ResumeHotkey() => _windowService.ResumeHotkey();

    /// <summary>Binds to the Auto-hide at screen edge checkbox in the settings window.</summary>
    public bool AutoHideAtEdge
    {
        get => _autoHideAtEdge;
        set => SetField(ref _autoHideAtEdge, value);
    }

    /// <summary>Binds to the menu bar amount checkbox in the settings window.</summary>
    public bool ShowAmountInMenuBar
    {
        get => _showAmountInMenuBar;
        set => SetField(ref _showAmountInMenuBar, value);
    }

    /// <summary>Binds to the Always on Top checkbox in the settings window.</summary>
    public bool AlwaysOnTop
    {
        get => _alwaysOnTop;
        set => SetField(ref _alwaysOnTop, value);
    }

    /// <summary>Fixed list of language options shown in the language dropdown.</summary>
    public IReadOnlyList<LanguageOption> AvailableLanguages
    {
        get;
    }

    /// <summary>Fixed list of theme options shown in the theme dropdown.</summary>
    public IReadOnlyList<ThemeOption> AvailableThemes
    {
        get;
    }

    /// <summary>Closes the settings window without saving.</summary>
    public ICommand CancelCommand
    {
        get;
    }

    /// <summary>Raw text entered in the currency symbol field.</summary>
    public string CurrencyText
    {
        get => _currencyText;
        set => SetField(ref _currencyText, value);
    }

    /// <summary>
    /// Raw text entered in the daily salary field. Changing this re-evaluates <see cref="SaveCommand"/> availability.
    /// </summary>
    public string DailySalaryText
    {
        get => _dailySalaryText;
        set
        {
            SetField(ref _dailySalaryText, value);
            Revalidate();
        }
    }

    /// <summary>
    /// Selected display mode in the settings window. Setting this also raises change notifications
    /// for <see cref="IsNormalMode"/> and <see cref="IsMiniMode"/>.
    /// </summary>
    public DisplayMode DisplayMode
    {
        get => _displayMode;
        set
        {
            if (SetField(ref _displayMode, value))
            {
                OnPropertyChanged(nameof(IsNormalMode));
                OnPropertyChanged(nameof(IsMiniMode));
                OnPropertyChanged(nameof(IsNoneMode));
                OnPropertyChanged(nameof(IsFlexMode));
            }
        }
    }

    /// <summary>Whether the end-of-day reminder tray notification is enabled.</summary>
    public bool EnableEndOfDayReminder
    {
        get => _enableEndOfDayReminder;
        set
        {
            SetField(ref _enableEndOfDayReminder, value);
            Revalidate();
        }
    }

    /// <summary>Whether the milestone earnings tray notification is enabled.</summary>
    public bool EnableMilestoneNotifications
    {
        get => _enableMilestoneNotifications;
        set
        {
            SetField(ref _enableMilestoneNotifications, value);
            Revalidate();
        }
    }

    /// <summary>Raw text entered in the end-of-day reminder minutes field; must be an integer in [1, 60].</summary>
    public string EndOfDayReminderMinutesText
    {
        get => _endOfDayReminderMinutesText;
        set
        {
            SetField(ref _endOfDayReminderMinutesText, value);
            Revalidate();
        }
    }

    /// <summary>Validation error message shown below the Save button; empty string when there is no error.</summary>
    public string ErrorMessage
    {
        get;
        private set => SetField(ref field, value);
    } = string.Empty;

    /// <summary>Human-readable hotkey string (e.g. <c>Ctrl+Alt+X</c>) shown in the hotkey field.</summary>
    public string HotkeyDisplayText => HotkeyKeyMap.Format(HotkeyModifiers, HotkeyVirtualKey);

    /// <summary>
    /// Win32 modifier flags for the hotkey. Setting this raises <see cref="HotkeyDisplayText"/> change.
    /// </summary>
    public int HotkeyModifiers
    {
        get => _hotkeyModifiers;
        set
        {
            if (SetField(ref _hotkeyModifiers, value))
            {
                OnPropertyChanged(nameof(HotkeyDisplayText));
            }
        }
    }

    /// <summary>
    /// Virtual-key code for the hotkey. Setting this raises <see cref="HotkeyDisplayText"/> change.
    /// </summary>
    public int HotkeyVirtualKey
    {
        get => _hotkeyVirtualKey;
        set
        {
            if (SetField(ref _hotkeyVirtualKey, value))
            {
                OnPropertyChanged(nameof(HotkeyDisplayText));
            }
        }
    }

    /// <summary>Proxy property for the Flex radio button; sets <see cref="DisplayMode"/> when assigned <see langword="true"/>.</summary>
    public bool IsFlexMode
    {
        get => _displayMode == DisplayMode.Flex;
        set
        {
            if (value)
            {
                DisplayMode = DisplayMode.Flex;
            }
        }
    }

    /// <summary>Proxy property for the Mini radio button; sets <see cref="DisplayMode"/> when assigned <see langword="true"/>.</summary>
    public bool IsMiniMode
    {
        get => _displayMode == DisplayMode.Mini;
        set
        {
            if (value)
            {
                DisplayMode = DisplayMode.Mini;
            }
        }
    }

    /// <summary>Proxy property for the None radio button; sets <see cref="DisplayMode"/> when assigned <see langword="true"/>.</summary>
    public bool IsNoneMode
    {
        get => _displayMode == DisplayMode.None;
        set
        {
            if (value)
            {
                DisplayMode = DisplayMode.None;
            }
        }
    }

    /// <summary>Proxy property for the Normal radio button; sets <see cref="DisplayMode"/> when assigned <see langword="true"/>.</summary>
    public bool IsNormalMode
    {
        get => _displayMode == DisplayMode.Normal;
        set
        {
            if (value)
            {
                DisplayMode = DisplayMode.Normal;
            }
        }
    }

    /// <summary>Selected language code (e.g. <c>"auto"</c>, <c>"en"</c>, <c>"zh-CN"</c>).</summary>
    public string Language
    {
        get => _language;
        set => SetField(ref _language, value);
    }

    /// <summary>Whether a lunch break is deducted from earnings.</summary>
    public bool LunchBreakEnabled
    {
        get => _lunchBreakEnabled;
        set
        {
            SetField(ref _lunchBreakEnabled, value);
            Revalidate();
        }
    }

    /// <summary>Lunch break end time. Changing this re-evaluates <see cref="SaveCommand"/> availability.</summary>
    public TimeOnly LunchBreakEnd
    {
        get => _lunchBreakEnd;
        set
        {
            SetField(ref _lunchBreakEnd, value);
            Revalidate();
        }
    }

    /// <summary>Lunch break start time. Changing this re-evaluates <see cref="SaveCommand"/> availability.</summary>
    public TimeOnly LunchBreakStart
    {
        get => _lunchBreakStart;
        set
        {
            SetField(ref _lunchBreakStart, value);
            Revalidate();
        }
    }

    /// <summary>Raw text entered in the milestone amount field.</summary>
    public string MilestoneAmountText
    {
        get => _milestoneAmountText;
        set
        {
            SetField(ref _milestoneAmountText, value);
            Revalidate();
        }
    }

    /// <summary>Widget opacity at idle, clamped to [0.1, 1.0].</summary>
    public double Opacity
    {
        get => _opacity;
        set
        {
            if (SetField(ref _opacity, Math.Clamp(value, 0.1, 1.0)))
            {
                OnPropertyChanged(nameof(OpacityFormatted));
            }
        }
    }

    /// <summary>
    /// Idle opacity formatted as a whole-number percentage using the current culture.
    /// </summary>
    public string OpacityFormatted => Opacity.ToString("P0");

    /// <summary>Earnings refresh interval in seconds, clamped to [1, 60].</summary>
    public int RefreshInterval
    {
        get => _refreshInterval;
        set => SetField(ref _refreshInterval, Math.Clamp(value, 1, 60));
    }

    /// <summary>Whether the app is registered to launch at system startup.</summary>
    public bool RunAtStartup
    {
        get => _runAtStartup;
        set => SetField(ref _runAtStartup, value);
    }

    /// <summary>Validates input and persists all settings. Disabled when validation fails.</summary>
    public ICommand SaveCommand
    {
        get;
    }

    /// <summary>Selected theme code (e.g. <c>"auto"</c>, <c>"light"</c>, <c>"dark"</c>).</summary>
    public string Theme
    {
        get => _theme;
        set => SetField(ref _theme, value);
    }

    /// <summary>Work day end time. Changing this re-evaluates <see cref="SaveCommand"/> availability.</summary>
    public TimeOnly WorkEnd
    {
        get => _workEnd;
        set
        {
            SetField(ref _workEnd, value);
            Revalidate();
        }
    }

    /// <summary>Whether earnings accrue on Saturdays and Sundays.</summary>
    public bool WorkOnWeekends
    {
        get => _workOnWeekends;
        set => SetField(ref _workOnWeekends, value);
    }

    /// <summary>Work day start time. Changing this re-evaluates <see cref="SaveCommand"/> availability.</summary>
    public TimeOnly WorkStart
    {
        get => _workStart;
        set
        {
            SetField(ref _workStart, value);
            Revalidate();
        }
    }

    /// <inheritdoc/>
    public IEnumerable GetErrors(string? propertyName)
    {
        var error = propertyName switch
        {
            nameof(DailySalaryText) => ValidateDailySalary(),
            nameof(EndOfDayReminderMinutesText) => EnableEndOfDayReminder ? ValidateEndOfDayReminderMinutes() : null,
            nameof(MilestoneAmountText) => EnableMilestoneNotifications ? ValidateMilestoneAmount() : null,
            _ => null,
        };

        return error is null ? Array.Empty<string>() : new[] { error };
    }

    private bool CanSave() => Validate() is null;

    private void CloseWindow() => _windowService.CloseSettings();

    /// <summary>
    /// Updates the bottom-of-window error message and Save availability. Only schedule-related errors are
    /// shown here — the daily salary, milestone amount, and reminder minutes fields report their own errors
    /// via a bubble popup next to the field instead.
    /// </summary>
    private void Revalidate()
    {
        ErrorMessage = ValidateSchedule() ?? string.Empty;
        ((RelayCommand)SaveCommand).RaiseCanExecuteChanged();
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(DailySalaryText)));
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(EndOfDayReminderMinutesText)));
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(MilestoneAmountText)));
    }

    /// <summary>
    /// Takes over the menu bar option when it was changed from the tray menu, so saving does not undo it.
    /// </summary>
    private void OnAppliedSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.ShowAmountInMenuBar))
        {
            return;
        }

        var saved = _service.Load().ShowAmountInMenuBar;
        if (saved != _savedShowAmountInMenuBar)
        {
            _savedShowAmountInMenuBar = saved;
            ShowAmountInMenuBar = saved;
        }
    }

    private void Save()
    {
        if (Validate() is not null)
        {
            ErrorMessage = ValidateSchedule() ?? string.Empty;
            return;
        }

        var salary = decimal.Parse(_dailySalaryText);
        var existing = _service.Load();
        var settings = existing with
        {
            DailySalary = Math.Round(salary, 2),
            WorkStart = WorkStart,
            WorkEnd = WorkEnd,
            Currency = string.IsNullOrWhiteSpace(_currencyText) ? "¥" : _currencyText.Trim(),
            DisplayMode = DisplayMode,
            AlwaysOnTop = AlwaysOnTop,
            AutoHideAtEdge = AutoHideAtEdge,
            ShowAmountInMenuBar = ShowAmountInMenuBar,
            Opacity = Opacity,
            RefreshInterval = RefreshInterval,
            Language = Language,
            Theme = Theme,
            HotkeyModifiers = HotkeyModifiers,
            HotkeyVirtualKey = HotkeyVirtualKey,
            LunchBreakEnabled = LunchBreakEnabled,
            LunchBreakStart = LunchBreakStart,
            LunchBreakEnd = LunchBreakEnd,
            WorkOnWeekends = WorkOnWeekends,
            EnableEndOfDayReminder = EnableEndOfDayReminder,
            EndOfDayReminderMinutes = EnableEndOfDayReminder && int.TryParse(_endOfDayReminderMinutesText, out var parsedMinutes)
                ? parsedMinutes
                : existing.EndOfDayReminderMinutes,
            EnableMilestoneNotifications = EnableMilestoneNotifications,
            MilestoneAmount = EnableMilestoneNotifications && decimal.TryParse(_milestoneAmountText, out var parsedMilestone)
                ? Math.Round(parsedMilestone, 2)
                : existing.MilestoneAmount
        };

        if (!_service.Save(settings))
        {
            ErrorMessage = LocalizationService.Get("Error.SettingsSaveFailed");
            return;
        }

        if (_runAtStartup != (_initialRunAtStartup ?? _runAtStartup) &&
            !_startupService.SetEnabled(_runAtStartup))
        {
            ErrorMessage = LocalizationService.Get("Error.StartupToggleFailed");
            return;
        }

        _appearanceService.Apply(Language, Theme);
        _applier.ReloadSettings();

        CloseWindow();
    }

    /// <summary>Validates all fields and returns the first error message, or <see langword="null"/> when everything is valid.</summary>
    private string? Validate()
    {
        var salaryError = ValidateDailySalary();
        if (salaryError is not null)
        {
            return salaryError;
        }
        var scheduleError = ValidateSchedule();
        if (scheduleError is not null)
        {
            return scheduleError;
        }
        if (EnableEndOfDayReminder)
        {
            var minutesError = ValidateEndOfDayReminderMinutes();
            if (minutesError is not null)
            {
                return minutesError;
            }
        }
        if (EnableMilestoneNotifications)
        {
            var milestoneError = ValidateMilestoneAmount();
            if (milestoneError is not null)
            {
                return milestoneError;
            }
        }

        return null;
    }

    /// <summary>Validates <see cref="DailySalaryText"/>; returns <see langword="null"/> when valid.</summary>
    private string? ValidateDailySalary()
    {
        if (!decimal.TryParse(_dailySalaryText, out var salary) || salary <= 0)
        {
            return LocalizationService.Get("Error.SalaryPositive");
        }
        if (salary > SalarySettings.MaxDailySalary)
        {
            return LocalizationService.Get("Error.SalaryTooLarge");
        }

        return null;
    }

    /// <summary>Validates <see cref="EndOfDayReminderMinutesText"/>; returns <see langword="null"/> when valid.</summary>
    private string? ValidateEndOfDayReminderMinutes()
    {
        if (!int.TryParse(_endOfDayReminderMinutesText, out var minutes) || minutes < 1 || minutes > 60)
        {
            return LocalizationService.Get("Error.EndOfDayReminderMinutesInvalid");
        }

        return null;
    }

    /// <summary>Validates <see cref="MilestoneAmountText"/>; returns <see langword="null"/> when valid.</summary>
    private string? ValidateMilestoneAmount()
    {
        if (!decimal.TryParse(_milestoneAmountText, out var milestone) || milestone <= 0)
        {
            return LocalizationService.Get("Error.MilestoneAmountPositive");
        }
        if (decimal.TryParse(_dailySalaryText, out var daily) && milestone > daily)
        {
            return LocalizationService.Get("Error.MilestoneAmountTooLarge");
        }

        return null;
    }

    /// <summary>
    /// Validates work hours and lunch break; returns <see langword="null"/> when valid.
    /// <c>WorkStart == WorkEnd</c> (a zero-length day) is the only invalid ordering — <c>WorkEnd</c>
    /// before <c>WorkStart</c> is a valid overnight shift (see <see cref="EarningsCalculator"/>).
    /// </summary>
    private string? ValidateSchedule()
    {
        if (WorkStart == WorkEnd)
        {
            return LocalizationService.Get("Error.WorkEndAfterStart");
        }
        if (LunchBreakEnabled && !EarningsCalculator.IsLunchBreakValid(new SalarySettings
        {
            WorkStart = WorkStart,
            WorkEnd = WorkEnd,
            LunchBreakEnabled = LunchBreakEnabled,
            LunchBreakStart = LunchBreakStart,
            LunchBreakEnd = LunchBreakEnd
        }))
        {
            return LocalizationService.Get("Error.LunchBreakInvalid");
        }

        return null;
    }
}