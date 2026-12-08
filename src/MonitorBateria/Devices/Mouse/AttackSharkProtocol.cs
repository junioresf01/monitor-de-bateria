using MonitorBateria.Core;

namespace MonitorBateria.Devices.Mouse;

/// <summary>Protocolo de bateria do Attack Shark X11 (e, de forma experimental, de outros modelos da marca
/// com o mesmo formato: o byte 1 identifica o modelo e é ignorado) — ver docs/protocolo-mouse.md. Somente leitura.</summary>
public static class AttackSharkProtocol
{
    public const int VendorId = 0x1D57;
    public const int ReceiverPid = 0xFA60;
    public const int WiredPid = 0xFA55;
    /// <summary>Visto no software oficial da Attack Shark; uso desconhecido (provavelmente outro modelo). Não testado.</summary>
    public const int OtherPid = 0xFA65;

    /// <summary>
    /// Ordem de busca: cabo primeiro (com o cabo ligado o receptor fica mudo), depois FA65, depois o receptor/base.
    /// Só o X11 (FA55/FA60) foi testado; outros modelos da marca são suporte experimental.
    /// </summary>
    public static readonly int[] ProductIds = [WiredPid, OtherPid, ReceiverPid];
    /// <summary>Usage page da coleção de eventos (MI_02/COL03), onde chegam as mensagens de bateria.</summary>
    public const int EventsUsagePage = 0x0A;

    private const byte Battery = 0x40, Battery1 = 0x41;
    private const byte StatusNormal = 0x01, StatusFull = 0x02, StatusCharging = 0x03;

    public static BatteryReading? ParseBatteryResponse(ReadOnlySpan<byte> report)
    {
        if (report.Length < 5 || report[2] is not (Battery or Battery1)) return null;
        return report[3] switch
        {
            StatusNormal => new BatteryReading(report[4], false),
            StatusFull or StatusCharging => new BatteryReading(report[4], true),
            _ => null,
        };
    }
}
