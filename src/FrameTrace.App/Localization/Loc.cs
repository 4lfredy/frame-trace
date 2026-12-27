using System.ComponentModel;
using System.Globalization;
using System.Windows;
using FrameTrace.Core;
using FrameTrace.Domain;

namespace FrameTrace.App.Localization;

/// <summary>
/// UI localization service. XAML binds to the indexer (<c>{Binding [Nav.Dashboard], Source={x:Static loc:Loc.Instance}}</c>)
/// and the whole UI refreshes when the language changes. Diagnostic strings live in <see cref="Localizer"/>.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private readonly Dictionary<string, (string Fa, string En)> _strings = new(StringComparer.Ordinal);
    private Language _language = Language.Persian;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    public Language Language => _language;
    public bool IsPersian => _language == Language.Persian;
    public FlowDirection FlowDirection => _language == Language.Persian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    public string this[string key] => T(key);

    private Loc()
    {
        Add("App.Title", "FRAME TRACE", "FRAME TRACE");
        Add("App.Subtitle", "تشخیص هوشمند عملکرد و پایداری بازی", "Intelligent PC performance diagnostics");

        Add("Nav.Dashboard", "داشبورد", "Dashboard");
        Add("Nav.LiveMonitor", "مانیتور زنده", "Live Monitor");
        Add("Nav.GameAnalyzer", "تحلیل بازی", "Game Analyzer");
        Add("Nav.AiDiagnosis", "تشخیص هوشمند", "AI Diagnosis");
        Add("Nav.History", "تاریخچه عملکرد", "Performance History");
        Add("Nav.SystemInfo", "اطلاعات سیستم", "System Information");
        Add("Nav.Settings", "تنظیمات", "Settings");

        Add("Common.Refresh", "بروزرسانی", "Refresh");
        Add("Common.Save", "ذخیره", "Save");
        Add("Common.Cancel", "انصراف", "Cancel");
        Add("Common.Delete", "حذف", "Delete");
        Add("Common.Export", "خروجی", "Export");
        Add("Common.Copy", "کپی", "Copy");
        Add("Common.Yes", "بله", "Yes");
        Add("Common.No", "خیر", "No");
        Add("Common.None", "—", "—");
        Add("Common.Unavailable", "در دسترس نیست", "Unavailable");
        Add("Common.Loading", "در حال بارگذاری…", "Loading…");
        Add("Common.Saved", "ذخیره شد", "Saved");
        Add("Common.Error", "خطا", "Error");
        Add("Common.Synthetic", "دادهٔ مصنوعی (نمایشی)", "Synthetic (demo) data");
        Add("Common.SyntheticShort", "مصنوعی", "Synthetic");
        Add("Common.Real", "اندازه‌گیری واقعی", "Real measurement");
        Add("Common.Admin", "Administrator", "Administrator");
        Add("Common.NotAdmin", "بدون دسترسی Administrator", "Not elevated");
        Add("Common.Version", "نسخه", "Version");
        Add("Common.Seconds", "ثانیه", "s");
        Add("Common.Ms", "میلی‌ثانیه", "ms");
        Add("Common.Confirm", "تأیید", "Confirm");

        Add("Dash.Title", "داشبورد", "Dashboard");
        Add("Dash.Subtitle", "نمای کلی سیستم و عملکرد لحظه‌ای", "System overview and live performance");
        Add("Dash.SystemInfo", "مشخصات سیستم", "System information");
        Add("Dash.LiveCards", "عملکرد لحظه‌ای", "Live performance");
        Add("Dash.Status", "وضعیت عملکرد", "Performance status");
        Add("Dash.Graphs", "نمودارهای زنده", "Live graphs");
        Add("Dash.CpuUsage", "مصرف CPU", "CPU usage");
        Add("Dash.CpuTemp", "دمای CPU", "CPU temperature");
        Add("Dash.CpuFreq", "فرکانس CPU", "CPU frequency");
        Add("Dash.GpuUsage", "مصرف GPU", "GPU usage");
        Add("Dash.GpuTemp", "دمای GPU", "GPU temperature");
        Add("Dash.GpuFreq", "فرکانس GPU", "GPU frequency");
        Add("Dash.RamUsage", "مصرف RAM", "RAM usage");
        Add("Dash.GpuMem", "حافظهٔ GPU", "GPU memory");
        Add("Dash.CurrentGame", "بازی فعلی", "Current game");
        Add("Dash.CurrentFps", "FPS فعلی", "Current FPS");
        Add("Dash.FrameTime", "فریم‌تایم", "Frame time");
        Add("Dash.Cpu", "CPU", "CPU");
        Add("Dash.Gpu", "GPU", "GPU");
        Add("Dash.Ram", "RAM", "RAM");
        Add("Dash.Storage", "ذخیره‌سازی", "Storage");
        Add("Dash.Windows", "ویندوز", "Windows");
        Add("Dash.Display", "نمایشگر", "Display");
        Add("Dash.Power", "پروفایل توان", "Power profile");
        Add("Dash.Motherboard", "مادربرد", "Motherboard");
        Add("Dash.StatusNormal", "عادی", "Normal");
        Add("Dash.StatusPotential", "مشکل احتمالی شناسایی شد", "Potential issue detected");
        Add("Dash.StatusInstability", "ناپایداری عملکرد", "Performance instability");
        Add("Dash.StatusInsufficient", "دادهٔ تشخیصی ناکافی", "Insufficient diagnostic data");
        Add("Dash.StatusHint", "ارزیابی زنده بر اساس آخرین نمونه‌ها؛ برای تشخیص دقیق، «تحلیل بازی» را اجرا کنید.", "Live assessment based on recent samples; run Game Analyzer for a full diagnosis.");
        Add("Dash.NoCaptureYet", "هنوز ضبطی انجام نشده", "No capture yet");
        Add("Dash.LastSession", "آخرین جلسه", "Last session");

        Add("Live.Title", "مانیتور زنده", "Live Monitor");
        Add("Live.Subtitle", "نمونه‌گیری از CPU، GPU، حافظه و دما", "Sampling of CPU, GPU, memory and temperatures");
        Add("Live.Sampling", "در حال نمونه‌گیری", "Sampling");
        Add("Live.Stopped", "متوقف", "Stopped");
        Add("Live.Start", "شروع نمونه‌گیری", "Start sampling");
        Add("Live.Stop", "توقف", "Stop");
        Add("Live.Interval", "بازهٔ نمونه‌گیری", "Sampling interval");
        Add("Live.Samples", "تعداد نمونه‌ها", "Samples");
        Add("Live.NoData", "هنوز نمونه‌ای ثبت نشده است", "No samples yet");
        Add("Live.SensorsUnavailable", "برخی سنسورها در دسترس نیستند (برای دما ممکن است دسترسی Administrator لازم باشد).", "Some sensors are unavailable (temperatures may require Administrator access).");

        Add("Ga.Title", "تحلیل بازی", "Game Analyzer");
        Add("Ga.Subtitle", "ضبط فریم‌تایم با PresentMon و تحلیل لگ", "Frame-time capture with PresentMon and stutter analysis");
        Add("Ga.Processes", "پردازش‌های در حال اجرا", "Running processes");
        Add("Ga.SelectProcess", "انتخاب پردازش", "Select process");
        Add("Ga.RefreshProcesses", "بروزرسانی لیست", "Refresh list");
        Add("Ga.SessionName", "نام جلسه", "Session name");
        Add("Ga.Duration", "مدت ضبط (ثانیه)", "Capture duration (seconds)");
        Add("Ga.Network", "اجرای تشخیص شبکه هم‌زمان", "Run network diagnostics concurrently");
        Add("Ga.Start", "شروع تحلیل", "Start Analysis");
        Add("Ga.Stop", "توقف", "Stop");
        Add("Ga.Capturing", "در حال ضبط…", "Capturing…");
        Add("Ga.Idle", "آماده", "Idle");
        Add("Ga.PresentMonReady", "PresentMon آماده است", "PresentMon ready");
        Add("Ga.PresentMonMissing", "PresentMon پیدا نشد", "PresentMon not found");
        Add("Ga.PresentMonAdminHint", "PresentMon برای ضبط به دسترسی Administrator نیاز دارد. برنامه را به‌عنوان مدیر اجرا کنید یا از حالت نمایشی استفاده کنید.", "PresentMon requires Administrator privileges for capture. Run the app as administrator or use demo mode.");
        Add("Ga.Demo", "حالت نمایشی (دادهٔ مصنوعی)", "Demo mode (synthetic data)");
        Add("Ga.DemoHint", "دادهٔ مصنوعی فقط برای آزمایش موتور تشخیص و رابط کاربری است و اندازه‌گیری واقعی نیست.", "Synthetic data is only for testing the diagnostic engine and UI; it is not a real measurement.");
        Add("Ga.RunDemo", "اجرای ضبط نمایشی", "Run demo capture");
        Add("Ga.Scenario", "سناریوی نمایشی", "Demo scenario");
        Add("Ga.Results", "نتایج تحلیل", "Analysis results");
        Add("Ga.NoResults", "برای دیدن نتایج، یک ضبط را شروع کنید.", "Start a capture to see results.");
        Add("Ga.AvgFps", "میانگین FPS", "Average FPS");
        Add("Ga.OneLow", "1% Low", "1% Low");
        Add("Ga.Median", "میانهٔ فریم‌تایم", "Median frame time");
        Add("Ga.P95", "P95 فریم‌تایم", "P95 frame time");
        Add("Ga.P99", "P99 فریم‌تایم", "P99 frame time");
        Add("Ga.SlowFrames", "فریم‌های کند", "Slow frames");
        Add("Ga.Stutters", "رخدادهای لگ", "Stutter events");
        Add("Ga.Pacing", "سازگاری آهنگ", "Pacing consistency");
        Add("Ga.Frames", "تعداد فریم", "Frames");
        Add("Ga.DurationLabel", "مدت", "Duration");
        Add("Ga.FrameChart", "فریم‌تایم در زمان (میلی‌ثانیه)", "Frame time over time (ms)");
        Add("Ga.Histogram", "توزیع فریم‌تایم", "Frame-time distribution");
        Add("Ga.Timeline", "تایم‌لاین رخدادهای لگ", "Stutter timeline");
        Add("Ga.NoStutters", "رخداد لگی شناسایی نشد.", "No stutter events detected.");
        Add("Ga.EventDetails", "جزئیات رخداد انتخاب‌شده", "Selected event details");
        Add("Ga.SelectEventHint", "یک رخداد را از لیست انتخاب کنید.", "Select an event from the list.");
        Add("Ga.EventTime", "زمان", "Time");
        Add("Ga.EventKind", "نوع", "Kind");
        Add("Ga.EventDuration", "مدت", "Duration");
        Add("Ga.EventPeak", "بیشترین فریم‌تایم", "Peak frame time");
        Add("Ga.EventRatio", "نسبت به خط پایه", "Ratio to baseline");
        Add("Ga.EventCpu", "مصرف CPU در رخداد", "CPU at event");
        Add("Ga.EventGpu", "مصرف GPU در رخداد", "GPU at event");
        Add("Ga.EventCpuTemp", "دمای CPU در رخداد", "CPU temp at event");
        Add("Ga.EventGpuTemp", "دمای GPU در رخداد", "GPU temp at event");
        Add("Ga.EventRam", "مصرف RAM در رخداد", "RAM at event");
        Add("Ga.GoDiagnosis", "مشاهدهٔ تشخیص هوشمند", "Open AI Diagnosis");
        Add("Ga.ExportHtml", "خروجی HTML", "Export HTML");
        Add("Ga.ExportJson", "خروجی JSON", "Export JSON");
        Add("Ga.ExportCsv", "خروجی CSV", "Export CSV");
        Add("Ga.SavedToHistory", "جلسه در تاریخچه ذخیره شد", "Session saved to history");
        Add("Ga.CaptureFailed", "ضبط ناموفق بود", "Capture failed");
        Add("Ga.AccessDenied", "دسترسی رد شد — PresentMon به دسترسی Administrator نیاز دارد.", "Access denied — PresentMon requires Administrator privileges.");
        Add("Ga.NoFrames", "هیچ فریمی ثبت نشد. مطمئن شوید بازی در حال اجراست و پردازش درست انتخاب شده است.", "No frames were recorded. Make sure the game is running and the correct process is selected.");
        Add("Ga.SelectProcessFirst", "ابتدا یک پردازش انتخاب کنید.", "Select a process first.");
        Add("Ga.SyntheticBadge", "دادهٔ مصنوعی", "Synthetic data");
        Add("Ga.RealBadge", "PresentMon", "PresentMon");
        Add("Ga.Process", "پردازش", "Process");
        Add("Ga.Pid", "PID", "PID");
        Add("Ga.Memory", "حافظه", "Memory");
        Add("Ga.Window", "پنجره", "Window");
        Add("Ga.ShowAll", "نمایش همهٔ پردازش‌ها", "Show all processes");
        Add("Ga.ScenarioHealthy", "سالم (بدون لگ)", "Healthy (no stutter)");
        Add("Ga.ScenarioCpu", "محدودیت CPU با لگ", "CPU-bound stutter");
        Add("Ga.ScenarioGpu", "اشباع GPU (روان)", "GPU-bound smooth");
        Add("Ga.ScenarioThermal", "کاهش فرکانس حرارتی", "Thermal throttling");
        Add("Ga.ScenarioMemory", "فشار حافظه", "Memory pressure");

        Add("Ai.Title", "تشخیص هوشمند", "AI Diagnosis");
        Add("Ai.Subtitle", "یافته‌های موتور تشخیصی و توضیح اختیاری AI", "Diagnostic engine findings and optional AI explanation");
        Add("Ai.NoSession", "هنوز جلسه‌ای ثبت نشده است. ابتدا از «تحلیل بازی» یک ضبط انجام دهید.", "No session yet. Run a capture from Game Analyzer first.");
        Add("Ai.Status", "وضعیت", "Status");
        Add("Ai.Findings", "یافته‌ها", "Findings");
        Add("Ai.Recommendations", "توصیه‌ها", "Recommendations");
        Add("Ai.Limitations", "محدودیت‌ها", "Limitations");
        Add("Ai.Explanation", "توضیح AI", "AI explanation");
        Add("Ai.Generate", "تولید توضیح", "Generate explanation");
        Add("Ai.Generating", "در حال تولید…", "Generating…");
        Add("Ai.LocalNote", "به‌صورت پیش‌فرض توضیح به‌صورت محلی و بدون ارسال داده تولید می‌شود. برای فعال‌سازی سرویس AI راه دور، در تنظیمات آن را فعال کرده و رضایت دهید.", "By default the explanation is generated locally without sending data. To enable a remote AI service, turn it on and give consent in Settings.");
        Add("Ai.Consent", "با ارسال خلاصهٔ ساختاریافتهٔ تشخیصی (بدون مسیر فایل یا نام کاربری) به سرویس AI موافقم.", "I consent to sending the structured diagnostic summary (no file paths or usernames) to the AI service.");
        Add("Ai.Provider", "ارائه‌دهنده", "Provider");
        Add("Ai.Model", "مدل", "Model");
        Add("Ai.Remote", "راه دور", "Remote");
        Add("Ai.Local", "محلی", "Local");
        Add("Ai.DeleteConversation", "حذف تاریخچهٔ گفتگو", "Delete conversation");
        Add("Ai.ConversationDeleted", "تاریخچهٔ گفتگو حذف شد", "Conversation deleted");
        Add("Ai.SyntheticNotice", "این جلسه دادهٔ مصنوعی است.", "This session is synthetic data.");
        Add("Ai.Evidence", "شواهد پشتیبان", "Supporting evidence");
        Add("Ai.Contradicting", "شواهد مخالف", "Contradicting evidence");
        Add("Ai.Missing", "اندازه‌گیری‌های غایب", "Missing measurements");
        Add("Ai.NextTest", "تست بعدی", "Next test");
        Add("Ai.Verification", "روش تأیید", "Verification");
        Add("Ai.Action", "اقدام پیشنهادی", "Recommended action");
        Add("Ai.Cause", "علت مشکوک", "Suspected cause");
        Add("Ai.Why", "چرا؟", "Why?");
        Add("Ai.Check", "چه چیزی را بررسی کنید؟", "What to check?");
        Add("Ai.Confirm", "چه نتیجه‌ای فرضیه را تأیید یا رد می‌کند؟", "What confirms or rejects it?");
        Add("Ai.Session", "جلسه", "Session");
        Add("Ai.NoFindings", "یافته‌ای ثبت نشده است.", "No findings recorded.");
        Add("Ai.Summary", "خلاصه", "Summary");

        Add("Hist.Title", "تاریخچه عملکرد", "Performance History");
        Add("Hist.Subtitle", "جلسات ذخیره‌شده، مقایسهٔ قبل/بعد و خروجی گزارش", "Saved sessions, before/after comparison and report export");
        Add("Hist.Search", "جستجو…", "Search…");
        Add("Hist.Sort", "مرتب‌سازی", "Sort");
        Add("Hist.SortDateDesc", "تازه‌ترین", "Newest");
        Add("Hist.SortDateAsc", "قدیمی‌ترین", "Oldest");
        Add("Hist.SortName", "نام", "Name");
        Add("Hist.SortFpsDesc", "بیشترین FPS", "Highest FPS");
        Add("Hist.SortFpsAsc", "کمترین FPS", "Lowest FPS");
        Add("Hist.SortStutters", "بیشترین لگ", "Most stutters");
        Add("Hist.Empty", "هنوز جلسه‌ای ذخیره نشده است.", "No sessions saved yet.");
        Add("Hist.Sessions", "جلسات", "Sessions");
        Add("Hist.Details", "جزئیات جلسه", "Session details");
        Add("Hist.Notes", "یادداشت‌ها", "Notes");
        Add("Hist.SaveNotes", "ذخیرهٔ یادداشت", "Save notes");
        Add("Hist.Delete", "حذف جلسه", "Delete session");
        Add("Hist.DeleteConfirm", "این جلسه و گفتگوی AI آن حذف شود؟", "Delete this session and its AI conversation?");
        Add("Hist.OpenDiagnosis", "مشاهدهٔ تشخیص", "Open diagnosis");
        Add("Hist.ExportHtml", "خروجی HTML", "Export HTML");
        Add("Hist.ExportJson", "خروجی JSON", "Export JSON");
        Add("Hist.ExportCsv", "خروجی CSV", "Export CSV");
        Add("Hist.Exported", "گزارش ذخیره شد", "Report saved");
        Add("Hist.Compare", "مقایسهٔ قبل و بعد", "Before/after comparison");
        Add("Hist.Baseline", "جلسهٔ پایه", "Baseline session");
        Add("Hist.Candidate", "جلسهٔ جدید", "Candidate session");
        Add("Hist.CompareBtn", "مقایسه", "Compare");
        Add("Hist.CompareHint", "دو جلسه را انتخاب کنید تا تفاوت‌ها با هشدارهای شرایط تست نمایش داده شود.", "Select two sessions to see deltas with test-condition warnings.");
        Add("Hist.Verdict", "نتیجه", "Verdict");
        Add("Hist.Warnings", "هشدارها", "Warnings");
        Add("Hist.Metric", "معیار", "Metric");
        Add("Hist.Delta", "تغییر", "Delta");
        Add("Hist.AvgFps", "میانگین FPS", "Average FPS");
        Add("Hist.OneLow", "1% Low", "1% Low");
        Add("Hist.P95", "P95 فریم‌تایم", "P95 frame time");
        Add("Hist.P99", "P99 فریم‌تایم", "P99 frame time");
        Add("Hist.Stutters", "رخدادهای لگ", "Stutter events");
        Add("Hist.CpuAvg", "میانگین CPU", "CPU average");
        Add("Hist.GpuAvg", "میانگین GPU", "GPU average");
        Add("Hist.RamAvg", "میانگین RAM", "RAM average");
        Add("Hist.CpuTemp", "بیشترین دمای CPU", "Max CPU temp");
        Add("Hist.GpuTemp", "بیشترین دمای GPU", "Max GPU temp");
        Add("Hist.SelectBoth", "دو جلسه را انتخاب کنید.", "Select both sessions.");
        Add("Hist.Date", "تاریخ", "Date");
        Add("Hist.Duration", "مدت", "Duration");
        Add("Hist.Status", "وضعیت", "Status");
        Add("Hist.Mode", "حالت", "Mode");

        Add("Sys.Title", "اطلاعات سیستم", "System Information");
        Add("Sys.Subtitle", "سخت‌افزار، سیستم‌عامل، PresentMon و وضعیت سنسورها", "Hardware, OS, PresentMon and sensor availability");
        Add("Sys.Hardware", "سخت‌افزار", "Hardware");
        Add("Sys.PresentMon", "PresentMon", "PresentMon");
        Add("Sys.Sensors", "وضعیت سنسورها", "Sensor availability");
        Add("Sys.App", "برنامه", "Application");
        Add("Sys.DataDir", "پوشهٔ داده", "Data folder");
        Add("Sys.CopyInfo", "کپی اطلاعات", "Copy information");
        Add("Sys.Copied", "اطلاعات کپی شد", "Information copied");
        Add("Sys.Found", "پیدا شد", "Found");
        Add("Sys.NotFound", "پیدا نشد", "Not found");
        Add("Sys.Version", "نسخه", "Version");
        Add("Sys.Source", "منبع", "Source");
        Add("Sys.Path", "مسیر", "Path");
        Add("Sys.Elevated", "دسترسی Administrator", "Administrator privileges");
        Add("Sys.SensorAvailable", "در دسترس", "Available");
        Add("Sys.SensorUnavailable", "در دسترس نیست", "Unavailable");
        Add("Sys.Sensor.cpu.temp", "دمای CPU", "CPU temperature");
        Add("Sys.Sensor.cpu.load", "مصرف CPU", "CPU load");
        Add("Sys.Sensor.cpu.clock", "فرکانس CPU", "CPU clock");
        Add("Sys.Sensor.cpu.power", "توان CPU", "CPU power");
        Add("Sys.Sensor.gpu.load", "مصرف GPU", "GPU load");
        Add("Sys.Sensor.gpu.temp", "دمای GPU", "GPU temperature");
        Add("Sys.Sensor.gpu.clock", "فرکانس GPU", "GPU clock");
        Add("Sys.Sensor.gpu.power", "توان GPU", "GPU power");
        Add("Sys.Sensor.gpu.fan", "فن GPU", "GPU fan");
        Add("Sys.Sensor.gpu.memory", "حافظهٔ GPU", "GPU memory");
        Add("Sys.Sensor.ram", "حافظه (RAM)", "Memory (RAM)");
        Add("Sys.Sensor.storage", "دمای ذخیره‌سازی", "Storage temperature");
        Add("Sys.CpuCores", "هسته‌ها", "Cores");
        Add("Sys.GpuMemory", "حافظهٔ GPU", "GPU memory");
        Add("Sys.RamConfig", "پیکربندی RAM", "RAM configuration");
        Add("Sys.Storage", "ذخیره‌سازی", "Storage");
        Add("Sys.Windows", "ویندوز", "Windows");
        Add("Sys.Power", "پروفایل توان", "Power profile");
        Add("Sys.Display", "نمایشگر", "Display");
        Add("Sys.Motherboard", "مادربرد", "Motherboard");
        Add("Sys.LhmError", "خطای LibreHardwareMonitor", "LibreHardwareMonitor error");

        Add("Set.Title", "تنظیمات", "Settings");
        Add("Set.Subtitle", "زبان، نمونه‌گیری، آستانه‌های تشخیص، PresentMon، شبکه و AI", "Language, sampling, thresholds, PresentMon, network and AI");
        Add("Set.General", "عمومی", "General");
        Add("Set.Language", "زبان", "Language");
        Add("Set.LanguageFa", "فارسی", "Persian");
        Add("Set.LanguageEn", "English", "English");
        Add("Set.Sampling", "نمونه‌گیری", "Sampling");
        Add("Set.SampleInterval", "بازهٔ نمونه‌گیری (میلی‌ثانیه)", "Sampling interval (ms)");
        Add("Set.DefaultDuration", "مدت پیش‌فرض ضبط (ثانیه)", "Default capture duration (seconds)");
        Add("Set.Thresholds", "آستانه‌های تشخیص لگ", "Stutter detection thresholds");
        Add("Set.StutterRatio", "نسبت آستانهٔ لگ (× میانه)", "Stutter threshold ratio (× median)");
        Add("Set.MinSpike", "حداقل فریم‌تایم پرش (میلی‌ثانیه)", "Minimum spike frame time (ms)");
        Add("Set.SlowRatio", "نسبت فریم کند (× میانه)", "Slow frame ratio (× median)");
        Add("Set.LongFreeze", "آستانهٔ فریز طولانی (میلی‌ثانیه)", "Long freeze threshold (ms)");
        Add("Set.PresentMon", "PresentMon", "PresentMon");
        Add("Set.PresentMonPath", "مسیر PresentMon", "PresentMon path");
        Add("Set.PresentMonAuto", "اگر خالی باشد، نسخهٔ همراه برنامه به‌صورت خودکار استفاده می‌شود.", "When empty, the bundled copy is used automatically.");
        Add("Set.Browse", "انتخاب فایل…", "Browse…");
        Add("Set.KeepCsv", "نگه‌داشتن فایل CSV خام", "Keep raw CSV file");
        Add("Set.Network", "شبکه", "Network");
        Add("Set.NetworkEndpoint", "نقطهٔ آزمون شبکه", "Network test endpoint");
        Add("Set.PingCount", "تعداد پینگ", "Ping count");
        Add("Set.Ai", "هوش مصنوعی (اختیاری)", "AI (optional)");
        Add("Set.AiEnabled", "فعال‌سازی لایهٔ AI", "Enable AI layer");
        Add("Set.AiConsent", "رضایت برای ارسال خلاصهٔ تشخیصی به سرویس AI", "Consent to send diagnostic summary to the AI service");
        Add("Set.AiBaseUrl", "آدرس سرویس (OpenAI-compatible)", "Service base URL (OpenAI-compatible)");
        Add("Set.AiModel", "نام مدل", "Model name");
        Add("Set.ApiKey", "کلید API", "API key");
        Add("Set.ApiKeyPlaceholder", "کلید API را وارد کنید (با DPAPI ذخیره می‌شود)", "Enter API key (stored with DPAPI)");
        Add("Set.SaveKey", "ذخیرهٔ کلید", "Save key");
        Add("Set.ClearKey", "حذف کلید", "Clear key");
        Add("Set.KeyStored", "کلید API ذخیره شده است", "API key is stored");
        Add("Set.KeyNotStored", "کلید API ذخیره نشده است", "No API key stored");
        Add("Set.KeySaved", "کلید API با امنیت DPAPI ذخیره شد", "API key stored securely with DPAPI");
        Add("Set.KeyCleared", "کلید API حذف شد", "API key removed");
        Add("Set.Save", "ذخیرهٔ تنظیمات", "Save settings");
        Add("Set.Saved", "تنظیمات ذخیره شد", "Settings saved");
        Add("Set.Reset", "بازگردانی پیش‌فرض‌ها", "Reset to defaults");
        Add("Set.ResetConfirm", "همهٔ تنظیمات به حالت پیش‌فرض برگردد؟", "Reset all settings to defaults?");
        Add("Set.Data", "داده‌ها", "Data");
        Add("Set.OpenDataFolder", "باز کردن پوشهٔ داده", "Open data folder");
        Add("Set.DeleteAll", "حذف همهٔ جلسات و گفتگوها", "Delete all sessions and conversations");
        Add("Set.DeleteAllConfirm", "همهٔ جلسات، گزارش‌ها و گفتگوهای AI حذف شوند؟ این عمل برگشت‌پذیر نیست.", "Delete all sessions, reports and AI conversations? This cannot be undone.");
        Add("Set.Deleted", "همهٔ داده‌ها حذف شد", "All data deleted");
        Add("Set.About", "درباره", "About");
        Add("Set.AboutText", "FRAME TRACE 1.0.0 — ابزار تشخیصی عملکرد؛ هیچ تغییری در سیستم اعمال نمی‌کند.", "FRAME TRACE 1.0.0 — a diagnostic tool; it never modifies your system.");
        Add("Set.InvalidNumber", "مقدار واردشده نامعتبر است.", "The entered value is invalid.");

        Add("Main.StatusReady", "آماده", "Ready");
        Add("Main.StatusCapturing", "در حال ضبط", "Capturing");
        Add("Main.PresentMonMissing", "PresentMon پیدا نشد", "PresentMon not found");
    }

    private void Add(string key, string fa, string en) => _strings[key] = (fa, en);

    public string T(string key)
    {
        if (_strings.TryGetValue(key, out var pair)) return _language == Language.Persian ? pair.Fa : pair.En;
        return Localizer.T(key, _language);
    }

    public string F(string key, params object[] args)
    {
        string s = T(key);
        try { return string.Format(CultureInfo.InvariantCulture, s, args); }
        catch { return s; }
    }

    public void SetLanguage(Language language)
    {
        _language = language;
        Localizer.SetLanguage(language);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsPersian)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FlowDirection)));
        LanguageChanged?.Invoke();
    }
}
