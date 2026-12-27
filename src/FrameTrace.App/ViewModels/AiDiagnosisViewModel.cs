using System.Collections.ObjectModel;
using FrameTrace.AI;
using FrameTrace.App.Infrastructure;
using FrameTrace.App.Localization;
using FrameTrace.App.Services;
using FrameTrace.Core;
using FrameTrace.Domain;
using FrameTrace.Persistence;

namespace FrameTrace.App.ViewModels;

public sealed class FindingItem
{
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Cause { get; init; } = "";
    public string Action { get; init; } = "";
    public string NextTest { get; init; } = "";
    public string Verification { get; init; } = "";
    public string ConfidenceText { get; init; } = "";
    public string SeverityText { get; init; } = "";
    public string CategoryText { get; init; } = "";
    public int ConfidenceLevel { get; init; }
    public int SeverityLevel { get; init; }
    public List<string> Supporting { get; init; } = new();
    public List<string> Contradicting { get; init; } = new();
    public List<string> Missing { get; init; } = new();
    public bool HasSupporting => Supporting.Count > 0;
    public bool HasContradicting => Contradicting.Count > 0;
    public bool HasMissing => Missing.Count > 0;
    public bool HasNextTest => !string.IsNullOrWhiteSpace(NextTest);
    public bool HasVerification => !string.IsNullOrWhiteSpace(Verification);
    public bool HasAction => !string.IsNullOrWhiteSpace(Action);
}

public sealed class RecommendationItem
{
    public string Title { get; init; } = "";
    public string Why { get; init; } = "";
    public string Check { get; init; } = "";
    public string Confirmation { get; init; } = "";
}

public sealed class AiDiagnosisViewModel : ViewModelBase
{
    private readonly AppState _state;
    private readonly AiOrchestrator _ai;
    private readonly SqliteSessionRepository _repository;

    public Action<Section>? NavigateRequested { get; set; }

    private CaptureSession? _session;
    private string _statusText = "", _summaryText = "", _sessionText = "", _explanationText = "", _explanationMeta = "", _consentLabel = "", _localNote = "";
    private int _statusLevel = 3;
    private bool _isGenerating, _hasExplanation, _isSynthetic;
    private ObservableCollection<FindingItem> _findings = new();
    private ObservableCollection<RecommendationItem> _recommendations = new();
    private ObservableCollection<string> _limitations = new();

