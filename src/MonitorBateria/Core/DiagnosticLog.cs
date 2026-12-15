using System.Globalization;
using System.Text;

namespace MonitorBateria.Core;

/// <summary>
/// Arquivo de diagnóstico com as leituras das últimas 24 h (MonitorBateria.log ao lado do .exe).
/// Cada linha começa com "yyyy-MM-dd HH:mm:ss" na hora do relógio. Linhas mais velhas ou sem data
/// saem no corte, feito na primeira escrita e a cada <see cref="TrimEvery"/>. Nunca lança exceção.
/// </summary>
public sealed class DiagnosticLog(string path, Func<DateTimeOffset>? clock = null)
{
    public static readonly TimeSpan Keep = TimeSpan.FromHours(24);
    public const int TrimEvery = 60;
    private const string StampFormat = "yyyy-MM-dd HH:mm:ss";

    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);
    private int _writes;

    /// <summary>Desligado, <see cref="Write"/> não faz nada (usado ao desinstalar).</summary>
    public bool Enabled { get; set; } = true;

    public void Write(string line)
    {
        if (!Enabled) return;
        if (_writes++ % TrimEvery == 0) Trim();
        try { File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8); }
        catch (Exception) { }
    }

    public void Trim()
    {
        try
        {
            if (!File.Exists(path)) return;
            var cutoff = (_clock() - Keep).DateTime;
            var keep = File.ReadAllLines(path, Encoding.UTF8).Where(l =>
                l.Length >= StampFormat.Length
                && DateTime.TryParseExact(l[..StampFormat.Length], StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
                && t >= cutoff);
            File.WriteAllLines(path, keep.ToList(), Encoding.UTF8);
        }
        catch (Exception) { }
    }
}
