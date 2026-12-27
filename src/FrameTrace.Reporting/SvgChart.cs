using System.Globalization;
using System.Net;
using System.Text;

namespace FrameTrace.Reporting;

/// <summary>Builds small, dependency-free SVG line charts for HTML reports.</summary>
public static class SvgChart
{
    public static string Line(
        IReadOnlyList<(double X, double Y)> points,
        string color,
        double width = 720,
        double height = 180,
        double? minY = null,
        double? maxY = null,
        IReadOnlyList<double>? markers = null,
        string unit = "")
    {
        if (points.Count < 2) return "";
        double xMin = points.Min(p => p.X), xMax = points.Max(p => p.X);
        double yMin = minY ?? points.Min(p => p.Y);
        double yMax = maxY ?? points.Max(p => p.Y);
        if (yMax - yMin < 1e-6) { yMax += 1; yMin -= 1; }
        double pad = (yMax - yMin) * 0.08;
        yMax += pad; yMin -= pad;
        if (minY.HasValue) yMin = minY.Value;
        if (maxY.HasValue) yMax = maxY.Value;

        double left = 54, right = 12, top = 12, bottom = 24;
        double plotW = width - left - right;
        double plotH = height - top - bottom;
        double X(double x) => left + (xMax - xMin < 1e-9 ? 0.5 : (x - xMin) / (xMax - xMin)) * plotW;
        double Y(double y) => top + (1 - (y - yMin) / (yMax - yMin)) * plotH;

        var sb = new StringBuilder();
        string gid = "g" + Math.Abs((color + width + height + points.Count).GetHashCode()).ToString(CultureInfo.InvariantCulture);
        sb.Append($"<svg viewBox=\"0 0 {F(width)} {F(height)}\" width=\"100%\" height=\"{F(height)}\" preserveAspectRatio=\"none\" xmlns=\"http://www.w3.org/2000/svg\" direction=\"ltr\" role=\"img\">");
        sb.Append($"<defs><linearGradient id=\"{gid}\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0\" stop-color=\"{color}\" stop-opacity=\".32\"/><stop offset=\"1\" stop-color=\"{color}\" stop-opacity=\"0\"/></linearGradient></defs>");

        for (int i = 0; i <= 2; i++)
        {
            double gy = top + i * plotH / 2.0;
            sb.Append($"<line x1=\"{F(left)}\" y1=\"{F(gy)}\" x2=\"{F(width - right)}\" y2=\"{F(gy)}\" stroke=\"rgba(255,255,255,.08)\" stroke-width=\"1\"/>");
        }
        sb.Append($"<text x=\"{F(left - 8)}\" y=\"{F(top + 4)}\" text-anchor=\"end\" font-size=\"11\" fill=\"#8aa39b\">{F(yMax, "0.#")}{WebUtility.HtmlEncode(unit)}</text>");
        sb.Append($"<text x=\"{F(left - 8)}\" y=\"{F(top + plotH + 4)}\" text-anchor=\"end\" font-size=\"11\" fill=\"#8aa39b\">{F(yMin, "0.#")}{WebUtility.HtmlEncode(unit)}</text>");
        sb.Append($"<text x=\"{F(left)}\" y=\"{F(height - 6)}\" text-anchor=\"start\" font-size=\"11\" fill=\"#5f7a72\">{F(xMin, "0.#")}s</text>");
        sb.Append($"<text x=\"{F(width - right)}\" y=\"{F(height - 6)}\" text-anchor=\"end\" font-size=\"11\" fill=\"#5f7a72\">{F(xMax, "0.#")}s</text>");

        if (markers != null)
        {
            foreach (double m in markers)
            {
                if (m < xMin || m > xMax) continue;
                double mx = X(m);
                sb.Append($"<line x1=\"{F(mx)}\" y1=\"{F(top)}\" x2=\"{F(mx)}\" y2=\"{F(top + plotH)}\" stroke=\"#fbbf24\" stroke-width=\"1\" stroke-dasharray=\"3 3\" opacity=\".55\"/>");
            }
        }

        var line = new StringBuilder();
        var area = new StringBuilder();
        for (int i = 0; i < points.Count; i++)
        {
            double px = X(points[i].X), py = Y(points[i].Y);
            if (i > 0) line.Append(' ');
            line.Append(F(px)).Append(',').Append(F(py));
        }
        area.Append(F(left)).Append(',').Append(F(top + plotH)).Append(' ').Append(line).Append(' ').Append(F(width - right)).Append(',').Append(F(top + plotH));
        sb.Append($"<polygon points=\"{area}\" fill=\"url(#{gid})\"/>");
        sb.Append($"<polyline points=\"{line}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"2\" stroke-linejoin=\"round\" stroke-linecap=\"round\" vector-effect=\"non-scaling-stroke\"/>");
        double lx = X(points[^1].X), ly = Y(points[^1].Y);
        sb.Append($"<circle cx=\"{F(lx)}\" cy=\"{F(ly)}\" r=\"3\" fill=\"{color}\"/>");
        sb.Append("</svg>");
        return sb.ToString();
    }

    private static string F(double v, string format = "0.##") => v.ToString(format, CultureInfo.InvariantCulture);
}
