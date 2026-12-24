namespace PayBeat.App.Platform;

/// <summary>
/// Used where the tray cannot show text, such as the Windows notification area.
/// </summary>
public sealed class NullMenuBarTitle : IMenuBarTitle
{
    /// <inheritdoc/>
    public bool IsSupported => false;

    /// <inheritdoc/>
    public void SetTitle(string? title)
    {
    }
}
