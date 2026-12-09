namespace MonitorBateria.Core;

public enum EstimateKind { Unavailable, Charging, Calculating, Remaining }

public sealed record BatteryEstimate(EstimateKind Kind, TimeSpan? Remaining = null);

/// <summary>
/// Estima o tempo restante de bateria a partir das leituras recentes. Guarda o histórico só em memória.
/// Conta apenas o tempo em que o aparelho estava ligado: um intervalo longo entre leituras
/// (ou depois de uma leitura nula) não entra como uso.
/// </summary>
public sealed class BatteryEstimator
{
    /// <summary>Tempo mínimo de uso antes de estimar.</summary>
    public static readonly TimeSpan MinActive = TimeSpan.FromMinutes(30);
    /// <summary>Queda mínima, em pontos percentuais, antes de estimar.</summary>
    public const int MinDrop = 3;
    /// <summary>Só o uso mais recente entra no cálculo.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(3);
    /// <summary>Intervalo entre leituras acima do qual o tempo não conta como uso.</summary>
    public static readonly TimeSpan MaxGap = TimeSpan.FromMinutes(10);

    private readonly List<(int Percent, TimeSpan Active)> _samples = [];
    private BatteryReading? _last;
    private DateTimeOffset? _lastTime;
    private bool _hadReadings;

    public void Add(BatteryReading? reading, DateTimeOffset time)
    {
        var previous = _last;
        var gap = _lastTime is { } lt ? time - lt : TimeSpan.Zero;
        _last = reading;
        _lastTime = time;
        _hadReadings = true;

        if (reading is null) return;

        if (reading.IsCharging)
        {
            _samples.Clear();
            return;
        }

        if (_samples.Count > 0 && reading.Percent - _samples[^1].Percent >= MinDrop)
            _samples.Clear(); // subiu sem o aviso de carga: carregou enquanto o app não via

        var counted = previous is not null && gap > TimeSpan.Zero && gap <= MaxGap ? gap : TimeSpan.Zero;
        var active = _samples.Count > 0 ? _samples[^1].Active + counted : TimeSpan.Zero;
        _samples.Add((reading.Percent, active));

        var cutoff = active - Window;
        int drop = 0;
        while (drop < _samples.Count - 1 && _samples[drop + 1].Active <= cutoff) drop++;
        if (drop > 0) _samples.RemoveRange(0, drop);
        if (_samples.Count > 0 && _samples[0].Active < cutoff) TrimFirstTo(cutoff);
    }

    // Interpola o primeiro ponto para começar exatamente no início da janela.
    private void TrimFirstTo(TimeSpan cutoff)
    {
        if (_samples.Count < 2) return;
        var (p0, a0) = _samples[0];
        var (p1, a1) = _samples[1];
        if (a1 <= a0) return;
        double f = (cutoff - a0) / (a1 - a0);
        _samples[0] = ((int)Math.Round(p0 + (p1 - p0) * f), cutoff);
    }

    public BatteryEstimate Estimate()
    {
        if (!_hadReadings || _last is null) return new(EstimateKind.Unavailable);
        if (_last.IsCharging) return new(EstimateKind.Charging);
        if (_samples.Count < 2) return new(EstimateKind.Calculating);

        var first = _samples[0];
        var last = _samples[^1];
        var span = last.Active - first.Active;
        int fall = first.Percent - last.Percent;
        if (span < MinActive || fall < MinDrop) return new(EstimateKind.Calculating);

        double perHour = fall / span.TotalHours;
        return new(EstimateKind.Remaining, TimeSpan.FromHours(last.Percent / perHour));
    }
}

/// <summary>Textos da estimativa mostrados no menu do botão direito.</summary>
public static class EstimateText
{
    /// <summary>Horas inteiras a partir de 2 h; abaixo disso, blocos de 30 min (no mínimo 30 min).</summary>
    public static string Duration(TimeSpan t)
    {
        double minutes = Math.Max(0, t.TotalMinutes);
        if (minutes >= 120)
            return $"~{(int)Math.Round(minutes / 60, MidpointRounding.AwayFromZero)} h";

        int total = Math.Max(1, (int)Math.Round(minutes / 30, MidpointRounding.AwayFromZero)) * 30;
        int h = total / 60, m = total % 60;
        return (h, m) switch
        {
            (0, _) => $"~{m} min",
            (_, 0) => $"~{h} h",
            _ => $"~{h} h {m} min",
        };
    }

    public static string Line(string name, BatteryReading? reading, BatteryEstimate estimate)
    {
        if (reading is null || estimate.Kind == EstimateKind.Unavailable) return $"{name}: sem leitura";
        string pct = (reading.IsCharging ? "⚡" : "") + $"{reading.Percent}%";
        string detail = estimate.Kind switch
        {
            EstimateKind.Charging => "carregando",
            EstimateKind.Remaining when estimate.Remaining is { } r => Duration(r),
            _ => "calculando…",
        };
        return $"{name}: {pct} · {detail}";
    }
}
