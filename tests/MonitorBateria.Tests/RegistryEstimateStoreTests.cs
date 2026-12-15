using Microsoft.Win32;
using MonitorBateria.Core;
using MonitorBateria.Startup;

namespace MonitorBateria.Tests;

public sealed class RegistryEstimateStoreTests : IDisposable
{
    // Caminho próprio: as classes de teste rodam em paralelo e StartupRegistrationTests apaga Software\MonitorBateriaTests.
    private const string TestPath = @"Software\MonitorBateriaTestsEstimate";
    private readonly RegistryKey _key = Registry.CurrentUser.CreateSubKey(TestPath);

    [Fact]
    public void Store_RoundTrip()
    {
        var s = new RegistryEstimateStore(_key);
        s.Save("Mouse", new(30, 5.25));
        Assert.Equal(new EstimatorState(30, 5.25), s.Load("Mouse"));
    }

    [Fact]
    public void Store_NullRate_DeletesValue()
    {
        var s = new RegistryEstimateStore(_key);
        s.Save("Mouse", new(30, 5.0));
        s.Save("Mouse", new(31, null));
        Assert.Equal(new EstimatorState(31, null), s.Load("Mouse"));
        Assert.Null(_key.GetValue("Mouse.PorHora"));
    }

    [Fact]
    public void Store_Missing_ReturnsNull()
        => Assert.Null(new RegistryEstimateStore(_key).Load("Fone"));

    [Fact]
    public void Store_GarbageValues_Ignored()
    {
        _key.SetValue("Mouse.UltimoPercentual", "x");
        _key.SetValue("Fone.UltimoPercentual", 40);
        _key.SetValue("Fone.PorHora", "abc");
        var s = new RegistryEstimateStore(_key);
        Assert.Null(s.Load("Mouse"));
        Assert.Equal(new EstimatorState(40, null), s.Load("Fone"));
    }

    [Fact]
    public void Store_OutOfRangePercent_Ignored()
    {
        _key.SetValue("Mouse.UltimoPercentual", 150);
        Assert.Null(new RegistryEstimateStore(_key).Load("Mouse"));
    }

    [Fact]
    public void Store_DevicesIndependent()
    {
        var s = new RegistryEstimateStore(_key);
        s.Save("Mouse", new(30, 5.0));
        s.Save("Fone", new(80, 12.5));
        Assert.Equal(new EstimatorState(30, 5.0), s.Load("Mouse"));
        Assert.Equal(new EstimatorState(80, 12.5), s.Load("Fone"));
    }

    [Fact]
    public void Store_SaveAfterKeyDeleted_DoesNotThrow()
    {
        var s = new RegistryEstimateStore(_key);
        Registry.CurrentUser.DeleteSubKeyTree(TestPath, throwOnMissingSubKey: false);
        s.Save("Mouse", new(30, 5.0));
        Assert.Null(s.Load("Mouse"));
    }

    public void Dispose()
    {
        _key.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(TestPath, throwOnMissingSubKey: false);
    }
}
