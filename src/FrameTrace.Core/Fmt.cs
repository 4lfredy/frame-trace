using System.Globalization;

namespace FrameTrace.Core;

/// <summary>Invariant, human-readable number formatting used in diagnostic text and reports.</summary>
public static class Fmt
{
    public static string Num(double? value, string format = "0.#")
        => value.HasValue && double.IsFinite(value.Value) ? value.Value.ToString(format, CultureInfo.InvariantCulture) : "—";

    public static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Pct(double? value, string format = "0.#") => value.HasValue ? Num(value, format) + "%" : "—";
}
