using System.Runtime.InteropServices;
using GVAKey.Core.Models;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace GVAKey.App.Services;

public sealed class TrayIconService : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(nint hIcon);

    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _itemDe;
    private readonly Forms.ToolStripMenuItem _itemVi;
    private readonly Forms.ToolStripMenuItem _itemEn;
    private Drawing.Icon? _currentIcon;

    public event Action<InputMode>? ModeSelected;
    public event Action? CycleRequested;
    public event Action? OpenMainRequested;
    public event Action? QuickLookupRequested;
    public event Action? CharBarRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        var menu = new Forms.ContextMenuStrip();
        _itemDe = new Forms.ToolStripMenuItem("DE · Deutsch", null, (_, _) => ModeSelected?.Invoke(InputMode.German));
        _itemVi = new Forms.ToolStripMenuItem("VI · Tiếng Việt", null, (_, _) => ModeSelected?.Invoke(InputMode.Vietnamese));
        _itemEn = new Forms.ToolStripMenuItem("EN · English", null, (_, _) => ModeSelected?.Invoke(InputMode.English));

        menu.Items.Add(_itemDe);
        menu.Items.Add(_itemVi);
        menu.Items.Add(_itemEn);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Tra nhanh der/die/das (Ctrl+Alt+D)", null, (_, _) => QuickLookupRequested?.Invoke());
        menu.Items.Add("Thanh ký tự Đức (Ctrl+Alt+K)", null, (_, _) => CharBarRequested?.Invoke());
        menu.Items.Add("Mở GVAKey", null, (_, _) => OpenMainRequested?.Invoke());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Thoát", null, (_, _) => ExitRequested?.Invoke());

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "GVAKey — German · Vietnamese · English",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                CycleRequested?.Invoke();
        };
        _notifyIcon.DoubleClick += (_, _) => OpenMainRequested?.Invoke();

        UpdateMode(InputMode.German);
    }

    public void UpdateMode(InputMode mode)
    {
        _itemDe.Checked = mode == InputMode.German;
        _itemVi.Checked = mode == InputMode.Vietnamese;
        _itemEn.Checked = mode == InputMode.English;

        var oldIcon = _currentIcon;
        _currentIcon = CreateBadgeIcon(mode);
        _notifyIcon.Icon = _currentIcon;
        oldIcon?.Dispose();

        _notifyIcon.Text = mode switch
        {
            InputMode.German => "GVAKey · DE (Deutsch)",
            InputMode.Vietnamese => "GVAKey · VI (Tiếng Việt)",
            _ => "GVAKey · EN (English)"
        };
    }

    private static Drawing.Icon CreateBadgeIcon(InputMode mode)
    {
        (string label, Drawing.Color badgeColor) = mode switch
        {
            InputMode.German => ("DE", Drawing.Color.FromArgb(216, 146, 50)),
            InputMode.Vietnamese => ("VI", Drawing.Color.FromArgb(200, 90, 75)),
            _ => ("EN", Drawing.Color.FromArgb(133, 133, 139))
        };

        using var bmp = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Drawing.Color.Transparent);

            using var path = RoundedRect(new Drawing.Rectangle(1, 1, 30, 30), 7);
            using var bgBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(23, 24, 27));
            using var borderPen = new Drawing.Pen(badgeColor, 2f);
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);

            // Top accent LED line
            using var barBrush = new Drawing.SolidBrush(badgeColor);
            g.FillRectangle(barBrush, 8, 5, 16, 3);

            using var font = new Drawing.Font("Segoe UI", 10.5f, Drawing.FontStyle.Bold, Drawing.GraphicsUnit.Pixel);
            using var textBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(237, 237, 237));
            using var sf = new Drawing.StringFormat
            {
                Alignment = Drawing.StringAlignment.Center,
                LineAlignment = Drawing.StringAlignment.Center
            };
            g.DrawString(label, font, textBrush, new Drawing.RectangleF(0, 10, 32, 18), sf);
        }

        nint hIcon = bmp.GetHicon();
        try
        {
            using var temp = Drawing.Icon.FromHandle(hIcon);
            return (Drawing.Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static Drawing2D.GraphicsPath RoundedRect(Drawing.Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new Drawing2D.GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
