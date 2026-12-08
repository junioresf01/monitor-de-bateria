using MonitorBateria.Core;

namespace MonitorBateria.Tests;

public sealed class AppConfigTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("monitor-bateria-config").FullName;
    private string ConfigPath => Path.Combine(_dir, "config.json");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Load_MissingFile_ReturnsDefaults_AndCreatesFile()
    {
        var c = AppConfigLoader.Load(ConfigPath);
        Assert.Equal(AppConfig.Default, c);
        Assert.True(File.Exists(ConfigPath));
        Assert.Equal(AppConfig.Default, AppConfigLoader.Load(ConfigPath)); // o arquivo criado é lido de volta igual
    }

    [Fact]
    public void Load_ReadsAllFields()
    {
        File.WriteAllText(ConfigPath, """{ "limiteVermelho": 15, "atualizarACadaSegundos": 120, "fone": "Outro Fone", "mouse": false }""");
        Assert.Equal(new AppConfig(15, 120, "Outro Fone", false), AppConfigLoader.Load(ConfigPath));
    }

    [Fact]
    public void Load_NullHeadset_HidesHeadset()
        => Assert.Null(LoadText("""{ "fone": null }""").Fone);

    [Fact]
    public void Load_MissingFields_UseDefaults()
        => Assert.Equal(AppConfig.Default with { LimiteVermelho = 30 }, LoadText("""{ "limiteVermelho": 30 }"""));

    [Fact]
    public void Load_AcceptsCommentsAndTrailingCommas()
        => Assert.Equal(25, LoadText("""
            {
              // limite em %
              "limiteVermelho": 25,
            }
            """).LimiteVermelho);

    [Theory]
    [InlineData("""{ "limiteVermelho": 0 }""")]
    [InlineData("""{ "limiteVermelho": 100 }""")]
    [InlineData("""{ "atualizarACadaSegundos": 5 }""")]
    [InlineData("""{ "atualizarACadaSegundos": 3601 }""")]
    public void Load_OutOfRange_UsesDefaultForThatField(string json)
        => Assert.Equal(AppConfig.Default, LoadText(json));

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("""{ "limiteVermelho": "vinte" }""")]
    [InlineData("")]
    public void Load_InvalidFile_ReturnsDefaults_AndKeepsUserFile(string text)
    {
        File.WriteAllText(ConfigPath, text);
        Assert.Equal(AppConfig.Default, AppConfigLoader.Load(ConfigPath));
        Assert.Equal(text, File.ReadAllText(ConfigPath));
    }

    [Fact]
    public void Load_UnwritableLocation_ReturnsDefaults()
        => Assert.Equal(AppConfig.Default, AppConfigLoader.Load(Path.Combine(_dir, "nao-existe", "sub", "config.json")));

    private AppConfig LoadText(string json)
    {
        File.WriteAllText(ConfigPath, json);
        return AppConfigLoader.Load(ConfigPath);
    }
}
