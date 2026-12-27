using System.Globalization;
using System.Text;
using FrameTrace.Domain;

namespace FrameTrace.Core;

/// <summary>Bilingual (Persian / English) text templates for diagnostics, reports and the AI layer.</summary>
public static class Localizer
{
    public static Language Current { get; private set; } = Language.Persian;

    public static void SetLanguage(Language language) => Current = language;

    public static string T(string key) => T(key, Current);

    public static string T(string key, Language language)
    {
        var dict = language == Language.Persian ? Fa : En;
        return dict.TryGetValue(key, out var v) ? v : (En.TryGetValue(key, out var e) ? e : key);
    }

    public static string Format(string key, IReadOnlyDictionary<string, object?>? args) => Format(key, args, Current);

    public static string Format(string key, IReadOnlyDictionary<string, object?>? args, Language language)
    {
        string template = T(key, language);
        if (args == null || args.Count == 0) return template;
        var sb = new StringBuilder(template);
        foreach (var kv in args)
        {
            sb.Replace("{" + kv.Key + "}", Convert.ToString(kv.Value, CultureInfo.InvariantCulture) ?? "");
        }
        return sb.ToString();
    }

    public static string Format(string key, params (string Name, object? Value)[] args)
    {
        var d = new Dictionary<string, object?>();
        foreach (var (name, value) in args) d[name] = value;
        return Format(key, d);
    }

    public static string Confidence(ConfidenceLevel level) => Confidence(level, Current);

    public static string Confidence(ConfidenceLevel level, Language language) => T(level switch
    {
        ConfidenceLevel.ConfirmedObservation => TextKeys.ConfConfirmed,
        ConfidenceLevel.HighConfidence => TextKeys.ConfHigh,
        ConfidenceLevel.ModerateHypothesis => TextKeys.ConfModerate,
        ConfidenceLevel.LowConfidence => TextKeys.ConfLow,
        _ => TextKeys.ConfInsufficient,
    }, language);

    public static string Severity(Severity s) => Severity(s, Current);

    public static string Severity(Severity s, Language language) => T(s switch
    {
        Domain.Severity.Info => TextKeys.SevInfo,
        Domain.Severity.Low => TextKeys.SevLow,
        Domain.Severity.Medium => TextKeys.SevMedium,
        Domain.Severity.High => TextKeys.SevHigh,
        _ => TextKeys.SevCritical,
    }, language);

    public static string Category(FindingCategory c) => Category(c, Current);

    public static string Category(FindingCategory c, Language language) => T(c switch
    {
        FindingCategory.FramePacing => TextKeys.CatFramePacing,
        FindingCategory.Cpu => TextKeys.CatCpu,
        FindingCategory.Gpu => TextKeys.CatGpu,
        FindingCategory.Memory => TextKeys.CatMemory,
        FindingCategory.Storage => TextKeys.CatStorage,
        FindingCategory.Thermal => TextKeys.CatThermal,
        FindingCategory.Network => TextKeys.CatNetwork,
        _ => TextKeys.CatDataQuality,
    }, language);

    public static string StutterKind(StutterKind k) => StutterKind(k, Current);

    public static string StutterKind(StutterKind k, Language language) => T(k switch
    {
        Domain.StutterKind.IsolatedSpike => TextKeys.StutterIsolated,
        Domain.StutterKind.RepeatedSpikes => TextKeys.StutterRepeated,
        Domain.StutterKind.LongFreeze => TextKeys.StutterFreeze,
        Domain.StutterKind.PacingInstability => TextKeys.StutterPacing,
        _ => TextKeys.StutterDegradation,
    }, language);

    public static string Status(SystemStatus s) => Status(s, Current);

    public static string Status(SystemStatus s, Language language) => T(s switch
    {
        SystemStatus.Normal => TextKeys.StatusNormal,
        SystemStatus.PotentialIssue => TextKeys.StatusPotentialIssue,
        SystemStatus.PerformanceInstability => TextKeys.StatusPerformanceInstability,
        _ => TextKeys.StatusInsufficientData,
    }, language);

