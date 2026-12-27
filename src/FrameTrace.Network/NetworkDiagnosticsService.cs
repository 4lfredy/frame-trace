using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using FrameTrace.Domain;

namespace FrameTrace.Network;

/// <summary>
/// Optional network diagnostics: ICMP echo (RTT, jitter, loss) and an optional TCP connect latency probe.
/// It performs no port scanning, packet interception or intrusive probing. ICMP RTT is not game-server latency.
/// </summary>
public sealed class NetworkDiagnosticsService
{
    public async Task<NetworkDiagnosticsResult> RunAsync(string host, int count = 20, int intervalMs = 250, int timeoutMs = 1500, int? tcpPort = null, CancellationToken ct = default)
    {
        string endpoint = NormalizeHost(host);
        if (string.IsNullOrEmpty(endpoint)) throw new ArgumentException("A valid host name or IP address is required.", nameof(host));
        count = Math.Clamp(count, 1, 200);
        intervalMs = Math.Clamp(intervalMs, 50, 5000);
        timeoutMs = Math.Clamp(timeoutMs, 200, 10000);

        IPAddress? address = null;
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(endpoint, ct).ConfigureAwait(false);
            address = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses.FirstOrDefault();
        }
        catch
        {
            address = null;
        }

        var samples = new List<double>();
        int received = 0;
        if (address != null)
        {
            using var ping = new Ping();
            for (int i = 0; i < count; i++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var reply = await ping.SendPingAsync(address, timeoutMs).ConfigureAwait(false);
                    if (reply.Status == IPStatus.Success)
                    {
                        received++;
                        samples.Add(reply.RoundtripTime);
                    }
                }
                catch (PingException) { /* counted as loss */ }
                catch (Exception) when (!ct.IsCancellationRequested) { /* counted as loss */ }
                if (i < count - 1) await Task.Delay(intervalMs, ct).ConfigureAwait(false);
            }
        }

        double loss = count > 0 ? (count - received) / (double)count * 100.0 : 100.0;
        double min = samples.Count > 0 ? samples.Min() : 0;
        double max = samples.Count > 0 ? samples.Max() : 0;
        double avg = samples.Count > 0 ? samples.Average() : 0;
        double jitter = 0;
        if (samples.Count >= 2)
        {
            double sum = 0;
            for (int i = 1; i < samples.Count; i++) sum += Math.Abs(samples[i] - samples[i - 1]);
            jitter = sum / (samples.Count - 1);
        }

        double? tcpMs = null;
        if (tcpPort is > 0 and <= 65535 && address != null)
        {
            var times = new List<double>();
            for (int attempt = 0; attempt < 3; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                var sw = Stopwatch.StartNew();
                try
                {
                    using var client = new TcpClient(address.AddressFamily);
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.CancelAfter(timeoutMs);
                    await client.ConnectAsync(address, tcpPort.Value, cts.Token).ConfigureAwait(false);
                    sw.Stop();
                    times.Add(sw.Elapsed.TotalMilliseconds);
                }
                catch (Exception) when (!ct.IsCancellationRequested) { /* failed attempt ignored */ }
                await Task.Delay(100, ct).ConfigureAwait(false);
            }
            if (times.Count > 0) tcpMs = Math.Round(times.Average(), 1);
        }

        return new NetworkDiagnosticsResult
        {
            Endpoint = endpoint,
            Method = tcpPort is > 0 ? "ICMP+TCP" : "ICMP",
            Sent = count,
            Received = received,
            LossPercent = Math.Round(loss, 1),
            MinRttMs = Math.Round(min, 1),
            AvgRttMs = Math.Round(avg, 1),
            MaxRttMs = Math.Round(max, 1),
            JitterMs = Math.Round(jitter, 1),
            TcpConnectMs = tcpMs,
            Samples = samples,
            Timestamp = DateTimeOffset.Now,
        };
    }

    public static string NormalizeHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return "";
        string h = host.Trim();
        if (h.Contains("://", StringComparison.Ordinal))
        {
            if (Uri.TryCreate(h, UriKind.Absolute, out var uri)) h = uri.Host;
        }
        int slash = h.IndexOf('/');
        if (slash > 0) h = h[..slash];
        int colon = h.LastIndexOf(':');
        if (colon > 0 && h.Count(c => c == ':') == 1) h = h[..colon];
        if (h.Length > 253 || h.Any(char.IsWhiteSpace)) return "";
        return h;
    }
}
