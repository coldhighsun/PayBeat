using System.Globalization;
using AwesomeAssertions;
using PayBeat.App.Platform;
using Xunit;

namespace PayBeat.App.Tests.Platform;

public class SystemLanguageTests
{
    [Fact]
    public void Current_OnMacOs_IgnoresTheProcessCulture()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "macOS only");

        var original = CultureInfo.CurrentUICulture;
        try
        {
            // A culture no system reports as its preferred language, like one taken from LANG.
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

            SystemLanguage.Current().Should().NotBeEmpty();
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }
}