    private static readonly Dictionary<string, string> Fa = new()
    {
        [TextKeys.StatusNormal] = "عادی",
        [TextKeys.StatusPotentialIssue] = "مشکل احتمالی شناسایی شد",
        [TextKeys.StatusPerformanceInstability] = "ناپایداری عملکرد",
        [TextKeys.StatusInsufficientData] = "دادهٔ تشخیصی ناکافی",

        [TextKeys.ConfConfirmed] = "مشاهدهٔ تأییدشده",
        [TextKeys.ConfHigh] = "تشخیص با اطمینان بالا",
        [TextKeys.ConfModerate] = "فرضیه با اطمینان متوسط",
        [TextKeys.ConfLow] = "احتمال با اطمینان پایین",
        [TextKeys.ConfInsufficient] = "شواهد ناکافی",

        [TextKeys.SevInfo] = "اطلاعاتی",
        [TextKeys.SevLow] = "کم",
        [TextKeys.SevMedium] = "متوسط",
        [TextKeys.SevHigh] = "زیاد",
        [TextKeys.SevCritical] = "بحرانی",

        [TextKeys.CatFramePacing] = "آهنگ فریم",
        [TextKeys.CatCpu] = "پردازنده (CPU)",
        [TextKeys.CatGpu] = "کارت گرافیک (GPU)",
        [TextKeys.CatMemory] = "حافظه (RAM)",
        [TextKeys.CatStorage] = "ذخیره‌سازی",
        [TextKeys.CatThermal] = "حرارت",
        [TextKeys.CatNetwork] = "شبکه",
        [TextKeys.CatDataQuality] = "کیفیت داده",

        [TextKeys.StutterIsolated] = "پرش منفرد",
        [TextKeys.StutterRepeated] = "پرش‌های متوالی",
        [TextKeys.StutterFreeze] = "فریز طولانی",
        [TextKeys.StutterPacing] = "ناپایداری آهنگ فریم",
        [TextKeys.StutterDegradation] = "افت پایدار عملکرد",

        [TextKeys.FindingStutterTitle] = "رخدادهای لگ (Stutter) شناسایی شد",
        [TextKeys.FindingStutterDesc] = "{count} رخداد لگ در {duration} ثانیه ثبت شد (فرکانس {freq} در دقیقه). بیشترین فریم‌تایم {peak} میلی‌ثانیه در برابر خط پایهٔ {baseline} میلی‌ثانیه بود.",
        [TextKeys.FindingStutterCause] = "این یک مشاهدهٔ تأییدشده است: فریم‌های کند در داده‌های اندازه‌گیری‌شده وجود دارند. علت آن باید با شواهد سخت‌افزاری و سیستمی تعیین شود.",
        [TextKeys.FindingStutterAction] = "رخدادهای لگ را در تایم‌لاین انتخاب کنید و هم‌زمانی آن‌ها با CPU، GPU، دما و حافظه را بررسی کنید.",
        [TextKeys.FindingStutterNext] = "یک تست کوتاه ۳۰ ثانیه‌ای با همان تنظیمات گرافیکی تکرار کنید تا تکرارپذیری مشخص شود.",
        [TextKeys.FindingStutterVerify] = "اگر رخدادها در تست دوم نیز در زمان‌های مشابه تکرار شدند، مشکل پایدار است؛ اگر تکرار نشد، ممکن است ناشی از عوامل گذرا باشد.",

        [TextKeys.FindingPacingTitle] = "ناپایداری در آهنگ فریم (Frame Pacing)",
        [TextKeys.FindingPacingDesc] = "P99 فریم‌تایم {p99} میلی‌ثانیه در برابر میانهٔ {median} میلی‌ثانیه است؛ سازگاری آهنگ {pacing}٪.",
        [TextKeys.FindingPacingCause] = "توزیع فریم‌تایم دنبالهٔ بلندی دارد؛ این می‌تواند ناشی از محدودیت CPU، GPU، حافظه یا وقفه‌های سیستمی باشد.",

        [TextKeys.FindingCpuTitle] = "محدودیت احتمالی سمت CPU",
        [TextKeys.FindingCpuDesc] = "میانگین مصرف CPU {cpu_avg}٪ (بیشترین هسته {cpu_core}٪) در حالی که میانگین مصرف GPU {gpu_avg}٪ بود.",
        [TextKeys.FindingCpuCause] = "احتمالاً CPU یا یک هستهٔ خاص گلوگاه است؛ GPU به‌طور کامل اشباع نشده است.",
        [TextKeys.FindingCpuAction] = "برنامه‌های پس‌زمینهٔ مصرف‌کنندهٔ CPU را بررسی کنید و مصرف CPU پردازش بازی را با هسته‌های فیزیکی مقایسه کنید.",
        [TextKeys.FindingCpuNext] = "با محدود کردن FPS یا کاهش تنظیمات CPU-محور (مثلاً تعداد اشیاء یا فیزیک) تست را تکرار کنید.",
        [TextKeys.FindingCpuVerify] = "اگر با کاهش بار CPU، 1% Low بهبود یافت، فرضیهٔ محدودیت CPU تقویت می‌شود.",

        [TextKeys.FindingCpuThermalTitle] = "نشانه‌های احتمالی کاهش فرکانس حرارتی یا مدیریت توان CPU",
        [TextKeys.FindingCpuThermalDesc] = "در زمان رخدادهای لگ، فرکانس CPU حدود {drop}٪ نسبت به خط پایه کاهش یافت و دمای CPU به {temp}°C رسید.",
        [TextKeys.FindingCpuThermalCause] = "کاهش هم‌زمان فرکانس و افزایش دمای CPU می‌تواند نشانهٔ محدودیت حرارتی یا مدیریت توان باشد؛ برای تفکیک این دو به شاخص‌های PROCHOT و محدودیت توان نیاز است.",
        [TextKeys.FindingCpuThermalNext] = "دمای CPU و فرکانس را در یک تست طولانی‌تر (۵ تا ۱۰ دقیقه) زیر بار پایدار ثبت کنید.",
        [TextKeys.FindingCpuThermalVerify] = "اگر فرکانس با رسیدن دما به آستانهٔ مشخصی کاهش یابد و با خنک‌تر شدن محیط بهبود یابد، فرضیهٔ حرارتی تقویت می‌شود.",

        [TextKeys.FindingGpuTitle] = "محدودیت GPU (اشباع کارت گرافیک)",
        [TextKeys.FindingGpuDesc] = "میانگین مصرف GPU {gpu_avg}٪ و زمان مشغول بودن GPU {gpu_busy} میلی‌ثانیه از {frame} میلی‌ثانیهٔ فریم بود.",
        [TextKeys.FindingGpuCause] = "این وضعیت معمولاً طبیعی است: GPU تقریباً به‌طور کامل مشغول رندر است. کاهش تنظیمات گرافیکی یا فعال‌سازی DLSS/FSR می‌تواند FPS را افزایش دهد.",

        [TextKeys.FindingGpuThermalTitle] = "نشانه‌های احتمالی محدودیت حرارتی یا توان GPU",
        [TextKeys.FindingGpuThermalDesc] = "فرکانس هستهٔ GPU در زمان رخدادها حدود {drop}٪ کاهش یافت و دما به {temp}°C رسید.",
        [TextKeys.FindingGpuThermalCause] = "کاهش فرکانس هم‌زمان با دمای بالا می‌تواند نشانهٔ محدودیت حرارتی یا توان باشد؛ برای تأیید به شاخص‌های Power Limit و Clock Throttle نیاز است.",

        [TextKeys.FindingMemoryTitle] = "فشار حافظه (RAM)",
        [TextKeys.FindingMemoryDesc] = "کمترین حافظهٔ آزاد {avail} مگابایت و بیشترین مصرف RAM {used}٪ بود.",
        [TextKeys.FindingMemoryCause] = "کمبود حافظهٔ فیزیکی می‌تواند باعث صفحه‌بندی (Paging) و لگ شود.",
        [TextKeys.FindingMemoryNext] = "برنامه‌های پس‌زمینهٔ سنگین را ببندید و تست را تکرار کنید.",
        [TextKeys.FindingMemoryVerify] = "اگر با آزاد شدن حافظه، رخدادهای لگ کاهش یافت، فرضیهٔ فشار حافظه تقویت می‌شود.",

        [TextKeys.FindingStorageTitle] = "فعالیت بالای دیسک هم‌زمان با لگ",
        [TextKeys.FindingStorageDesc] = "در زمان رخدادها، فعالیت دیسک به {disk}٪ رسید.",
        [TextKeys.FindingStorageCause] = "بار I/O دیسک می‌تواند باعث تأخیر در بارگذاری بافت‌ها و دارایی‌ها و در نتیجه لگ شود.",

        [TextKeys.FindingNetworkTitle] = "ناپایداری شبکه (قطعی یا تأخیر)",
        [TextKeys.FindingNetworkDesc] = "به {endpoint}: {loss}٪ قطعی بسته، میانگین RTT {avg} میلی‌ثانیه و جیتر {jitter} میلی‌ثانیه.",
        [TextKeys.FindingNetworkCause] = "این یافته فقط دربارهٔ مسیر ICMP است و به‌تنهایی ثابت نمی‌کند که افت FPS ناشی از شبکه است.",

        [TextKeys.FindingShortCaptureTitle] = "مدت ضبط برای تشخیص کافی نیست",
        [TextKeys.FindingShortCaptureDesc] = "تنها {frames} فریم در {duration} ثانیه ثبت شد. برای تحلیل پایدار حداقل ۱۰ ثانیه و ۳۰۰ فریم توصیه می‌شود.",

        [TextKeys.FindingNoAnomalyTitle] = "هیچ ناهنجاری عملکردی شناسایی نشد",
        [TextKeys.FindingNoAnomalyDesc] = "در {duration} ثانیه، میانگین {fps} FPS و 1% Low {low} FPS ثبت شد و رخداد لگی مشاهده نشد.",

        [TextKeys.FindingHighTempTitle] = "دمای بالای سخت‌افزار مشاهده شد",
        [TextKeys.FindingHighTempDesc] = "دمای CPU به {cpu_temp}°C و دمای GPU به {gpu_temp}°C رسید، اما شواهد کافی برای اثبات کاهش فرکانس حرارتی وجود ندارد.",
        [TextKeys.FindingHighTempCause] = "دمای بالا به‌تنهایی ثابت نمی‌کند که throttling رخ داده است؛ باید کاهش فرکانس یا افت عملکرد هم‌زمان مشاهده شود.",

        [TextKeys.FindingProcessCpuTitle] = "مصرف بالای CPU توسط پردازش تحت ضبط",
        [TextKeys.FindingProcessCpuDesc] = "پردازش تحت ضبط به‌طور میانگین {proc_cpu}٪ از CPU را مصرف کرد.",

        [TextKeys.EvFpsAvg] = "میانگین FPS: {value}",
        [TextKeys.EvFpsLow] = "1% Low: {value} FPS",
        [TextKeys.EvP95] = "P95 فریم‌تایم: {value} میلی‌ثانیه",
        [TextKeys.EvP99] = "P99 فریم‌تایم: {value} میلی‌ثانیه",
        [TextKeys.EvMedian] = "میانهٔ فریم‌تایم: {value} میلی‌ثانیه",
        [TextKeys.EvStutterCount] = "تعداد رخدادهای لگ: {value} (فرکانس {freq} در دقیقه)",
        [TextKeys.EvStutterPeak] = "بیشترین فریم‌تایم رخداد: {value} میلی‌ثانیه ({ratio}× خط پایه)",
        [TextKeys.EvCpuAvg] = "میانگین مصرف CPU: {value}٪",
        [TextKeys.EvCpuCoreMax] = "بیشترین مصرف یک هسته: {value}٪",
        [TextKeys.EvGpuAvg] = "میانگین مصرف GPU: {value}٪",
        [TextKeys.EvGpuBusy] = "زمان مشغول بودن GPU: {value} میلی‌ثانیه",
        [TextKeys.EvCpuTemp] = "بیشترین دمای CPU: {value}°C",
        [TextKeys.EvGpuTemp] = "بیشترین دمای GPU: {value}°C",
        [TextKeys.EvCpuFreqDrop] = "کاهش فرکانس CPU در رخدادها: {value}٪",
        [TextKeys.EvGpuClockDrop] = "کاهش فرکانس GPU در رخدادها: {value}٪",
        [TextKeys.EvRamUsed] = "بیشترین مصرف RAM: {value}٪",
        [TextKeys.EvRamAvail] = "کمترین حافظهٔ آزاد: {value} مگابایت",
        [TextKeys.EvCommit] = "بیشترین مصرف Commit: {value}٪",
        [TextKeys.EvDiskActive] = "بیشترین فعالیت دیسک: {value}٪",
        [TextKeys.EvNetLoss] = "قطعی بسته: {value}٪",
        [TextKeys.EvNetJitter] = "جیتر: {value} میلی‌ثانیه",
        [TextKeys.EvNetRtt] = "میانگین RTT: {value} میلی‌ثانیه",
        [TextKeys.EvPacing] = "سازگاری آهنگ فریم: {value}٪",
        [TextKeys.EvSlowFrames] = "فریم‌های کند: {value} ({percent}٪)",
        [TextKeys.EvFrameCount] = "تعداد فریم‌های اندازه‌گیری‌شده: {value}",
        [TextKeys.EvDuration] = "مدت ضبط: {value} ثانیه",
        [TextKeys.EvEventTime] = "زمان رخداد: {value} ثانیه",
        [TextKeys.EvEventCpu] = "مصرف CPU در زمان رخداد: {value}٪",
        [TextKeys.EvEventGpu] = "مصرف GPU در زمان رخداد: {value}٪",
        [TextKeys.EvEventCpuTemp] = "دمای CPU در زمان رخداد: {value}°C",
        [TextKeys.EvEventGpuTemp] = "دمای GPU در زمان رخداد: {value}°C",
        [TextKeys.EvEventRam] = "مصرف RAM در زمان رخداد: {value}٪",
        [TextKeys.EvProcessCpu] = "میانگین مصرف CPU پردازش: {value}٪",
        [TextKeys.EvGpuMem] = "حافظهٔ GPU: {used} از {total} مگابایت",
        [TextKeys.EvContraGpuHigh] = "مصرف GPU بالا بود ({value}٪)؛ بنابراین محدودیت صرفاً سمت CPU قطعی نیست.",
        [TextKeys.EvContraTempNormal] = "دمای CPU در محدودهٔ عادی بود ({value}°C)؛ شواهد کافی برای throttling حرارتی وجود ندارد.",
        [TextKeys.EvContraNoClockDrop] = "کاهش معنادار فرکانس در زمان رخدادها مشاهده نشد.",
        [TextKeys.EvContraRamOk] = "حافظهٔ آزاد کافی بود ({value} مگابایت).",
        [TextKeys.EvContraDiskLow] = "فعالیت دیسک پایین بود ({value}٪).",

        [TextKeys.MissCpuTemp] = "دمای CPU در دسترس نبود (برای برخی سنسورها دسترسی Administrator لازم است).",
        [TextKeys.MissGpuTemp] = "دمای GPU در دسترس نبود.",
        [TextKeys.MissGpuBusy] = "زمان مشغول بودن GPU (GPUBusy) در داده‌های PresentMon موجود نبود.",
        [TextKeys.MissCpuPower] = "توان مصرفی CPU اندازه‌گیری نشد.",
        [TextKeys.MissProchot] = "شاخص‌های محدودیت حرارتی یا توان (PROCHOT، Power Limit) در دسترس نبودند.",
        [TextKeys.MissPageFaults] = "نرخ خطای صفحه (Page Faults / Hard Faults) اندازه‌گیری نشد.",
        [TextKeys.MissPerProcessIo] = "فعالیت دیسک به‌ازای هر پردازش اندازه‌گیری نشد.",
        [TextKeys.MissNetwork] = "تشخیص شبکه انجام نشد؛ وضعیت شبکهٔ بازی نامشخص است.",
        [TextKeys.MissGameServerLatency] = "تأخیر سرور بازی اندازه‌گیری نشد؛ RTT مربوط به ICMP است، نه سرور بازی.",
        [TextKeys.MissGpuClock] = "فرکانس GPU در دسترس نبود.",
        [TextKeys.MissCpuClock] = "فرکانس CPU در دسترس نبود.",
        [TextKeys.MissRam] = "اطلاعات حافظه در دسترس نبود.",

        [TextKeys.LimSynthetic] = "این جلسه از دادهٔ مصنوعی (حالت نمایشی) ساخته شده و اندازه‌گیری واقعی سخت‌افزار نیست.",
        [TextKeys.LimNoAdmin] = "برنامه با دسترسی Administrator اجرا نشد؛ برخی سنسورها ممکن است در دسترس نباشند.",
        [TextKeys.LimIcmp] = "RTT شبکه از ICMP به دست آمده و معادل تأخیر سرور بازی نیست.",
        [TextKeys.LimNoNetwork] = "ماژول شبکه اجرا نشد.",
        [TextKeys.LimPresentMon] = "داده‌های فریم از PresentMon گرفته شده‌اند؛ PresentMon رفتار بازی را تغییر نمی‌دهد و به آن تزریق نمی‌کند.",
        [TextKeys.LimShortCapture] = "مدت ضبط کوتاه بود؛ نتایج ممکن است نمایندهٔ عملکرد پایدار نباشد.",
        [TextKeys.LimSyntheticNeverReal] = "دادهٔ مصنوعی هرگز به‌عنوان اندازه‌گیری واقعی سخت‌افزار ارائه نمی‌شود.",

        [TextKeys.RecBackgroundTitle] = "برنامه‌های پس‌زمینهٔ مصرف‌کنندهٔ CPU یا دیسک را بررسی کنید",
        [TextKeys.RecBackgroundWhy] = "مصرف CPU یا دیسک بالا در زمان رخدادها می‌تواند سهم قابل‌توجهی در لگ داشته باشد.",
        [TextKeys.RecBackgroundCheck] = "در Task Manager ستون‌های CPU و Disk را مرتب کنید و برنامه‌های غیرضروری را موقتاً ببندید.",
        [TextKeys.RecBackgroundConfirm] = "اگر پس از بستن آن‌ها فرکانس رخدادهای لگ کاهش یافت، این توصیه مؤثر بوده است.",

        [TextKeys.RecThermalTitle] = "وضعیت خنک‌کننده و دمای سیستم را بررسی کنید",
        [TextKeys.RecThermalWhy] = "کاهش فرکانس هم‌زمان با دمای بالا می‌تواند نشانهٔ محدودیت حرارتی باشد.",
        [TextKeys.RecThermalCheck] = "فن‌ها، گردوغبار، تهویهٔ کیس و پروفایل توان ویندوز را بررسی کنید.",
        [TextKeys.RecThermalConfirm] = "اگر با بهبود خنک‌سازی، فرکانس در بار پایدار بماند و 1% Low بهتر شود، فرضیه تأیید می‌شود.",

        [TextKeys.RecBaselineTitle] = "یک تست پایه (Baseline) ثبت و مقایسه کنید",
        [TextKeys.RecBaselineWhy] = "مقایسهٔ قبل و بعد با شرایط یکسان، تشخیص اثر تغییرات را ممکن می‌کند.",
        [TextKeys.RecBaselineCheck] = "یک جلسهٔ ۶۰ ثانیه‌ای با تنظیمات ثابت ثبت کنید و پس از هر تغییر، تست را تکرار کنید.",
        [TextKeys.RecBaselineConfirm] = "اگر تفاوت معنی‌دار (بیش از ۵٪ در FPS یا 1% Low) دیده شد، تغییر مؤثر بوده است.",

        [TextKeys.RecGraphicsTitle] = "تنظیمات گرافیکی و محدودیت FPS را بررسی کنید",
        [TextKeys.RecGraphicsWhy] = "GPU تقریباً اشباع است؛ کاهش بار گرافیکی یا فعال‌سازی DLSS/FSR می‌تواند FPS را افزایش دهد.",
        [TextKeys.RecGraphicsCheck] = "کیفیت سایه، بافت و نورپردازی را کاهش دهید یا FPS را محدود کنید.",
        [TextKeys.RecGraphicsConfirm] = "اگر FPS افزایش یافت و 1% Low بدتر نشد، GPU گلوگاه بوده است.",

        [TextKeys.RecMemoryTitle] = "حافظهٔ آزاد سیستم را بررسی کنید",
        [TextKeys.RecMemoryWhy] = "کمبود RAM می‌تواند باعث صفحه‌بندی و لگ شود.",
        [TextKeys.RecMemoryCheck] = "مصرف حافظهٔ برنامه‌ها را ببینید و برنامه‌های سنگین را ببندید.",
        [TextKeys.RecMemoryConfirm] = "اگر با آزاد شدن حافظه، لگ‌ها کاهش یافت، فشار حافظه عامل بوده است.",

        [TextKeys.RecStorageTitle] = "فعالیت دیسک را بررسی کنید",
        [TextKeys.RecStorageWhy] = "فعالیت بالای دیسک هم‌زمان با لگ می‌تواند نشانهٔ بار I/O باشد.",
        [TextKeys.RecStorageCheck] = "بررسی کنید کدام برنامه‌ها در حال خواندن یا نوشتن دیسک هستند (مثلاً آپدیت‌ها یا آنتی‌ویروس).",
        [TextKeys.RecStorageConfirm] = "اگر با کاهش فعالیت دیسک، لگ‌ها کم شد، عامل I/O تأیید می‌شود.",

        [TextKeys.RecNetworkTitle] = "وضعیت شبکه را جدا از عملکرد رندر بررسی کنید",
        [TextKeys.RecNetworkWhy] = "قطعی یا جیتر شبکه می‌تواند تجربهٔ آنلاین را مختل کند، اما نباید بدون شواهد علت افت FPS دانسته شود.",
        [TextKeys.RecNetworkCheck] = "اتصال خود (کابل یا وای‌فای) و سرور بازی را بررسی کنید و تست شبکه را تکرار کنید.",
        [TextKeys.RecNetworkConfirm] = "اگر قطعی یا جیتر در تست‌های بعدی هم دیده شد، مسیر شبکه ناپایدار است.",

        [TextKeys.RecDriverTitle] = "نسخهٔ درایور گرافیک و ویندوز را بررسی کنید",
        [TextKeys.RecDriverWhy] = "درایور قدیمی یا مشکل‌دار می‌تواند باعث لگ و ناپایداری آهنگ فریم شود.",
        [TextKeys.RecDriverCheck] = "نسخهٔ درایور GPU را با آخرین نسخهٔ پایدار سازنده مقایسه کنید.",
        [TextKeys.RecDriverConfirm] = "اگر پس از به‌روزرسانی، رخدادهای لگ کاهش یافت، عامل درایور تأیید می‌شود.",

        [TextKeys.RecCaptureLongerTitle] = "تست طولانی‌تری ثبت کنید",
        [TextKeys.RecCaptureLongerWhy] = "داده‌های فعلی برای نتیجه‌گیری پایدار کافی نیستند.",
        [TextKeys.RecCaptureLongerCheck] = "یک جلسهٔ حداقل ۳۰ ثانیه‌ای (ترجیحاً ۶۰ ثانیه) با همان بازی ثبت کنید.",
        [TextKeys.RecCaptureLongerConfirm] = "اگر الگوی مشابهی در تست طولانی‌تر دیده شد، تشخیص قابل اعتمادتر است.",

        [TextKeys.RecVerifyTitle] = "فرضیه را با تست کنترل‌شده تأیید یا رد کنید",
        [TextKeys.RecVerifyWhy] = "تشخیص‌های FRAME TRACE فرضیه‌های مبتنی بر شواهد هستند، نه حکم قطعی.",
        [TextKeys.RecVerifyCheck] = "فقط یک متغیر را تغییر دهید و همان تست را تکرار کنید.",
        [TextKeys.RecVerifyConfirm] = "اگر نتیجه با پیش‌بینی فرضیه هم‌خوان بود، تأیید می‌شود؛ در غیر این صورت فرضیه رد می‌شود.",

        [TextKeys.SummaryNormal] = "در این جلسه شواهدی از ناهنجاری عملکردی دیده نشد: میانگین {fps} FPS، 1% Low {low} FPS و {stutters} رخداد لگ.",
        [TextKeys.SummaryPotentialIssue] = "{count} یافتهٔ نیازمند بررسی شناسایی شد؛ جزئیات و شواهد هر یافته در ادامه آمده است.",
        [TextKeys.SummaryPerformanceInstability] = "ناپایداری عملکرد مشاهده شد: {stutters} رخداد لگ ({freq} در دقیقه) و سازگاری آهنگ فریم {pacing}٪.",
        [TextKeys.SummaryInsufficientData] = "داده‌های کافی برای تشخیص وجود ندارد: {frames} فریم در {duration} ثانیه.",

        [TextKeys.VerdictImproved] = "بهبود عملکرد",
        [TextKeys.VerdictRegressed] = "افت عملکرد",
        [TextKeys.VerdictNoChange] = "بدون تغییر معنادار",
        [TextKeys.VerdictNotComparable] = "قابل مقایسه نیست",
        [TextKeys.WarnDifferentGame] = "بازی یا پردازش تحت ضبط متفاوت است.",
        [TextKeys.WarnDifferentResolution] = "رزولوشن نمایش متفاوت است.",
        [TextKeys.WarnShortDuration] = "مدت یکی از جلسات کمتر از ۱۵ ثانیه است.",
        [TextKeys.WarnDurationMismatch] = "مدت دو جلسه بیش از دو برابر متفاوت است.",
        [TextKeys.WarnDifferentMode] = "یکی از جلسات دادهٔ مصنوعی است و با اندازه‌گیری واقعی قابل مقایسه نیست.",
        [TextKeys.WarnDifferentRefresh] = "نرخ تازه‌سازی نمایشگر متفاوت است.",

        [TextKeys.AiReasonDisabled] = "لایهٔ AI غیرفعال است؛ توضیح محلی تولید شد.",
        [TextKeys.AiReasonNoConsent] = "رضایت برای ارسال داده به سرویس AI ثبت نشده است؛ توضیح محلی تولید شد.",
        [TextKeys.AiReasonNoKey] = "کلید API ثبت نشده است؛ توضیح محلی تولید شد.",
        [TextKeys.AiReasonError] = "درخواست به سرویس AI ناموفق بود؛ توضیح محلی جایگزین شد.",
        [TextKeys.AiReasonOk] = "توضیح با سرویس AI راه دور تولید شد.",

        [TextKeys.ReportTitle] = "گزارش تشخیص عملکرد FRAME TRACE",
        [TextKeys.ReportGenerated] = "تاریخ تولید",
        [TextKeys.ReportSession] = "جلسه",
        [TextKeys.ReportGame] = "بازی / پردازش",
        [TextKeys.ReportDuration] = "مدت",
        [TextKeys.ReportMode] = "حالت ضبط",
        [TextKeys.ReportModePresentMon] = "PresentMon (اندازه‌گیری واقعی)",
        [TextKeys.ReportModeSynthetic] = "دادهٔ مصنوعی (نمایشی)",
        [TextKeys.ReportHardware] = "مشخصات سیستم",
        [TextKeys.ReportTestConditions] = "شرایط تست",
        [TextKeys.ReportKeyStats] = "آمار کلیدی عملکرد",
        [TextKeys.ReportCharts] = "نمودارها",
        [TextKeys.ReportFindings] = "یافته‌های تشخیصی",
        [TextKeys.ReportRecommendations] = "توصیه‌ها",
        [TextKeys.ReportLimitations] = "محدودیت‌ها",
        [TextKeys.ReportNotes] = "یادداشت‌ها",
        [TextKeys.ReportNoFindings] = "یافته‌ای ثبت نشده است.",
        [TextKeys.ReportConfidence] = "سطح اطمینان",
        [TextKeys.ReportSeverity] = "شدت",
        [TextKeys.ReportEvidence] = "شواهد پشتیبان",
        [TextKeys.ReportContradicting] = "شواهد مخالف",
        [TextKeys.ReportMissing] = "اندازه‌گیری‌های غایب",
        [TextKeys.ReportCause] = "علت مشکوک",
        [TextKeys.ReportAction] = "اقدام پیشنهادی",
        [TextKeys.ReportNextTest] = "تست بعدی",
        [TextKeys.ReportVerification] = "روش تأیید",
        [TextKeys.ReportWhy] = "چرا؟",
        [TextKeys.ReportCheck] = "چه چیزی را بررسی کنید؟",
        [TextKeys.ReportConfirm] = "چه نتیجه‌ای فرضیه را تأیید یا رد می‌کند؟",
        [TextKeys.ReportFrameChart] = "فریم‌تایم (میلی‌ثانیه) در زمان",
        [TextKeys.ReportCpuChart] = "مصرف CPU (٪)",
        [TextKeys.ReportGpuChart] = "مصرف GPU (٪)",
        [TextKeys.ReportTempChart] = "دما (°C)",
        [TextKeys.ReportRamChart] = "مصرف RAM (٪)",
        [TextKeys.ReportStutterTimeline] = "رخدادهای لگ",
        [TextKeys.ReportSyntheticNotice] = "این گزارش از دادهٔ مصنوعی ساخته شده و اندازه‌گیری واقعی سخت‌افزار نیست.",
        [TextKeys.ReportFooter] = "تولیدشده توسط FRAME TRACE 1.0.0 — ابزار تشخیصی؛ هیچ تغییری در سیستم اعمال نمی‌شود.",
        [TextKeys.ReportSummary] = "خلاصه",
        [TextKeys.ReportStatus] = "وضعیت",
        [TextKeys.ReportNoData] = "داده‌ای موجود نیست",

        [TextKeys.ExplainTitle] = "توضیح محلی تشخیص (بدون ارسال داده)",
        [TextKeys.ExplainKeyNumbers] = "اعداد کلیدی",
        [TextKeys.ExplainFindings] = "یافته‌ها",
        [TextKeys.ExplainRecs] = "توصیه‌ها",
        [TextKeys.ExplainLimits] = "محدودیت‌ها",
        [TextKeys.ExplainFooter] = "این متن به‌صورت محلی و قطعی از روی گزارش تشخیصی تولید شده است و هیچ داده‌ای ارسال نشده است.",
        [TextKeys.ExplainNoFindings] = "یافته‌ای وجود ندارد.",
        [TextKeys.ExplainEvidence] = "شواهد پشتیبان",
        [TextKeys.ExplainContradicting] = "شواهد مخالف",
        [TextKeys.ExplainMissing] = "اندازه‌گیری‌های غایب",
        [TextKeys.ExplainNextTest] = "تست بعدی",
        [TextKeys.ExplainVerification] = "روش تأیید",
        [TextKeys.ExplainWhy] = "چرا؟",
        [TextKeys.ExplainCheck] = "چه چیزی را بررسی کنید؟",
        [TextKeys.ExplainConfirm] = "چه نتیجه‌ای فرضیه را تأیید یا رد می‌کند؟",
        [TextKeys.ExplainSynthetic] = "توجه: این جلسه از دادهٔ مصنوعی (حالت نمایشی) ساخته شده و اندازه‌گیری واقعی سخت‌افزار نیست.",
    };

