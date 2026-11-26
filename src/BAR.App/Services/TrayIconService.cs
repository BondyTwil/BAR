using System;
using System.Runtime.InteropServices;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace BAR.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Drawing.Icon _icon;
    private readonly nint _hIcon;
    private bool _balloonShown;
    private bool _disposed;

    public event EventHandler? OpenRequested;
    public event EventHandler? DisconnectAllRequested;
    public event EventHandler? ExitRequested;

    public TrayIconService()
    {
        (_icon, _hIcon) = CreateTrayIcon();

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open BAR", null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Disconnect all", null, (_, _) => DisconnectAllRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "BAR",
            Visible = true,
            ContextMenuStrip = menu
        };

        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    public void ShowMinimizedBalloonOnce()
    {
        if (_disposed || _balloonShown)
        {
            return;
        }

        _balloonShown = true;
        _notifyIcon.ShowBalloonTip(
            2000,
            "BAR",
            "Running in the background. Double-click the tray icon to reopen.",
            Forms.ToolTipIcon.None);
    }

    private static (Drawing.Icon Icon, nint Handle) CreateTrayIcon()
    {
        try
        {
            var resourceInfo = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/bar.ico", UriKind.Absolute));
            if (resourceInfo?.Stream != null)
            {
                using var stream = resourceInfo.Stream;
                return (new Drawing.Icon(stream, 32, 32), 0);
            }
        }
        catch
        {
            // Fall back to programmatic icon if resource load fails
        }

        using var bitmap = new Drawing.Bitmap(32, 32);
        using var g = Drawing.Graphics.FromImage(bitmap);
        g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Drawing.Color.Transparent);

        using var bgBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(24, 24, 27));
        using var borderPen = new Drawing.Pen(Drawing.Color.FromArgb(90, 244, 244, 245), 1.5f);
        g.FillEllipse(bgBrush, 2, 2, 28, 28);
        g.DrawEllipse(borderPen, 2, 2, 28, 28);

        using var wavePen = new Drawing.Pen(Drawing.Color.FromArgb(244, 244, 245), 2.2f)
        {
            StartCap = Drawing2D.LineCap.Round,
            EndCap = Drawing2D.LineCap.Round
        };

        // Crisp receiver dot + two signal arcs
        using var dotBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(52, 211, 153));
        g.FillEllipse(dotBrush, 9, 13, 6, 6);
        g.DrawArc(wavePen, 10, 9, 13, 14, -55, 110);
        g.DrawArc(wavePen, 7, 6, 19, 20, -50, 100);

        var hIcon = bitmap.GetHicon();
        var icon = Drawing.Icon.FromHandle(hIcon);
        return (icon, hIcon);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(nint hIcon);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
        if (_hIcon != 0)
        {
            DestroyIcon(_hIcon);
        }
    }
}
