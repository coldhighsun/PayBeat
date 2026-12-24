using PayBeat.App.Platform;

namespace PayBeat.App.Tests.Fakes;

/// <summary>
/// Recording <see cref="IMenuBarTitle"/> for tray tests.
/// </summary>
public sealed class FakeMenuBarTitle : IMenuBarTitle
{
    /// <summary>
    /// Gets the title last set.
    /// </summary>
    public string? Title
    {
        get; private set;
    }

    /// <inheritdoc/>
    public bool IsSupported
    {
        get; init;
    } = true;

    /// <inheritdoc/>
    public void SetTitle(string? title) => Title = title;
}