    private static readonly Dictionary<string, string> En = new()
    {
        [TextKeys.StatusNormal] = "Normal",
        [TextKeys.StatusPotentialIssue] = "Potential issue detected",
        [TextKeys.StatusPerformanceInstability] = "Performance instability",
        [TextKeys.StatusInsufficientData] = "Insufficient diagnostic data",

        [TextKeys.ConfConfirmed] = "Confirmed observation",
        [TextKeys.ConfHigh] = "High-confidence diagnosis",
        [TextKeys.ConfModerate] = "Moderate-confidence hypothesis",
        [TextKeys.ConfLow] = "Low-confidence possibility",
        [TextKeys.ConfInsufficient] = "Insufficient evidence",

        [TextKeys.SevInfo] = "Info",
        [TextKeys.SevLow] = "Low",
        [TextKeys.SevMedium] = "Medium",
        [TextKeys.SevHigh] = "High",
        [TextKeys.SevCritical] = "Critical",

        [TextKeys.CatFramePacing] = "Frame pacing",
        [TextKeys.CatCpu] = "CPU",
        [TextKeys.CatGpu] = "GPU",
        [TextKeys.CatMemory] = "Memory (RAM)",
        [TextKeys.CatStorage] = "Storage",
        [TextKeys.CatThermal] = "Thermal",
        [TextKeys.CatNetwork] = "Network",
        [TextKeys.CatDataQuality] = "Data quality",

        [TextKeys.StutterIsolated] = "Isolated spike",
        [TextKeys.StutterRepeated] = "Repeated spikes",
        [TextKeys.StutterFreeze] = "Long freeze",
        [TextKeys.StutterPacing] = "Pacing instability",
        [TextKeys.StutterDegradation] = "Sustained degradation",

        [TextKeys.FindingStutterTitle] = "Stutter events detected",
        [TextKeys.FindingStutterDesc] = "{count} stutter events were recorded in {duration} seconds (frequency {freq}/min). The peak frame time was {peak} ms against a {baseline} ms baseline.",
        [TextKeys.FindingStutterCause] = "This is a confirmed observation: slow frames exist in the measured data. The cause must be established from hardware and system evidence.",
        [TextKeys.FindingStutterAction] = "Select stutter events in the timeline and inspect what CPU, GPU, temperature and memory were doing at the same time.",
        [TextKeys.FindingStutterNext] = "Repeat a short 30-second test with the same graphics settings to check reproducibility.",
        [TextKeys.FindingStutterVerify] = "If the events repeat at similar times in the second test, the problem is stable; if not, it may be caused by transient factors.",

        [TextKeys.FindingPacingTitle] = "Unstable frame pacing",
        [TextKeys.FindingPacingDesc] = "P99 frame time is {p99} ms against a {median} ms median; pacing consistency is {pacing}%.",
        [TextKeys.FindingPacingCause] = "The frame-time distribution has a long tail; this can come from CPU, GPU, memory limits or system interrupts.",

        [TextKeys.FindingCpuTitle] = "Possible CPU-side limitation",
        [TextKeys.FindingCpuDesc] = "Average CPU usage was {cpu_avg}% (busiest core {cpu_core}%) while average GPU usage was {gpu_avg}%.",
        [TextKeys.FindingCpuCause] = "The CPU or a specific core is likely the bottleneck; the GPU is not fully saturated.",
        [TextKeys.FindingCpuAction] = "Review background CPU consumers and compare the game's CPU usage with the number of physical cores.",
        [TextKeys.FindingCpuNext] = "Repeat the test with an FPS cap or with CPU-heavy settings reduced (e.g. object count or physics).",
        [TextKeys.FindingCpuVerify] = "If 1% low improves when CPU load is reduced, the CPU-limitation hypothesis is strengthened.",

        [TextKeys.FindingCpuThermalTitle] = "Possible CPU thermal or power-management throttling indicators",
        [TextKeys.FindingCpuThermalDesc] = "During stutter events the CPU frequency dropped by about {drop}% from baseline and CPU temperature reached {temp}°C.",
        [TextKeys.FindingCpuThermalCause] = "A simultaneous frequency drop and high CPU temperature can indicate thermal or power limits; distinguishing them requires PROCHOT and power-limit indicators.",
        [TextKeys.FindingCpuThermalNext] = "Record CPU temperature and frequency during a longer (5–10 minute) sustained-load test.",
        [TextKeys.FindingCpuThermalVerify] = "If frequency drops when temperature reaches a consistent threshold and recovers when the system is cooler, the thermal hypothesis is strengthened.",

        [TextKeys.FindingGpuTitle] = "GPU-bound (graphics card saturated)",
        [TextKeys.FindingGpuDesc] = "Average GPU usage was {gpu_avg}% and GPU busy time was {gpu_busy} ms of a {frame} ms frame.",
        [TextKeys.FindingGpuCause] = "This is usually normal: the GPU is almost fully busy rendering. Lowering graphics settings or enabling DLSS/FSR can raise FPS.",

        [TextKeys.FindingGpuThermalTitle] = "Possible GPU thermal or power limitation indicators",
        [TextKeys.FindingGpuThermalDesc] = "During events the GPU core clock dropped by about {drop}% and temperature reached {temp}°C.",
        [TextKeys.FindingGpuThermalCause] = "A clock drop together with high temperature can indicate thermal or power limits; confirming it requires Power Limit and Clock Throttle indicators.",

        [TextKeys.FindingMemoryTitle] = "Memory pressure (RAM)",
        [TextKeys.FindingMemoryDesc] = "Minimum available memory was {avail} MB and peak RAM usage was {used}%.",
        [TextKeys.FindingMemoryCause] = "Insufficient physical memory can cause paging and stutter.",
        [TextKeys.FindingMemoryNext] = "Close heavy background applications and repeat the test.",
        [TextKeys.FindingMemoryVerify] = "If stutter events decrease after memory is freed, the memory-pressure hypothesis is strengthened.",

        [TextKeys.FindingStorageTitle] = "High disk activity coinciding with stutters",
        [TextKeys.FindingStorageDesc] = "During events, disk activity reached {disk}%.",
        [TextKeys.FindingStorageCause] = "Disk I/O load can delay texture and asset streaming and cause stutter.",

        [TextKeys.FindingNetworkTitle] = "Network instability (loss or latency)",
        [TextKeys.FindingNetworkDesc] = "To {endpoint}: {loss}% packet loss, average RTT {avg} ms and jitter {jitter} ms.",
        [TextKeys.FindingNetworkCause] = "This finding is about the ICMP path only and does not by itself prove that FPS drops are caused by the network.",

        [TextKeys.FindingShortCaptureTitle] = "Capture too short for reliable diagnosis",
        [TextKeys.FindingShortCaptureDesc] = "Only {frames} frames were recorded in {duration} seconds. At least 10 seconds and 300 frames are recommended for stable analysis.",

        [TextKeys.FindingNoAnomalyTitle] = "No performance anomalies detected",
        [TextKeys.FindingNoAnomalyDesc] = "Over {duration} seconds, average FPS was {fps} and 1% low was {low} FPS with no stutter events observed.",

        [TextKeys.FindingHighTempTitle] = "High hardware temperature observed",
        [TextKeys.FindingHighTempDesc] = "CPU temperature reached {cpu_temp}°C and GPU temperature reached {gpu_temp}°C, but there is not enough evidence to prove thermal throttling.",
        [TextKeys.FindingHighTempCause] = "High temperature alone does not prove throttling; a simultaneous frequency drop or performance loss must be observed.",

        [TextKeys.FindingProcessCpuTitle] = "High CPU usage by the captured process",
        [TextKeys.FindingProcessCpuDesc] = "The captured process used on average {proc_cpu}% of the CPU.",

        [TextKeys.EvFpsAvg] = "Average FPS: {value}",
        [TextKeys.EvFpsLow] = "1% low: {value} FPS",
        [TextKeys.EvP95] = "P95 frame time: {value} ms",
        [TextKeys.EvP99] = "P99 frame time: {value} ms",
        [TextKeys.EvMedian] = "Median frame time: {value} ms",
        [TextKeys.EvStutterCount] = "Stutter events: {value} (frequency {freq}/min)",
        [TextKeys.EvStutterPeak] = "Peak event frame time: {value} ms ({ratio}× baseline)",
        [TextKeys.EvCpuAvg] = "Average CPU usage: {value}%",
        [TextKeys.EvCpuCoreMax] = "Busiest core usage: {value}%",
        [TextKeys.EvGpuAvg] = "Average GPU usage: {value}%",
        [TextKeys.EvGpuBusy] = "GPU busy time: {value} ms",
        [TextKeys.EvCpuTemp] = "Max CPU temperature: {value}°C",
        [TextKeys.EvGpuTemp] = "Max GPU temperature: {value}°C",
        [TextKeys.EvCpuFreqDrop] = "CPU frequency drop during events: {value}%",
        [TextKeys.EvGpuClockDrop] = "GPU clock drop during events: {value}%",
        [TextKeys.EvRamUsed] = "Peak RAM usage: {value}%",
        [TextKeys.EvRamAvail] = "Minimum available memory: {value} MB",
        [TextKeys.EvCommit] = "Peak commit usage: {value}%",
        [TextKeys.EvDiskActive] = "Peak disk activity: {value}%",
        [TextKeys.EvNetLoss] = "Packet loss: {value}%",
        [TextKeys.EvNetJitter] = "Jitter: {value} ms",
        [TextKeys.EvNetRtt] = "Average RTT: {value} ms",
        [TextKeys.EvPacing] = "Frame pacing consistency: {value}%",
        [TextKeys.EvSlowFrames] = "Slow frames: {value} ({percent}%)",
        [TextKeys.EvFrameCount] = "Measured frames: {value}",
        [TextKeys.EvDuration] = "Capture duration: {value} seconds",
        [TextKeys.EvEventTime] = "Event time: {value} seconds",
        [TextKeys.EvEventCpu] = "CPU usage at event: {value}%",
        [TextKeys.EvEventGpu] = "GPU usage at event: {value}%",
        [TextKeys.EvEventCpuTemp] = "CPU temperature at event: {value}°C",
        [TextKeys.EvEventGpuTemp] = "GPU temperature at event: {value}°C",
        [TextKeys.EvEventRam] = "RAM usage at event: {value}%",
        [TextKeys.EvProcessCpu] = "Average process CPU usage: {value}%",
        [TextKeys.EvGpuMem] = "GPU memory: {used} of {total} MB",
        [TextKeys.EvContraGpuHigh] = "GPU usage was high ({value}%); the limitation is therefore not conclusively CPU-side.",
        [TextKeys.EvContraTempNormal] = "CPU temperature was in a normal range ({value}°C); there is not enough evidence for thermal throttling.",
        [TextKeys.EvContraNoClockDrop] = "No significant frequency drop was observed during events.",
        [TextKeys.EvContraRamOk] = "Available memory was sufficient ({value} MB).",
        [TextKeys.EvContraDiskLow] = "Disk activity was low ({value}%).",

        [TextKeys.MissCpuTemp] = "CPU temperature was unavailable (some sensors require Administrator access).",
        [TextKeys.MissGpuTemp] = "GPU temperature was unavailable.",
        [TextKeys.MissGpuBusy] = "GPU busy time (GPUBusy) was not present in the PresentMon data.",
        [TextKeys.MissCpuPower] = "CPU package power was not measured.",
        [TextKeys.MissProchot] = "Thermal/power limit indicators (PROCHOT, Power Limit) were unavailable.",
        [TextKeys.MissPageFaults] = "Page fault / hard fault rates were not measured.",
        [TextKeys.MissPerProcessIo] = "Per-process disk activity was not measured.",
        [TextKeys.MissNetwork] = "Network diagnostics were not run; the game's network state is unknown.",
        [TextKeys.MissGameServerLatency] = "Game-server latency was not measured; RTT is ICMP, not game-server latency.",
        [TextKeys.MissGpuClock] = "GPU clock was unavailable.",
        [TextKeys.MissCpuClock] = "CPU clock was unavailable.",
        [TextKeys.MissRam] = "Memory information was unavailable.",

        [TextKeys.LimSynthetic] = "This session was built from synthetic (demo) data and is not a real hardware measurement.",
        [TextKeys.LimNoAdmin] = "The application is not running as Administrator; some sensors may be unavailable.",
        [TextKeys.LimIcmp] = "Network RTT comes from ICMP and is not equivalent to game-server latency.",
        [TextKeys.LimNoNetwork] = "The network module was not run.",
        [TextKeys.LimPresentMon] = "Frame data comes from PresentMon; PresentMon does not modify or inject into the game.",
        [TextKeys.LimShortCapture] = "The capture was short; results may not represent sustained performance.",
        [TextKeys.LimSyntheticNeverReal] = "Synthetic data is never presented as a real hardware measurement.",

        [TextKeys.RecBackgroundTitle] = "Review background CPU or disk consumers",
        [TextKeys.RecBackgroundWhy] = "High CPU or disk usage during events can contribute significantly to stutter.",
        [TextKeys.RecBackgroundCheck] = "Sort by CPU and Disk in Task Manager and temporarily close unnecessary applications.",
        [TextKeys.RecBackgroundConfirm] = "If stutter frequency drops after closing them, the recommendation was effective.",

        [TextKeys.RecThermalTitle] = "Check cooling and system temperatures",
        [TextKeys.RecThermalWhy] = "A frequency drop together with high temperature can indicate thermal limits.",
        [TextKeys.RecThermalCheck] = "Inspect fans, dust, case airflow and the Windows power profile.",
        [TextKeys.RecThermalConfirm] = "If frequency stays stable under load and 1% low improves after better cooling, the hypothesis is confirmed.",

        [TextKeys.RecBaselineTitle] = "Record and compare a baseline test",
        [TextKeys.RecBaselineWhy] = "Before/after comparison under identical conditions makes the effect of changes measurable.",
        [TextKeys.RecBaselineCheck] = "Record a 60-second session with fixed settings and repeat the test after each change.",
        [TextKeys.RecBaselineConfirm] = "If a meaningful difference (over 5% in FPS or 1% low) appears, the change was effective.",

        [TextKeys.RecGraphicsTitle] = "Review graphics settings and FPS limits",
        [TextKeys.RecGraphicsWhy] = "The GPU is nearly saturated; reducing graphics load or enabling DLSS/FSR can raise FPS.",
        [TextKeys.RecGraphicsCheck] = "Lower shadow, texture and lighting quality or cap the frame rate.",
        [TextKeys.RecGraphicsConfirm] = "If FPS rises without hurting 1% low, the GPU was the bottleneck.",

        [TextKeys.RecMemoryTitle] = "Check available system memory",
        [TextKeys.RecMemoryWhy] = "Insufficient RAM can cause paging and stutter.",
        [TextKeys.RecMemoryCheck] = "Inspect per-application memory usage and close heavy applications.",
        [TextKeys.RecMemoryConfirm] = "If stutter decreases after freeing memory, memory pressure was a factor.",

        [TextKeys.RecStorageTitle] = "Review disk activity",
        [TextKeys.RecStorageWhy] = "High disk activity coinciding with stutter can indicate I/O load.",
        [TextKeys.RecStorageCheck] = "Check which applications are reading or writing the disk (e.g. updates or antivirus).",
        [TextKeys.RecStorageConfirm] = "If stutter decreases when disk activity drops, the I/O factor is confirmed.",

        [TextKeys.RecNetworkTitle] = "Evaluate network health separately from rendering performance",
        [TextKeys.RecNetworkWhy] = "Packet loss or jitter can hurt online experience, but should not be labelled the cause of FPS drops without evidence.",
        [TextKeys.RecNetworkCheck] = "Check your connection (cable or Wi-Fi) and the game server, then repeat the network test.",
        [TextKeys.RecNetworkConfirm] = "If loss or jitter persists in later tests, the network path is unstable.",

        [TextKeys.RecDriverTitle] = "Check GPU driver and Windows versions",
        [TextKeys.RecDriverWhy] = "An outdated or faulty driver can cause stutter and unstable frame pacing.",
        [TextKeys.RecDriverCheck] = "Compare your GPU driver version with the latest stable release from the vendor.",
        [TextKeys.RecDriverConfirm] = "If stutter events decrease after updating, the driver factor is confirmed.",

        [TextKeys.RecCaptureLongerTitle] = "Record a longer test",
        [TextKeys.RecCaptureLongerWhy] = "The current data is not sufficient for a stable conclusion.",
        [TextKeys.RecCaptureLongerCheck] = "Record a session of at least 30 seconds (preferably 60 seconds) with the same game.",
        [TextKeys.RecCaptureLongerConfirm] = "If a similar pattern appears in the longer test, the diagnosis is more reliable.",

        [TextKeys.RecVerifyTitle] = "Confirm or reject the hypothesis with a controlled test",
        [TextKeys.RecVerifyWhy] = "FRAME TRACE diagnoses are evidence-based hypotheses, not verdicts.",
        [TextKeys.RecVerifyCheck] = "Change only one variable and repeat the same test.",
        [TextKeys.RecVerifyConfirm] = "If the result matches the hypothesis prediction it is confirmed; otherwise it is rejected.",

        [TextKeys.SummaryNormal] = "No evidence of performance anomalies was found in this session: average {fps} FPS, 1% low {low} FPS and {stutters} stutter events.",
        [TextKeys.SummaryPotentialIssue] = "{count} findings need review; details and evidence for each are listed below.",
        [TextKeys.SummaryPerformanceInstability] = "Performance instability observed: {stutters} stutter events ({freq}/min) and {pacing}% frame pacing consistency.",
        [TextKeys.SummaryInsufficientData] = "There is not enough data to diagnose: {frames} frames in {duration} seconds.",

        [TextKeys.VerdictImproved] = "Performance improved",
        [TextKeys.VerdictRegressed] = "Performance regressed",
        [TextKeys.VerdictNoChange] = "No significant change",
        [TextKeys.VerdictNotComparable] = "Not comparable",
        [TextKeys.WarnDifferentGame] = "The game or captured process differs.",
        [TextKeys.WarnDifferentResolution] = "Display resolution differs.",
        [TextKeys.WarnShortDuration] = "One of the sessions is shorter than 15 seconds.",
        [TextKeys.WarnDurationMismatch] = "The two session durations differ by more than 2×.",
        [TextKeys.WarnDifferentMode] = "One session is synthetic data and cannot be compared with a real measurement.",
        [TextKeys.WarnDifferentRefresh] = "Display refresh rate differs.",

        [TextKeys.AiReasonDisabled] = "The AI layer is disabled; a local explanation was generated.",
        [TextKeys.AiReasonNoConsent] = "Consent to send data to the AI service is not recorded; a local explanation was generated.",
        [TextKeys.AiReasonNoKey] = "No API key is stored; a local explanation was generated.",
        [TextKeys.AiReasonError] = "The AI service request failed; a local explanation was used instead.",
        [TextKeys.AiReasonOk] = "Explanation generated by the remote AI service.",

        [TextKeys.ReportTitle] = "FRAME TRACE Performance Diagnostic Report",
        [TextKeys.ReportGenerated] = "Generated",
        [TextKeys.ReportSession] = "Session",
        [TextKeys.ReportGame] = "Game / process",
        [TextKeys.ReportDuration] = "Duration",
        [TextKeys.ReportMode] = "Capture mode",
        [TextKeys.ReportModePresentMon] = "PresentMon (real measurement)",
        [TextKeys.ReportModeSynthetic] = "Synthetic data (demo)",
        [TextKeys.ReportHardware] = "System specifications",
        [TextKeys.ReportTestConditions] = "Test conditions",
        [TextKeys.ReportKeyStats] = "Key performance statistics",
        [TextKeys.ReportCharts] = "Charts",
        [TextKeys.ReportFindings] = "Diagnostic findings",
        [TextKeys.ReportRecommendations] = "Recommendations",
        [TextKeys.ReportLimitations] = "Limitations",
        [TextKeys.ReportNotes] = "Notes",
        [TextKeys.ReportNoFindings] = "No findings recorded.",
        [TextKeys.ReportConfidence] = "Confidence",
        [TextKeys.ReportSeverity] = "Severity",
        [TextKeys.ReportEvidence] = "Supporting evidence",
        [TextKeys.ReportContradicting] = "Contradicting evidence",
        [TextKeys.ReportMissing] = "Missing measurements",
        [TextKeys.ReportCause] = "Suspected cause",
        [TextKeys.ReportAction] = "Recommended action",
        [TextKeys.ReportNextTest] = "Next test",
        [TextKeys.ReportVerification] = "Verification method",
        [TextKeys.ReportWhy] = "Why?",
        [TextKeys.ReportCheck] = "What to check?",
        [TextKeys.ReportConfirm] = "What result confirms or rejects the hypothesis?",
        [TextKeys.ReportFrameChart] = "Frame time (ms) over time",
        [TextKeys.ReportCpuChart] = "CPU usage (%)",
        [TextKeys.ReportGpuChart] = "GPU usage (%)",
        [TextKeys.ReportTempChart] = "Temperature (°C)",
        [TextKeys.ReportRamChart] = "RAM usage (%)",
        [TextKeys.ReportStutterTimeline] = "Stutter events",
        [TextKeys.ReportSyntheticNotice] = "This report was built from synthetic data and is not a real hardware measurement.",
        [TextKeys.ReportFooter] = "Generated by FRAME TRACE 1.0.0 — a diagnostic tool; no system changes are applied.",
        [TextKeys.ReportSummary] = "Summary",
        [TextKeys.ReportStatus] = "Status",
        [TextKeys.ReportNoData] = "No data available",
        [TextKeys.ExplainTitle] = "Local diagnostic explanation (no data sent)",
        [TextKeys.ExplainKeyNumbers] = "Key numbers",
        [TextKeys.ExplainFindings] = "Findings",
        [TextKeys.ExplainRecs] = "Recommendations",
        [TextKeys.ExplainLimits] = "Limitations",
        [TextKeys.ExplainFooter] = "This text was generated locally and deterministically from the diagnostic report; no data was sent.",
        [TextKeys.ExplainNoFindings] = "No findings.",
        [TextKeys.ExplainEvidence] = "Supporting evidence",
        [TextKeys.ExplainContradicting] = "Contradicting evidence",
        [TextKeys.ExplainMissing] = "Missing measurements",
        [TextKeys.ExplainNextTest] = "Next test",
        [TextKeys.ExplainVerification] = "Verification method",
        [TextKeys.ExplainWhy] = "Why?",
        [TextKeys.ExplainCheck] = "What to check?",
        [TextKeys.ExplainConfirm] = "What result confirms or rejects the hypothesis?",
        [TextKeys.ExplainSynthetic] = "Note: this session was built from synthetic (demo) data and is not a real hardware measurement.",
    };
}
