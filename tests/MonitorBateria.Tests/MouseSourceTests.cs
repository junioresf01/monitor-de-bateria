using MonitorBateria.Core;
using MonitorBateria.Devices.Mouse;
using static MonitorBateria.Tests.AttackSharkProtocolTests;

namespace MonitorBateria.Tests;

public class MouseSourceTests
{
    /// <summary>Canal falso: devolve os reports da fila; fila vazia = timeout (null).</summary>
    private sealed class FakeChannel(params byte[]?[] reports) : IHidChannel
    {
        private readonly Queue<byte[]?> _q = new(reports);
        public Exception? Throw { get; init; }
        public bool Disposed { get; private set; }
        public byte[]? ReadReport(TimeSpan timeout)
        {
            if (Throw is not null) throw Throw;
            return _q.Count > 0 ? _q.Dequeue() : null;
        }
        public void Dispose() => Disposed = true;
    }

    private static AttackSharkMouseSource Source(FakeChannel? wired, FakeChannel? receiver, List<int>? opened = null) =>
        new(pid =>
        {
            opened?.Add(pid);
            return pid == AttackSharkProtocol.WiredPid ? wired : pid == AttackSharkProtocol.ReceiverPid ? receiver : null;
        });

    [Fact]
    public async Task Read_PrefersWiredThenReceiver()
    {
        var opened = new List<int>();
        var wired = new FakeChannel(Fixture("wired-charging.hex"), Fixture("wired-charging.hex"));
        var r = await Source(wired, new FakeChannel(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex")), opened).ReadAsync(default);
        Assert.Equal(new BatteryReading(82, true), r);
        Assert.Equal([AttackSharkProtocol.WiredPid], opened);
        Assert.True(wired.Disposed);
    }

    [Fact]
    public async Task Read_TriesKnownPidsInOrder_CableFirst()
    {
        var opened = new List<int>();
        var r = await new AttackSharkMouseSource(pid =>
        {
            opened.Add(pid);
            return pid == AttackSharkProtocol.ReceiverPid ? new FakeChannel(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex")) : null;
        }).ReadAsync(default);
        Assert.Equal(new BatteryReading(82, false), r);
        Assert.Equal([0xFA55, 0xFA65, 0xFA60], opened);
    }

    [Fact]
    public async Task Read_UsesFa65_WhenPresent()
    {
        var r = await new AttackSharkMouseSource(pid => pid == 0xFA65 ? new FakeChannel(Fixture("dock-charging.hex"), Fixture("dock-charging.hex")) : null)
            .ReadAsync(default);
        Assert.Equal(new BatteryReading(88, true), r);
    }

    [Fact]
    public async Task Read_FallsBackToReceiver_WhenWiredAbsent()
    {
        var r = await Source(null, new FakeChannel(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex"))).ReadAsync(default);
        Assert.Equal(new BatteryReading(82, false), r);
    }

    [Fact]
    public async Task Read_FallsBackToReceiver_WhenWiredSilent()
    {
        var r = await Source(new FakeChannel(), new FakeChannel(Fixture("dock-charging.hex"), Fixture("dock-charging.hex"))).ReadAsync(default);
        Assert.Equal(new BatteryReading(88, true), r);
    }

    [Fact]
    public async Task Read_ReturnsNull_OnTimeout()
        => Assert.Null(await Source(null, new FakeChannel()).ReadAsync(default));

    [Fact]
    public async Task Read_ReturnsNull_WhenNothingConnected()
        => Assert.Null(await Source(null, null).ReadAsync(default));

    [Fact]
    public async Task Read_ReturnsNull_WhenChannelThrows()
        => Assert.Null(await Source(null, new FakeChannel { Throw = new IOException("desconectado") }).ReadAsync(default));

    [Fact]
    public async Task Read_IgnoresSingleConnectionEvent()
        => Assert.Null(await Source(null, new FakeChannel(Fixture("connection-event.hex"))).ReadAsync(default));

    [Fact]
    public async Task Read_ConnectionEventThenRealValue_ReturnsRealValue()
    {
        var r = await Source(null, new FakeChannel(Fixture("connection-event.hex"), Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex"))).ReadAsync(default);
        Assert.Equal(new BatteryReading(82, false), r);
    }

    [Fact]
    public async Task Read_SkipsUnrelatedReportsBetweenConfirmations()
    {
        byte[] unrelated = [0x03, 0x55, 0x50, 0x01, 0x00];
        var r = await Source(null, new FakeChannel(Fixture("receiver-ok.hex"), unrelated, Fixture("receiver-ok.hex"))).ReadAsync(default);
        Assert.Equal(new BatteryReading(82, false), r);
    }

    [Fact]
    public async Task Trace_ListsRawReports()
    {
        var s = Source(null, new FakeChannel(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex")));
        await s.ReadAsync(default);
        Assert.Equal("FA60 [03 55 40 01 52, 03 55 40 01 52]", s.LastTrace);
    }

    [Fact]
    public async Task Trace_NoDevice()
    {
        var s = Source(null, null);
        await s.ReadAsync(default);
        Assert.Equal("não encontrado", s.LastTrace);
    }

    [Fact]
    public async Task Trace_CableSilentThenReceiver()
    {
        var s = Source(new FakeChannel(), new FakeChannel(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex")));
        await s.ReadAsync(default);
        Assert.StartsWith("FA55 [] FA60 [", s.LastTrace);
    }

    /// <summary>Canal que trava até ser liberado, como um HID que não responde.</summary>
    private sealed class BlockingChannel : IHidChannel
    {
        public readonly ManualResetEventSlim Release = new();
        public byte[]? ReadReport(TimeSpan timeout) { Release.Wait(); return null; }
        public void Dispose() { }
    }

    [Fact]
    public async Task Trace_DuringSlowRead_IsNotPreviousTrace()
    {
        bool block = false;
        var blocking = new BlockingChannel();
        var s = new AttackSharkMouseSource(pid => pid != AttackSharkProtocol.ReceiverPid ? null
            : block ? blocking : new FakeChannel(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex")));
        await s.ReadAsync(default);
        block = true;
        var pending = s.ReadAsync(default);   // o controller desiste depois de 30 s e grava a linha
        Assert.Equal(AttackSharkMouseSource.NoTimelyAnswer, s.LastTrace);
        blocking.Release.Set();
        await pending;
    }

    [Fact]
    public async Task Trace_SetEvenWhenReadThrows()
    {
        var s = Source(null, new FakeChannel { Throw = new ArgumentException("x") });
        await Assert.ThrowsAnyAsync<Exception>(() => s.ReadAsync(default));
        Assert.Equal("FA60 []", s.LastTrace);
    }

    /// <summary>Fonte com um canal novo por leitura, escolhido pela fábrica.</summary>
    private static AttackSharkMouseSource Sequence(params Func<int, IHidChannel?>[] reads)
    {
        int n = -1;
        return new AttackSharkMouseSource(pid =>
        {
            if (pid == AttackSharkProtocol.ProductIds[0]) n++;
            return reads[Math.Min(n, reads.Length - 1)](pid);
        });
    }

    private static Func<int, IHidChannel?> Receiver(params byte[]?[] reports) =>
        pid => pid == AttackSharkProtocol.ReceiverPid ? new FakeChannel(reports) : null;

    [Fact]
    public async Task Stale_WhenMouseSilent()
    {
        var s = Sequence(Receiver(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex")), Receiver());
        Assert.Equal(new BatteryReading(82, false), await s.ReadAsync(default));
        Assert.Equal(new BatteryReading(82, false, true), await s.ReadAsync(default));
    }

    [Fact]
    public async Task Stale_NotWhenReceiverMissing()
    {
        var s = Sequence(Receiver(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex")), _ => null);
        await s.ReadAsync(default);
        Assert.Null(await s.ReadAsync(default));
    }

    [Fact]
    public async Task Stale_NoneBeforeFirstReading()
        => Assert.Null(await Sequence(Receiver()).ReadAsync(default));

    [Fact]
    public async Task Stale_AfterCharging_IsUnavailable()
    {
        var s = Sequence(Receiver(Fixture("dock-charging.hex"), Fixture("dock-charging.hex")), Receiver());
        await s.ReadAsync(default);
        Assert.Null(await s.ReadAsync(default)); // durante a carga o número congela: não é confiável
    }

    [Fact]
    public async Task Stale_UsesLastNormalAfterChargeEnds()
    {
        var s = Sequence(
            Receiver(Fixture("dock-charging.hex"), Fixture("dock-charging.hex")),
            Receiver(Fixture("receiver-ok.hex"), Fixture("receiver-ok.hex")),
            Receiver());
        await s.ReadAsync(default);
        await s.ReadAsync(default);
        Assert.Equal(new BatteryReading(82, false, true), await s.ReadAsync(default));
    }
}
