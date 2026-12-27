using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using MonitorBateria.Core;

namespace MonitorBateria.Ui;

/// <summary>Faixa transparente sobre a barra de tarefas, à esquerda da seta da bandeja.</summary>
public sealed class StripForm : Form
{
    private const string MouseGlyph = "", HeadsetGlyph = "";
    private static readonly Color NormalColor = Color.FromArgb(0xFF, 0xFF, 0xFF);
    private static readonly Color LowColor = Color.FromArgb(0xFF, 0x4D, 0x4D);
    private static readonly Color UnavailableColor = Color.FromArgb(0x8A, 0x8A, 0x8A);

    private static readonly DeviceDisplay NoReading = new("--", StripColor.Unavailable);
    // null = aparelho escondido pela configuração.
    private DeviceDisplay? _mouse;
    private DeviceDisplay? _headset;
    private readonly System.Windows.Forms.Timer _placementTimer = new() { Interval = 2000 };
    private readonly ToolStripMenuItem _startupItem = new("Iniciar com o Windows") { CheckOnClick = true };
    private readonly ContextMenuStrip _menu = new();

    public event EventHandler? ExitRequested;
    public event EventHandler<bool>? StartupToggled;
    public event EventHandler? OpenLogRequested;
    /// <summary>Disparado só depois que o usuário confirma com "Sim".</summary>
    public event EventHandler? UninstallRequested;

    private const string UninstallQuestion =
        "Remover o início com o Windows, as configurações e o registro do Monitor de Bateria? O arquivo .exe fica; apague-o depois.";

    private void ConfirmUninstall()
    {
        var answer = MessageBox.Show(UninstallQuestion, "Monitor de Bateria", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer == DialogResult.Yes) UninstallRequested?.Invoke(this, EventArgs.Empty);
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool StartupChecked
    {
        get => _startupItem.Checked;
        set => _startupItem.Checked = value;
    }

    public StripForm(bool showMouse = true, bool showHeadset = true)
    {
        _mouse = showMouse ? NoReading : null;
        _headset = showHeadset ? NoReading : null;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        _startupItem.CheckedChanged += (_, _) => StartupToggled?.Invoke(this, _startupItem.Checked);
        _menu.Items.Add(_startupItem);
        _menu.Items.Add("Abrir log", null, (_, _) => OpenLogRequested?.Invoke(this, EventArgs.Empty));
        _menu.Items.Add("Desinstalar", null, (_, _) => SafeUi.Try(ConfirmUninstall));
        _menu.Items.Add("Sair", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));
        _placementTimer.Tick += (_, _) => Place();
        _placementTimer.Start();
    }

    private int _infoItems;

    /// <summary>
    /// Troca as linhas de estimativa no topo do menu (cinza, não clicáveis), seguidas de um separador.
    /// Só aparecem ao clicar com o botão direito.
    /// </summary>
    public void SetInfoLines(IReadOnlyList<string> lines) => SafeUi.Try(() =>
    {
        _menu.SuspendLayout();
        for (; _infoItems > 0; _infoItems--)
        {
            var old = _menu.Items[0];
            _menu.Items.RemoveAt(0);
            old.Dispose();
        }
        if (lines.Count > 0)
        {
            _menu.Items.Insert(0, new ToolStripSeparator());
            for (int i = lines.Count - 1; i >= 0; i--)
                _menu.Items.Insert(0, new ToolStripMenuItem(lines[i]) { Enabled = false });
            _infoItems = lines.Count + 1;
        }
        _menu.ResumeLayout();
    });

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW
                        | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Place();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right) _menu.Show(Cursor.Position);
    }

    public void UpdateDisplay(DeviceDisplay? mouse, DeviceDisplay? headset)
    {
        _mouse = mouse;
        _headset = headset;
        Place();
    }

    /// <summary>Reposiciona, redesenha e reafirma o topo; some se não achar a barra ou houver tela cheia.</summary>
    private void Place() => SafeUi.Try(PlaceCore);

    private void PlaceCore()
    {
        var bar = NativeMethods.FindTaskbar();
        if (bar is null || NativeMethods.IsFullscreenAppRunning() || (_mouse is null && _headset is null))
        {
            if (Visible) Hide();
            return;
        }
        if (!Visible) Show();

        using var bmp = Render(DeviceDpi / 96f);
        var bounds = TaskbarGeometry.ComputeStripBounds(bar.Value.Taskbar, bar.Value.Tray, bmp.Size);
        NativeMethods.PaintLayered(Handle, bmp, bounds.Location);
        NativeMethods.BringToTop(Handle);
    }

    private Bitmap Render(float scale)
    {
        using var glyphFont = new Font("Segoe Fluent Icons", 11f * scale, FontStyle.Regular, GraphicsUnit.Point);
        using var textFont = new Font("Segoe UI Semibold", 9f * scale, FontStyle.Regular, GraphicsUnit.Point);
        var parts = new List<(string Text, Font Font, Color Color)>();
        if (_mouse is { } m)
        {
            parts.Add((MouseGlyph, glyphFont, ColorOf(m.Color)));
            parts.Add((" " + m.Text + (_headset is null ? "" : "   "), textFont, ColorOf(m.Color)));
        }
        if (_headset is { } h)
        {
            parts.Add((HeadsetGlyph, glyphFont, ColorOf(h.Color)));
            parts.Add((" " + h.Text, textFont, ColorOf(h.Color)));
        }

        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        var sizes = parts.Select(p => TextRenderer.MeasureText(p.Text, p.Font, Size.Empty, flags)).ToArray();
        int pad = (int)(4 * scale);
        int height = (int)(24 * scale);
        var bmp = new Bitmap(sizes.Sum(s => s.Width) + 2 * pad, height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);

        using var g = Graphics.FromImage(bmp);
        // Alfa 1: invisível sobre a barra, mas mantém a faixa inteira clicável (botão direito).
        g.Clear(Color.FromArgb(1, 0, 0, 0));
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = pad;
        for (int i = 0; i < parts.Count; i++)
        {
            using var brush = new SolidBrush(parts[i].Color);
            float y = (height - parts[i].Font.GetHeight(g)) / 2f;
            g.DrawString(parts[i].Text, parts[i].Font, brush, x, y, StringFormat.GenericTypographic);
            x += sizes[i].Width;
        }
        return bmp;
    }

    private static Color ColorOf(StripColor c) => c switch
    {
        StripColor.Low => LowColor,
        StripColor.Unavailable => UnavailableColor,
        _ => NormalColor,
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _placementTimer.Dispose();
            _menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
