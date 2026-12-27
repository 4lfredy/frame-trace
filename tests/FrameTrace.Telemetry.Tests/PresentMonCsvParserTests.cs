using FrameTrace.Domain;
using FrameTrace.PresentMon;

namespace FrameTrace.Telemetry.Tests;

public class PresentMonCsvParserTests
{
    private const string V1Header = "Application,ProcessID,SwapChainAddress,Runtime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,TimeInSeconds,MsInPresentAPI,MsBetweenPresents,MsBetweenDisplayChange,MsUntilRenderComplete,MsUntilDisplayed,MsGPUActive,MsGPUTime,Dropped";
    private const string V2Header = "Application,ProcessID,SwapChainAddress,PresentRuntime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,CPUStartTime,FrameTime,CPUBusy,CPUWait,GPULatency,GPUTime,GPUBusy,GPUWait,DisplayLatency,DisplayedTime,AnimationError,AnimationTime,MsFlipDelay";

    [Fact]
    public void ParseHeader_V1_MapsColumns()
    {
        var cols = PresentMonCsvParser.ParseHeader(V1Header);
        Assert.NotNull(cols);
        Assert.False(cols!.IsV2);
        Assert.Equal(0, cols.Application);
        Assert.Equal(1, cols.ProcessId);
        Assert.Equal(8, cols.TimeSeconds);
        Assert.Equal(10, cols.FrameTime);
        Assert.Equal(11, cols.DisplayedFrameTime);
        Assert.Equal(14, cols.GpuBusy);
        Assert.Equal(15, cols.GpuTime);
        Assert.Equal(9, cols.CpuBusy);
        Assert.Equal(16, cols.Dropped);
    }

    [Fact]
    public void ParseHeader_V2_MapsColumns()
    {
        var cols = PresentMonCsvParser.ParseHeader(V2Header);
        Assert.NotNull(cols);
        Assert.True(cols!.IsV2);
        Assert.Equal(8, cols.TimeMs);
        Assert.Equal(9, cols.FrameTime);
        Assert.Equal(17, cols.DisplayedFrameTime);
        Assert.Equal(14, cols.GpuBusy);
        Assert.Equal(10, cols.CpuBusy);
        Assert.Equal(13, cols.GpuTime);
    }

    [Fact]
    public void ParseHeader_RejectsMissingFrameTimeOrTime()
    {
        Assert.Null(PresentMonCsvParser.ParseHeader("Application,ProcessID,TimeInSeconds"));
        Assert.Null(PresentMonCsvParser.ParseHeader("Application,ProcessID,FrameTime"));
        Assert.Null(PresentMonCsvParser.ParseHeader(""));
    }

    [Fact]
    public void ParseRow_V1_ReadsValues()
    {
        var cols = PresentMonCsvParser.ParseHeader(V1Header)!;
        var row = PresentMonCsvParser.ParseRow("game.exe,4242,0x1,DXGI,1,0,1,Hardware: Independent Flip,1.5,0.4,8.333,8.5,1.2,2.0,7.9,8.1,0", cols);

        Assert.NotNull(row);
        Assert.Equal("game.exe", row!.Application);
        Assert.Equal(4242, row.ProcessId);
        Assert.Equal(1.5, row.TimeSeconds, 6);
        Assert.Equal(8.333, row.FrameTimeMs, 6);
        Assert.Equal(8.5, row.DisplayedFrameTimeMs!.Value, 6);
        Assert.Equal(7.9, row.GpuBusyMs!.Value, 6);
        Assert.Equal(8.1, row.GpuTimeMs!.Value, 6);
        Assert.Equal(0.4, row.CpuBusyMs!.Value, 6);
        Assert.False(row.Dropped);
    }

    [Fact]
    public void ParseRow_V2_UsesCpuStartTimeAsTime()
    {
        var cols = PresentMonCsvParser.ParseHeader(V2Header)!;
        var row = PresentMonCsvParser.ParseRow("game.exe,100,0x1,DXGI,1,0,1,Hardware,1500,16.667,5.0,1.0,2.0,14.0,14.5,2.0,1.0,16.5,0.1,0.2,0.3", cols);

        Assert.NotNull(row);
        Assert.Equal(1.5, row!.TimeSeconds, 6);
        Assert.Equal(16.667, row.FrameTimeMs, 6);
        Assert.Equal(16.5, row.DisplayedFrameTimeMs!.Value, 6);
        Assert.Equal(14.5, row.GpuBusyMs!.Value, 6);
        Assert.Equal(14.0, row.GpuTimeMs!.Value, 6);
        Assert.Equal(5.0, row.CpuBusyMs!.Value, 6);
    }

    [Fact]
    public void ParseRow_DroppedFlagIsRecognized()
    {
        var cols = PresentMonCsvParser.ParseHeader(V1Header)!;
        var row = PresentMonCsvParser.ParseRow("game.exe,1,0x1,DXGI,1,0,1,Hardware,1.0,0.4,8.3,8.5,1.2,2.0,7.9,8.1,1", cols);
        Assert.NotNull(row);
        Assert.True(row!.Dropped);
    }

    [Fact]
    public void ParseRow_RejectsInvalidRows()
    {
        var cols = PresentMonCsvParser.ParseHeader(V1Header)!;
        Assert.Null(PresentMonCsvParser.ParseRow("", cols));
        Assert.Null(PresentMonCsvParser.ParseRow("game.exe,1,0x1", cols));
        Assert.Null(PresentMonCsvParser.ParseRow("game.exe,1,0x1,DXGI,1,0,1,Hardware,1.0,0.4,0,8.5,1.2,2.0,7.9,8.1,0", cols));
        Assert.Null(PresentMonCsvParser.ParseRow("game.exe,1,0x1,DXGI,1,0,1,Hardware,1.0,0.4,notanumber,8.5,1.2,2.0,7.9,8.1,0", cols));
    }

    [Fact]
    public void ParseFile_ReadsHeaderAndRows()
    {
        string dir = Path.Combine(Path.GetTempPath(), "frametrace-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "capture.csv");
        try
        {
            File.WriteAllLines(path, new[]
            {
                V1Header,
                "game.exe,1,0x1,DXGI,1,0,1,Hardware,0.0,0.4,8.333,8.5,1.2,2.0,7.9,8.1,0",
                "game.exe,1,0x1,DXGI,1,0,1,Hardware,0.008,0.4,8.333,8.5,1.2,2.0,7.9,8.1,0",
                "game.exe,1,0x1,DXGI,1,0,1,Hardware,0.017,0.4,33.333,33.5,1.2,2.0,32.0,32.1,0",
            });

            var frames = PresentMonCsvParser.ParseFile(path);

            Assert.Equal(3, frames.Count);
            Assert.Equal(8.333, frames[0].FrameTimeMs, 3);
            Assert.Equal(33.333, frames[2].FrameTimeMs, 3);
            Assert.Equal(3, PresentMonCsvParser.CountDataLines(path));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void ParseFile_MissingFileReturnsEmpty()
    {
        Assert.Empty(PresentMonCsvParser.ParseFile(Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid().ToString("N") + ".csv")));
    }

    [Fact]
    public void ParseFile_InvalidHeaderReturnsEmpty()
    {
        string path = Path.Combine(Path.GetTempPath(), "frametrace-bad-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            File.WriteAllLines(path, new[] { "foo,bar,baz", "1,2,3" });
            Assert.Empty(PresentMonCsvParser.ParseFile(path));
        }
        finally
        {
            try { File.Delete(path); } catch { /* ignore */ }
        }
    }
}