    public bool HasSession => _session != null;
    public bool NoSessionVisible => _session == null;
    public bool IsSynthetic { get => _isSynthetic; private set => Set(ref _isSynthetic, value); }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }
    public string SummaryText { get => _summaryText; private set => Set(ref _summaryText, value); }
    public string SessionText { get => _sessionText; private set => Set(ref _sessionText, value); }
    public int StatusLevel { get => _statusLevel; private set => Set(ref _statusLevel, value); }
    public ObservableCollection<FindingItem> Findings { get => _findings; private set => Set(ref _findings, value); }
    public ObservableCollection<RecommendationItem> Recommendations { get => _recommendations; private set => Set(ref _recommendations, value); }
    public ObservableCollection<string> Limitations { get => _limitations; private set => Set(ref _limitations, value); }
    public bool HasFindings => Findings.Count > 0;
    public bool HasRecommendations => Recommendations.Count > 0;
    public bool HasLimitations => Limitations.Count > 0;
    public string ExplanationText { get => _explanationText; private set => Set(ref _explanationText, value); }
    public string ExplanationMeta { get => _explanationMeta; private set => Set(ref _explanationMeta, value); }
    public bool HasExplanation { get => _hasExplanation; private set => Set(ref _hasExplanation, value); }
    public bool IsGenerating { get => _isGenerating; private set { if (Set(ref _isGenerating, value)) { OnPropertyChanged(nameof(CanGenerate)); } } }
    public bool CanGenerate => !IsGenerating && HasSession;
    public string LocalNote { get => _localNote; private set => Set(ref _localNote, value); }
    public string ConsentLabel { get => _consentLabel; private set => Set(ref _consentLabel, value); }
    public bool ConsentGiven
    {
        get => _state.Settings.AiConsentGiven;
        set
        {
            if (_state.Settings.AiConsentGiven == value) return;
            _state.UpdateSettings(_state.Settings with { AiConsentGiven = value });
            OnPropertyChanged();
        }
    }

    public AsyncRelayCommand GenerateCommand { get; }
    public AsyncRelayCommand DeleteConversationCommand { get; }

    public AiDiagnosisViewModel(AppState state, AiOrchestrator ai, SqliteSessionRepository repository)
    {
        _state = state;
        _ai = ai;
        _repository = repository;
        GenerateCommand = new AsyncRelayCommand(GenerateAsync, () => CanGenerate);
        DeleteConversationCommand = new AsyncRelayCommand(DeleteConversationAsync, () => HasSession);
        _state.CurrentSessionChanged += s => OnUi(() => SetSession(s));
        _state.SettingsChanged += () => OnUi(() => { OnPropertyChanged(nameof(ConsentGiven)); RefreshLocalization(); });
        RefreshLocalization();
        SetSession(_state.CurrentSession);
    }

    public override void OnNavigatedTo()
    {
        if (_state.CurrentSession != null && _state.CurrentSession.Id != _session?.Id) SetSession(_state.CurrentSession);
        RefreshLocalization();
    }

    protected override void RefreshLocalization()
    {
        var loc = Loc.Instance;
        LocalNote = loc.T("Ai.LocalNote");
        ConsentLabel = loc.T("Ai.Consent");
        if (_session != null) BuildFromSession(_session);
    }

    private void SetSession(CaptureSession? session)
    {
        _session = session;
        OnPropertyChanged(nameof(HasSession));
        OnPropertyChanged(nameof(NoSessionVisible));
        OnPropertyChanged(nameof(CanGenerate));
        DeleteConversationCommand.RaiseCanExecuteChanged();
        GenerateCommand.RaiseCanExecuteChanged();
        if (session == null)
        {
            Findings = new();
            Recommendations = new();
            Limitations = new();
            ExplanationText = "";
            ExplanationMeta = "";
            HasExplanation = false;
            return;
        }
        BuildFromSession(session);
        _ = LoadConversationAsync(session);
    }

    private void BuildFromSession(CaptureSession session)
    {
        var lang = Loc.Instance.Language;
        var report = session.Report;
        IsSynthetic = session.IsSynthetic;
        StatusLevel = (int)report.Status;
        StatusText = Localizer.Status(report.Status, lang);
        SummaryText = Localizer.Format(report.SummaryKey, report.SummaryArgs, lang);
        SessionText = $"{session.Name} — {session.GameName} — {Fmt.Num(session.FrameStats.AverageFps)} FPS";

        Findings = new ObservableCollection<FindingItem>(report.Findings.Select(f => new FindingItem
        {
            Title = Localizer.T(f.TitleKey, lang),
            Description = Localizer.Format(f.DescriptionKey, f.Args, lang),
            Cause = Localizer.T(f.SuspectedCauseKey, lang),
            Action = string.IsNullOrEmpty(f.RecommendedActionKey) ? "" : Localizer.T(f.RecommendedActionKey, lang),
            NextTest = string.IsNullOrEmpty(f.NextTestKey) ? "" : Localizer.T(f.NextTestKey, lang),
            Verification = string.IsNullOrEmpty(f.VerificationKey) ? "" : Localizer.T(f.VerificationKey, lang),
            ConfidenceText = Localizer.Confidence(f.Confidence, lang),
            SeverityText = Localizer.Severity(f.Severity, lang),
            CategoryText = Localizer.Category(f.Category, lang),
            ConfidenceLevel = (int)f.Confidence,
            SeverityLevel = (int)f.Severity,
            Supporting = f.SupportingEvidence.Select(e => Localizer.Format(e.Key, e.Args, lang)).ToList(),
            Contradicting = f.ContradictingEvidence.Select(e => Localizer.Format(e.Key, e.Args, lang)).ToList(),
            Missing = f.MissingMeasurements.Select(m => Localizer.T(m, lang)).ToList(),
        }));
        Recommendations = new ObservableCollection<RecommendationItem>(report.Recommendations.Select(r => new RecommendationItem
        {
            Title = Localizer.T(r.TitleKey, lang),
            Why = Localizer.T(r.WhyKey, lang),
            Check = Localizer.T(r.CheckKey, lang),
            Confirmation = Localizer.T(r.ConfirmationKey, lang),
        }));
        Limitations = new ObservableCollection<string>(report.Limitations.Select(l => Localizer.T(l, lang)));
        OnPropertyChanged(nameof(HasFindings));
        OnPropertyChanged(nameof(HasRecommendations));
        OnPropertyChanged(nameof(HasLimitations));
    }

    private async Task LoadConversationAsync(CaptureSession session)
    {
        try
        {
            var messages = await _repository.GetAiMessagesAsync(session.Id).ConfigureAwait(false);
            var last = messages.LastOrDefault(m => m.Role == AiRole.Assistant);
            OnUi(() =>
            {
                if (_session?.Id != session.Id) return;
                if (last != null)
                {
                    ExplanationText = last.Content;
                    ExplanationMeta = FormatMeta(last.Provider, last.Model, last.IsRemote, null);
                    HasExplanation = true;
                }
                else
                {
                    ExplanationText = "";
                    ExplanationMeta = "";
                    HasExplanation = false;
                }
            });
        }
        catch { /* ignore */ }
    }

    private async Task GenerateAsync()
    {
        var session = _session;
        if (session == null || IsGenerating) return;
        IsGenerating = true;
        GenerateCommand.RaiseCanExecuteChanged();
        try
        {
            var result = await _ai.ExplainAsync(session, CancellationToken.None).ConfigureAwait(false);
            await _repository.SaveAiMessageAsync(new AiMessage
            {
                SessionId = session.Id,
                Role = AiRole.Assistant,
                Content = result.Text,
                CreatedAt = DateTimeOffset.Now,
                Provider = result.Provider,
                Model = result.Model,
                IsRemote = result.IsRemote,
            }).ConfigureAwait(false);
            OnUi(() =>
            {
                ExplanationText = result.Text;
                ExplanationMeta = FormatMeta(result.Provider, result.Model, result.IsRemote, result.FallbackReasonKey);
                HasExplanation = true;
            });
        }
        catch (Exception ex)
        {
            OnUi(() =>
            {
                ExplanationText = Loc.Instance.T("Common.Error") + ": " + ex.Message;
                ExplanationMeta = "";
                HasExplanation = true;
            });
        }
        finally
        {
            IsGenerating = false;
            GenerateCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task DeleteConversationAsync()
    {
        var session = _session;
        if (session == null) return;
        try
        {
            await _repository.DeleteAiMessagesAsync(session.Id).ConfigureAwait(false);
            OnUi(() =>
            {
                ExplanationText = "";
                ExplanationMeta = "";
                HasExplanation = false;
                SummaryText = SummaryText; // keep
            });
        }
        catch { /* ignore */ }
    }

    private static string FormatMeta(string provider, string model, bool isRemote, string? reasonKey)
    {
        var loc = Loc.Instance;
        string kind = loc.T(isRemote ? "Ai.Remote" : "Ai.Local");
        string meta = $"{loc.T("Ai.Provider")}: {provider} · {loc.T("Ai.Model")}: {model} · {kind}";
        if (!string.IsNullOrEmpty(reasonKey)) meta += " — " + Localizer.T(reasonKey, loc.Language);
        return meta;
    }
}
