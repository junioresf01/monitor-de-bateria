using MonitorBateria.Core;

namespace MonitorBateria.Devices.Mouse;

/// <summary>
/// Escuta as mensagens de bateria que o mouse envia sozinho (~a cada 2 s).
/// Tenta os códigos em <see cref="AttackSharkProtocol.ProductIds"/>, cabo primeiro (no cabo o receptor fica mudo).
/// Só aceita um valor que chegue duas vezes seguidas, para descartar a mensagem falsa de conexão.
/// </summary>
public sealed class AttackSharkMouseSource(Func<int, IHidChannel?> openByPid) : IBatterySource
{
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);
    private const int MaxReports = 8;

    public AttackSharkMouseSource() : this(HidSharpChannel.Open) { }

    /// <summary>
    /// Mensagens cruas da última leitura, para o registro de diagnóstico: "FA60 [03 55 40 01 52, ...]"
    /// para cada código que abriu, ou "não encontrado".
    /// </summary>
    public string LastTrace { get; private set; } = "";

    /// <summary>Rastro enquanto uma leitura não terminou (se o controller desistir por tempo, é o que vai para o registro).</summary>
    public const string NoTimelyAnswer = "sem resposta a tempo";

    // Último valor lido fora da carga nesta execução; null depois de uma leitura carregando.
    private volatile BatteryReading? _lastGood;

    public Task<BatteryReading?> ReadAsync(CancellationToken ct)
    {
        LastTrace = NoTimelyAnswer;
        return Task.Run(() =>
        {
            var trace = new List<string>();
            try
            {
                var reading = AttackSharkProtocol.ProductIds.Select(pid => ReadFrom(pid, trace, ct)).FirstOrDefault(r => r is not null);
                if (reading is not null)
                {
                    _lastGood = reading.IsCharging ? null : reading; // na carga o número congela: não serve para o repouso
                    return reading;
                }
                // Receptor ou cabo presente, mas o mouse não falou: em repouso, repete o último valor marcado como antigo.
                return trace.Count > 0 && _lastGood is { } last ? last with { IsStale = true } : null;
            }
            finally
            {
                LastTrace = trace.Count > 0 ? string.Join(" ", trace) : "não encontrado";
            }
        }, ct);
    }

    private BatteryReading? ReadFrom(int pid, List<string> trace, CancellationToken ct)
    {
        var reports = new List<string>();
        bool opened = false;
        try
        {
            using var channel = openByPid(pid);
            if (channel is null) return null;
            opened = true;
            BatteryReading? previous = null;
            for (int i = 0; i < MaxReports && !ct.IsCancellationRequested; i++)
            {
                var report = channel.ReadReport(ReadTimeout);
                if (report is null) return null;
                reports.Add(string.Join(" ", report.Select(b => b.ToString("X2"))));
                var reading = AttackSharkProtocol.ParseBatteryResponse(report);
                if (reading is null) continue;
                if (reading == previous) return reading;
                previous = reading;
            }
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or TimeoutException)
        {
            return null;
        }
        finally
        {
            if (opened) trace.Add($"{pid:X4} [{string.Join(", ", reports)}]");
        }
    }
}
