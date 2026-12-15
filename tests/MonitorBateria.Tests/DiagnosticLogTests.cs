using MonitorBateria.Core;

namespace MonitorBateria.Tests;

public sealed class DiagnosticLogTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Directory.CreateTempSubdirectory("MonitorBateriaLog").FullName;
    private string LogPath => Path.Combine(_dir, "MonitorBateria.log");

    private DiagnosticLog Log() => new(LogPath, () => Now, TimeZoneInfo.Utc);

    private static string At(DateTimeOffset t, string rest) => $"{t:yyyy-MM-dd HH:mm:ss} {rest}";

    [Fact]
    public void Log_Write_AppendsLines()
    {
        var log = Log();
        log.Write(At(Now, "a"));
        log.Write(At(Now, "b"));
        Assert.Equal([At(Now, "a"), At(Now, "b")], File.ReadAllLines(LogPath));
    }

    [Fact]
    public void Log_Trim_DropsOldAndGarbage()
    {
        File.WriteAllLines(LogPath, [At(Now.AddHours(-25), "velha"), "lixo", At(Now.AddHours(-1), "nova")]);
        Log().Trim();
        Assert.Equal([At(Now.AddHours(-1), "nova")], File.ReadAllLines(LogPath));
    }

    [Fact]
    public void Log_FirstWrite_Trims()
    {
        File.WriteAllLines(LogPath, [At(Now.AddHours(-25), "velha")]);
        Log().Write(At(Now, "nova"));
        Assert.Equal([At(Now, "nova")], File.ReadAllLines(LogPath));
    }

    [Fact]
    public void Log_UnwritablePath_DoesNotThrow()
    {
        var file = Path.Combine(_dir, "arquivo");
        File.WriteAllText(file, "");
        var log = new DiagnosticLog(Path.Combine(file, "x.log"), () => Now, TimeZoneInfo.Utc);
        log.Write(At(Now, "a"));
        log.Trim();
    }

    [Fact]
    public void Log_Disabled_WritesNothing()
    {
        var log = Log();
        log.Enabled = false;
        log.Write(At(Now, "a"));
        Assert.False(File.Exists(LogPath));
    }

    [Fact]
    public void Log_Trim_UsesTimeZone_NotClockOffset()
    {
        // fuso fixo -03:00; agora = 15:00Z = 12:00 local. 12:30 local de ontem = 23,5 h atrás; 11:30 = 24,5 h.
        var zone = TimeZoneInfo.CreateCustomTimeZone("Teste-3", TimeSpan.FromHours(-3), "Teste-3", "Teste-3");
        var now = new DateTimeOffset(2026, 12, 15, 15, 0, 0, TimeSpan.Zero);
        File.WriteAllLines(LogPath, ["2026-12-14 11:30:00 velha", "2026-12-14 12:30:00 nova"]);
        new DiagnosticLog(LogPath, () => now, zone).Trim();
        Assert.Equal(["2026-12-14 12:30:00 nova"], File.ReadAllLines(LogPath));
    }

    [Fact]
    public void Log_NoByteOrderMark()
    {
        Log().Write(At(Now, "a"));
        Assert.NotEqual(0xEF, File.ReadAllBytes(LogPath)[0]);
    }

    [Fact]
    public void Log_CutLastLine_DoesNotSwallowNext()
    {
        var log = Log();
        log.Write(At(Now, "a"));                               // 1ª escrita já fez o corte
        File.AppendAllText(LogPath, At(Now, "cortada"));       // app caiu antes da quebra de linha
        log.Write(At(Now, "nova"));
        Assert.Equal([At(Now, "a"), At(Now, "cortada"), At(Now, "nova")], File.ReadAllLines(LogPath));
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
