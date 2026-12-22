namespace MonitorBateria.Core;

public enum EstimateKind { Unavailable, Charging, Calculating, Remaining }

public sealed record BatteryEstimate(EstimateKind Kind, TimeSpan? Remaining = null);

/// <summary>
/// O que sobrevive entre execuções: o menor percentual lido sem carga desde a última carga e a velocidade de descarga
/// (% por hora), ou <c>null</c> se ela foi apagada por uma carga.
/// </summary>
public sealed record EstimatorState(int LastPercent, double? PercentPerHour);

/// <summary>
/// Estima o tempo restante de bateria a partir das leituras recentes. O histórico fica em memória;
/// só a velocidade e o último percentual entram/saem por <see cref="EstimatorState"/>.
/// Conta apenas o tempo em que o aparelho estava ligado: um intervalo longo entre leituras
/// (ou depois de uma leitura nula) não entra como uso.
/// Uma velocidade salva vale enquanto o cálculo próprio não fica pronto, e só se o aparelho não foi
/// carregado: leitura carregando, ou subida de <see cref="MinDrop"/>% ou mais, a apaga.
/// </summary>
public sealed class BatteryEstimator(EstimatorState? saved = null)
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
    private int? _lastPercent = saved?.LastPercent;
    private double? _rate = saved?.PercentPerHour is { } r && double.IsFinite(r) && r > 0 ? r : null;

    /// <summary>Estado para guardar entre execuções; <c>null</c> até haver alguma leitura sem carga.</summary>
    public EstimatorState? State => _lastPercent is { } p ? new(p, _rate) : null;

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
            _rate = null;
            return;
        }

        // _lastPercent é o menor percentual desde a última carga, então uma subida lenta
        // (1% por leitura, sem aviso de carga) também é pega.
        if (_lastPercent is { } low && reading.Percent - low >= MinDrop)
        {
            _samples.Clear(); // subiu sem o aviso de carga: carregou enquanto o app não via
            _rate = null;
            _lastPercent = reading.Percent;
        }
        else
        {
            _lastPercent = Math.Min(_lastPercent ?? reading.Percent, reading.Percent);
        }

        var counted = previous is not null && gap > TimeSpan.Zero && gap <= MaxGap ? gap : TimeSpan.Zero;
        var active = _samples.Count > 0 ? _samples[^1].Active + counted : TimeSpan.Zero;
        _samples.Add((reading.Percent, active));

        var cutoff = active - Window;
        int drop = 0;
        while (drop < _samples.Count - 1 && _samples[drop + 1].Active <= cutoff) drop++;
        if (drop > 0) _samples.RemoveRange(0, drop);
        if (_samples.Count > 0 && _samples[0].Active < cutoff) TrimFirstTo(cutoff);

        if (OwnRate() is { } own) _rate = own;
    }

    // Velocidade do histórico desta execução, se já há uso e queda suficientes.
    private double? OwnRate()
    {
        if (_samples.Count < 2) return null;
        var first = _samples[0];
        var last = _samples[^1];
        var span = last.Active - first.Active;
        int fall = first.Percent - last.Percent;
        if (span < MinActive || fall < MinDrop) return null;
        return fall / span.TotalHours;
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
        if (_rate is not { } perHour) return new(EstimateKind.Calculating);
        return new(EstimateKind.Remaining, TimeSpan.FromHours(_last.Percent / perHour));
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
        if (reading is { IsStale: true }) return $"{name}: {reading.Percent}% · em repouso";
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
