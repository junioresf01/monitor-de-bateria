using System.Drawing;

namespace MonitorBateria.Ui;

public static class TaskbarGeometry
{
    public const int Gap = 4;

    /// <summary>Faixa terminando logo à esquerda da área da bandeja, centralizada na altura da barra.</summary>
    public static Rectangle ComputeStripBounds(Rectangle taskbar, Rectangle trayArea, Size strip) =>
        new(trayArea.Left - Gap - strip.Width,
            taskbar.Top + (taskbar.Height - strip.Height) / 2,
            strip.Width, strip.Height);
}
