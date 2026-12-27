using System.Globalization;
using System.Text;

namespace MonitorBateria.Core;

/// <summary>
/// Arquivo de diagnóstico com as leituras das últimas 24 h (MonitorBateria.log ao lado do .exe).
/// Cada linha começa com "yyyy-MM-dd HH:mm:ss" na hora local de <paramref name="zone"/>. Linhas mais velhas
/// ou sem data saem no corte, feito na primeira escrita e a cada <see cref="TrimEvery"/>. As 24 h são
/// contadas em UTC, então valem também em dia de mudança de horário. UTF-8 sem BOM. Nunca lança exceção.
/// </summary>
public sealed class DiagnosticLog(string path, Func<DateTimeOffset>? clock = null, TimeZoneInfo? zone = null)
{
    public static readonly TimeSpan Keep = TimeSpan.FromHours(24);
    public const int TrimEvery = 60;
    private const string StampFormat = "yyyy-MM-dd HH:mm:ss";
    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);
    private readonly TimeZoneInfo _zone = zone ?? TimeZoneInfo.Local;
    private int _writes;

    /// <summary>Caminho do arquivo (o menu "Abrir log" abre este arquivo).</summary>
    public string Path => path;

    /// <summary>Desligado, <see cref="Write"/> não faz nada (usado ao desinstalar).</summary>
    public bool Enabled { get; set; } = true;

    public void Write(string line)
    {
        if (!Enabled) return;
        if (_writes++ % TrimEvery == 0) Trim();
        try
        {
            using var f = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            // Se o app caiu no meio de uma linha, começa uma nova em vez de grudar nela.
            bool cut = false;
            if (f.Length > 0)
            {
                f.Seek(-1, SeekOrigin.End);
                cut = f.ReadByte() != '\n';
            }
            f.Seek(0, SeekOrigin.End);
            f.Write(Utf8.GetBytes((cut ? Environment.NewLine : "") + line + Environment.NewLine));
        }
        catch (Exception) { }
    }

    public void Trim()
    {
        try
        {
            if (!File.Exists(path)) return;
            var cutoff = _clock().UtcDateTime - Keep;
            var keep = File.ReadAllLines(path, Encoding.UTF8).Where(l => StampUtc(l) is { } t && t >= cutoff).ToList();
            File.WriteAllLines(path, keep, Utf8);
        }
        catch (Exception) { }
    }

    // Data da linha em UTC; null se a linha não começa com data. Hora inexistente (pulo do relógio) conta como agora.
    private DateTime? StampUtc(string line)
    {
        if (line.Length < StampFormat.Length
            || !DateTime.TryParseExact(line[..StampFormat.Length], StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return null;
        try { return TimeZoneInfo.ConvertTimeToUtc(local, _zone); }
        catch (ArgumentException) { return _clock().UtcDateTime; }
    }
}
