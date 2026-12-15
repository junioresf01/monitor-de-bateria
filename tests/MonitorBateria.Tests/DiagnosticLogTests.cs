using MonitorBateria.Core;

namespace MonitorBateria.Tests;

public sealed class DiagnosticLogTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Directory.CreateTempSubdirectory("MonitorBateriaLog").FullName;
    private string LogPath => Path.Combine(_dir, "MonitorBateria.log");

    private DiagnosticLog Log() => new(LogPath, () => Now);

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
        var log = new DiagnosticLog(Path.Combine(file, "x.log"), () => Now);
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

    public void Dispose() => Directory.Delete(_dir, recursive: true);
}
