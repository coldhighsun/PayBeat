namespace PayBeat.App.Platform;

/// <summary>
/// Shows a short text next to the application's tray icon.
/// </summary>
public interface IMenuBarTitle
{
    /// <summary>
    /// Gets a value indicating whether the platform can show text next to the tray icon.
    /// </summary>
    bool IsSupported
    {
        get;
    }

    /// <summary>
    /// Sets the text shown next to the tray icon. The tray icon must already exist.
    /// </summary>
    /// <param name="title">The text, or <see langword="null"/> to show the icon alone.</param>
    void SetTitle(string? title);
}
