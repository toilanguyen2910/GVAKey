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
    private readonly Forms.ContextMenuStrip _contextMenu;
    private readonly Forms.ToolStripMenuItem _itemDe;
    private readonly Forms.ToolStripMenuItem _itemVi;
    private readonly Forms.ToolStripMenuItem _itemEn;
    private readonly Forms.ToolStripMenuItem _itemQuickLookup;
    private readonly Forms.ToolStripMenuItem _itemCharBar;
    private readonly Forms.ToolStripMenuItem _itemOpenMain;
    private readonly Forms.ToolStripMenuItem _itemExit;
    private readonly Forms.Timer _clickTimer;
    private Drawing.Icon? _currentIcon;
    private InputMode _currentMode = InputMode.German;
    private long _lastDoubleClickTick;
    private bool _disposed;

    public event Action<InputMode>? ModeSelected;
    public event Action? CycleRequested;
    public event Action? OpenMainRequested;
    public event Action? QuickLookupRequested;
    public event Action? CharBarRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _contextMenu = new Forms.ContextMenuStrip();
        _itemDe = new Forms.ToolStripMenuItem(LocalizationService.Get("Str_Mode_De"), null, (_, _) => ModeSelected?.Invoke(InputMode.German));
        _itemVi = new Forms.ToolStripMenuItem(LocalizationService.Get("Str_Mode_Vi"), null, (_, _) => ModeSelected?.Invoke(InputMode.Vietnamese));
        _itemEn = new Forms.ToolStripMenuItem(LocalizationService.Get("Str_Mode_En"), null, (_, _) => ModeSelected?.Invoke(InputMode.English));
        _itemQuickLookup = new Forms.ToolStripMenuItem(LocalizationService.Get("Str_Tray_QuickLookup"), null, (_, _) => QuickLookupRequested?.Invoke());
        _itemCharBar = new Forms.ToolStripMenuItem(LocalizationService.Get("Str_Tray_CharBar"), null, (_, _) => CharBarRequested?.Invoke());
        _itemOpenMain = new Forms.ToolStripMenuItem(LocalizationService.Get("Str_Tray_OpenMain"), null, (_, _) => OpenMainRequested?.Invoke());
        _itemExit = new Forms.ToolStripMenuItem(LocalizationService.Get("Str_Tray_Exit"), null, (_, _) => ExitRequested?.Invoke());

        _contextMenu.Items.Add(_itemDe);
        _contextMenu.Items.Add(_itemVi);
        _contextMenu.Items.Add(_itemEn);
        _contextMenu.Items.Add(new Forms.ToolStripSeparator());
        _contextMenu.Items.Add(_itemQuickLookup);
        _contextMenu.Items.Add(_itemCharBar);
        _contextMenu.Items.Add(_itemOpenMain);
        _contextMenu.Items.Add(new Forms.ToolStripSeparator());
        _contextMenu.Items.Add(_itemExit);

        _clickTimer = new Forms.Timer
        {
            Interval = Math.Max(150, Forms.SystemInformation.DoubleClickTime)
        };
        _clickTimer.Tick += (_, _) =>
        {
            _clickTimer.Stop();
            if (!_disposed)
                CycleRequested?.Invoke();
        };

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "GVAKey — German · Vietnamese · English",
            ContextMenuStrip = _contextMenu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (_disposed || e.Button != Forms.MouseButtons.Left)
                return;

            // Ignore the trailing MouseClick WinForms raises right after DoubleClick.
            if (Environment.TickCount64 - _lastDoubleClickTick < Forms.SystemInformation.DoubleClickTime)
                return;

            _clickTimer.Stop();
            _clickTimer.Start();
        };

        _notifyIcon.DoubleClick += (_, _) =>
        {
            if (_disposed)
                return;

            _clickTimer.Stop();
            _lastDoubleClickTick = Environment.TickCount64;
            OpenMainRequested?.Invoke();
        };

        LocalizationService.LanguageChanged += RefreshLocalization;
        UpdateMode(InputMode.German);
    }

    public void RefreshLocalization()
    {
        if (_disposed)
            return;

        _itemDe.Text = LocalizationService.Get("Str_Mode_De");
        _itemVi.Text = LocalizationService.Get("Str_Mode_Vi");
        _itemEn.Text = LocalizationService.Get("Str_Mode_En");
        _itemQuickLookup.Text = LocalizationService.Get("Str_Tray_QuickLookup");
        _itemCharBar.Text = LocalizationService.Get("Str_Tray_CharBar");
        _itemOpenMain.Text = LocalizationService.Get("Str_Tray_OpenMain");
        _itemExit.Text = LocalizationService.Get("Str_Tray_Exit");
        UpdateTooltipText(_currentMode);
    }

    public void UpdateMode(InputMode mode)
    {
        if (_disposed)
            return;

        _currentMode = mode;
        _itemDe.Checked = mode == InputMode.German;
        _itemVi.Checked = mode == InputMode.Vietnamese;
        _itemEn.Checked = mode == InputMode.English;

        var oldIcon = _currentIcon;
        _currentIcon = CreateBadgeIcon(mode);
        _notifyIcon.Icon = _currentIcon;
        oldIcon?.Dispose();

        UpdateTooltipText(mode);
    }

    private void UpdateTooltipText(InputMode mode)
    {
        _notifyIcon.Text = mode switch
        {
            InputMode.German => LocalizationService.Get("Str_Tray_TooltipDe"),
            InputMode.Vietnamese => LocalizationService.Get("Str_Tray_TooltipVi"),
            _ => LocalizationService.Get("Str_Tray_TooltipEn")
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
        if (_disposed)
            return;
        _disposed = true;
        LocalizationService.LanguageChanged -= RefreshLocalization;

        _clickTimer.Stop();
        _clickTimer.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip = null;
        _contextMenu.Dispose();
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
        _currentIcon = null;
    }
}
