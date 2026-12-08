namespace MonitorBateria.Core;

public enum StripColor { Normal, Low, Unavailable }

public sealed record DeviceDisplay(string Text, StripColor Color);

public static class StripPresenter
{
    public const int LowThreshold = 20;

    private static readonly DeviceDisplay Unavailable = new("--", StripColor.Unavailable);

    public static DeviceDisplay Present(BatteryReading? r, int lowThreshold = LowThreshold)
    {
        if (r is null || r.Percent is < 0 or > 100) return Unavailable;
        string text = (r.IsCharging ? "⚡" : "") + r.Percent + "%";
        return new DeviceDisplay(text, r.Percent <= lowThreshold ? StripColor.Low : StripColor.Normal);
    }
}
