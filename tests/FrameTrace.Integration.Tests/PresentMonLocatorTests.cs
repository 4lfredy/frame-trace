using FrameTrace.PresentMon;

namespace FrameTrace.Integration.Tests;

public class PresentMonLocatorTests
{
    [Fact]
    public void Locate_FindsBundledPresentMonAndReadsVersion()
    {
        var info = PresentMonLocator.Locate();

        Assert.True(info.Found, "Bundled PresentMon.exe should be copied to tools/PresentMon in the test output.");
        Assert.True(File.Exists(info.Path));
        Assert.Equal("bundled", info.Source);
        Assert.False(string.IsNullOrWhiteSpace(info.Version));
        Assert.Matches(@"^\d+\.\d+", info.Version);
    }

    [Fact]
    public void Locate_PrefersConfiguredPathWhenValid()
    {
        string bundled = Path.Combine(AppContext.BaseDirectory, "tools", "PresentMon", "PresentMon.exe");
        Assert.True(File.Exists(bundled));

        var info = PresentMonLocator.Locate(bundled);

        Assert.True(info.Found);
        Assert.Equal("settings", info.Source);
        Assert.Equal(Path.GetFullPath(bundled), Path.GetFullPath(info.Path));
    }

    [Fact]
    public void Locate_InvalidConfiguredPathFallsBackToBundled()
    {
        var info = PresentMonLocator.Locate(Path.Combine(Path.GetTempPath(), "no-such-presentmon-" + Guid.NewGuid().ToString("N") + ".exe"));

        Assert.True(info.Found);
        Assert.Equal("bundled", info.Source);
    }

    [Fact]
    public void Locate_DoesNotThrowForEmptyOrWhitespace()
    {
        var a = PresentMonLocator.Locate("");
        var b = PresentMonLocator.Locate("   ");
        Assert.Equal(a.Found, b.Found);
    }
}
