using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.Persistence;

namespace FrameTrace.Integration.Tests;

public class SqliteSessionRepositoryTests : IDisposable
{
    private readonly string _dir;
    private readonly SqliteSessionRepository _repo;

    public SqliteSessionRepositoryTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "frametrace-repo-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _repo = new SqliteSessionRepository(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* ignore */ }
    }

    private static CaptureSession MakeSession(string name, string game, bool synthetic = false, DateTimeOffset? started = null)
    {
        var start = started ?? new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        return new CaptureSession
        {
            Id = Guid.NewGuid(),
            Name = name,
            GameName = game,
            ProcessName = game + ".exe",
            ProcessId = 1234,
            StartedAt = start,
            EndedAt = start.AddSeconds(60),
            DurationSeconds = 60,
            Mode = synthetic ? CaptureMode.Synthetic : CaptureMode.PresentMon,
            IsSynthetic = synthetic,
            FrameStats = new FrameTimeStats { FrameCount = 3600, AverageFps = 60, OnePercentLowFps = 45, StutterEventCount = 2 },
            Telemetry = new TelemetrySummary { SampleCount = 60, CpuAvgPercent = 40 },
            StutterEvents = new List<StutterEvent> { new() { Index = 1, PeakFrameTimeMs = 80, Kind = StutterKind.IsolatedSpike } },
            Report = new DiagnosticReport
            {
                Status = SystemStatus.PotentialIssue,
                StatusKey = TextKeys.StatusPotentialIssue,
                SummaryKey = TextKeys.SummaryPotentialIssue,
                Findings = new List<DiagnosticFinding> { new() { Id = "frame.stutter", Category = FindingCategory.FramePacing, Severity = Severity.Medium, Confidence = ConfidenceLevel.ConfirmedObservation, TitleKey = TextKeys.FindingStutterTitle } },
            },
            Hardware = new HardwareInfo { CpuName = "Test CPU", GpuName = "Test GPU" },
            FrameSeries = new List<FrameSeriesPoint> { new() { TimeSeconds = 1, AverageFrameTimeMs = 16.6, MaxFrameTimeMs = 20, Fps = 60, FrameCount = 60 } },
            HistogramBucketMs = 2,
            HistogramCounts = new List<double> { 1, 2, 3 },
            TelemetrySeries = new List<TelemetrySample> { new() { Timestamp = start, CpuTotalPercent = 40 } },
        };
    }

    [Fact]
    public async Task Initialize_CreatesDatabase()
    {
        await _repo.InitializeAsync();
        Assert.True(File.Exists(_repo.DatabasePath));
        Assert.Equal(0, await _repo.CountAsync());
    }

    [Fact]
    public async Task SaveAndGet_RoundtripsFullSession()
    {
        await _repo.InitializeAsync();
        var session = MakeSession("Morning run", "game-a");
        await _repo.SaveSessionAsync(session);

        var loaded = await _repo.GetSessionAsync(session.Id);

        Assert.NotNull(loaded);
        Assert.Equal(session.Name, loaded!.Name);
        Assert.Equal(session.GameName, loaded.GameName);
        Assert.Equal(session.FrameStats.FrameCount, loaded.FrameStats.FrameCount);
        Assert.Equal(session.FrameStats.AverageFps, loaded.FrameStats.AverageFps);
        Assert.Equal(session.StutterEvents.Count, loaded.StutterEvents.Count);
        Assert.Equal(session.Report.Findings.Count, loaded.Report.Findings.Count);
        Assert.Equal(session.Report.Status, loaded.Report.Status);
        Assert.Equal(session.HistogramCounts.Count, loaded.HistogramCounts.Count);
        Assert.Equal(session.FrameSeries.Count, loaded.FrameSeries.Count);
        Assert.Equal(session.TelemetrySeries.Count, loaded.TelemetrySeries.Count);
        Assert.Equal("Test CPU", loaded.Hardware.CpuName);
    }

    [Fact]
    public async Task Get_MissingIdReturnsNull()
    {
        await _repo.InitializeAsync();
        Assert.Null(await _repo.GetSessionAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task List_SortsByDateDescendingAndAscending()
    {
        await _repo.InitializeAsync();
        var older = MakeSession("Older", "game-a", started: new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero));
        var newer = MakeSession("Newer", "game-b", started: new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero));
        await _repo.SaveSessionAsync(older);
        await _repo.SaveSessionAsync(newer);

        var desc = await _repo.ListSessionsAsync(null, "date_desc");
        var asc = await _repo.ListSessionsAsync(null, "date_asc");

        Assert.Equal(2, desc.Count);
        Assert.Equal("Newer", desc[0].Name);
        Assert.Equal("Older", asc[0].Name);
    }

    [Fact]
    public async Task List_SearchMatchesNameAndGame()
    {
        await _repo.InitializeAsync();
        await _repo.SaveSessionAsync(MakeSession("Ranked match", "valorant"));
        await _repo.SaveSessionAsync(MakeSession("Practice", "cs2"));

        var byName = await _repo.ListSessionsAsync("ranked");
        var byGame = await _repo.ListSessionsAsync("CS2");
        var none = await _repo.ListSessionsAsync("nothing-matches");

        Assert.Single(byName);
        Assert.Single(byGame);
        Assert.Empty(none);
    }

    [Fact]
    public async Task UpdateNotes_Persists()
    {
        await _repo.InitializeAsync();
        var session = MakeSession("Notes test", "game-a");
        await _repo.SaveSessionAsync(session);

        await _repo.UpdateNotesAsync(session.Id, "after driver update");

        var loaded = await _repo.GetSessionAsync(session.Id);
        Assert.Equal("after driver update", loaded!.Notes);
    }

    [Fact]
    public async Task Delete_RemovesSessionAndAiMessages()
    {
        await _repo.InitializeAsync();
        var session = MakeSession("Delete me", "game-a");
        await _repo.SaveSessionAsync(session);
        await _repo.SaveAiMessageAsync(new AiMessage { SessionId = session.Id, Role = AiRole.User, Content = "hi", CreatedAt = DateTimeOffset.Now });

        await _repo.DeleteSessionAsync(session.Id);

        Assert.Null(await _repo.GetSessionAsync(session.Id));
        Assert.Empty(await _repo.GetAiMessagesAsync(session.Id));
    }

    [Fact]
    public async Task SaveSession_IsUpsert()
    {
        await _repo.InitializeAsync();
        var session = MakeSession("Upsert", "game-a");
        await _repo.SaveSessionAsync(session);
        await _repo.SaveSessionAsync(session with { Name = "Upsert renamed" });

        Assert.Equal(1, await _repo.CountAsync());
        var loaded = await _repo.GetSessionAsync(session.Id);
        Assert.Equal("Upsert renamed", loaded!.Name);
    }

    [Fact]
    public async Task AiMessages_AreStoredAndFilteredBySession()
    {
        await _repo.InitializeAsync();
        var s1 = MakeSession("A", "game-a");
        var s2 = MakeSession("B", "game-b");
        await _repo.SaveSessionAsync(s1);
        await _repo.SaveSessionAsync(s2);

        await _repo.SaveAiMessageAsync(new AiMessage { SessionId = s1.Id, Role = AiRole.User, Content = "question 1", CreatedAt = DateTimeOffset.Now });
        await _repo.SaveAiMessageAsync(new AiMessage { SessionId = s1.Id, Role = AiRole.Assistant, Content = "answer 1", CreatedAt = DateTimeOffset.Now.AddSeconds(1) });
        await _repo.SaveAiMessageAsync(new AiMessage { SessionId = s2.Id, Role = AiRole.User, Content = "question 2", CreatedAt = DateTimeOffset.Now });

        var forS1 = await _repo.GetAiMessagesAsync(s1.Id);
        var all = await _repo.GetAiMessagesAsync(null);

        Assert.Equal(2, forS1.Count);
        Assert.Equal("question 1", forS1[0].Content);
        Assert.Equal(AiRole.Assistant, forS1[1].Role);
        Assert.Equal(3, all.Count);
    }

    [Fact]
    public async Task DeleteAll_ClearsEverything()
    {
        await _repo.InitializeAsync();
        await _repo.SaveSessionAsync(MakeSession("A", "game-a"));
        await _repo.SaveSessionAsync(MakeSession("B", "game-b"));
        await _repo.SaveAiMessageAsync(new AiMessage { Role = AiRole.User, Content = "x", CreatedAt = DateTimeOffset.Now });

        await _repo.DeleteAllAsync();

        Assert.Equal(0, await _repo.CountAsync());
        Assert.Empty(await _repo.GetAiMessagesAsync(null));
    }

    [Fact]
    public async Task DataPersistsAcrossRepositoryInstances()
    {
        await _repo.InitializeAsync();
        var session = MakeSession("Persistent", "game-a");
        await _repo.SaveSessionAsync(session);

        var second = new SqliteSessionRepository(_dir);
        await second.InitializeAsync();
        var loaded = await second.GetSessionAsync(session.Id);

        Assert.NotNull(loaded);
        Assert.Equal("Persistent", loaded!.Name);
    }
}
