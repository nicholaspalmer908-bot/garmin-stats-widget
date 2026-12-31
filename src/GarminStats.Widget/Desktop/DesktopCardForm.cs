using System.Drawing.Drawing2D;
using GarminStats;
using Microsoft.Win32;

namespace GarminStats.Widget.Desktop;

internal sealed class DesktopCardForm : Form
{
    private readonly DesktopCardSettings _settings;
    private readonly string _settingsPath;
    private DesktopCardModel _model = DesktopCardModel.FromSnapshot(new StatsSnapshot());
    private Point _dragOffset;
    private bool _dragging;
    private bool _lightTheme;

    public DesktopCardForm(DesktopCardSettings settings, string settingsPath)
    {
        _settings = settings;
        _settingsPath = settingsPath;
        Text = "Garmin Stats";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        ApplySize();
        MouseDown += OnDragMouseDown;
        MouseMove += OnDragMouseMove;
        MouseUp += OnDragMouseUp;
        Load += (_, _) =>
        {
            ApplyTheme();
            PlaceOnScreen();
            ApplyRoundedRegion();
            NativeMethods.ApplyRoundedCorners(Handle);
            NativeMethods.ApplyMica(Handle, _lightTheme);
            NativeMethods.SendToDesktopLayer(Handle);
        };
        LocationChanged += (_, _) => SavePosition();
        DpiChanged += (_, _) =>
        {
            ApplySize();
            ApplyRoundedRegion();
            Invalidate();
        };
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public bool PositionLocked
    {
        get => _settings.Locked;
        set
        {
            _settings.Locked = value;
            _settings.Save(_settingsPath);
        }
    }

    public void Bind(DesktopCardModel model)
    {
        _model = model;
        Invalidate();
    }

    public void ShowCard()
    {
        Show();
        NativeMethods.SendToDesktopLayer(Handle);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WsExToolwindow;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplySize();
        NativeMethods.ApplyRoundedCorners(Handle);
        NativeMethods.ApplyMica(Handle, _lightTheme);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        DesktopCardPainter.Paint(e.Graphics, ClientRectangle, _model, DesktopCardTheme.For(_lightTheme), DeviceDpi);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        base.Dispose(disposing);
    }

    private void ApplySize()
    {
        var size = DesktopCardPainter.Measure(IsHandleCreated ? DeviceDpi : 96);
        Size = size;
        MinimumSize = size;
        MaximumSize = size;
    }

    private void ApplyRoundedRegion()
    {
        var radius = Math.Max(12, (int)Math.Round(18 * (DeviceDpi / 96f)));
        using var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(0, 0, d, d, 180, 90);
        path.AddArc(Width - d, 0, d, d, 270, 90);
        path.AddArc(Width - d, Height - d, d, d, 0, 90);
        path.AddArc(0, Height - d, d, d, 90, 90);
        path.CloseFigure();
        Region = new Region(path);
    }

    private void PlaceOnScreen()
    {
        var screen = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        var point = _settings.ResolvePosition(screen.Width, screen.Height, Width, Height);
        Location = new Point(screen.Left + point.X, screen.Top + point.Y);
    }

    private void SavePosition()
    {
        if (!IsHandleCreated || WindowState != FormWindowState.Normal)
        {
            return;
        }

        _settings.X = Location.X;
        _settings.Y = Location.Y;
        _settings.Save(_settingsPath);
    }

    private void ApplyTheme()
    {
        _lightTheme = IsLightTheme();
        BackColor = DesktopCardTheme.For(_lightTheme).Background;
        if (IsHandleCreated)
        {
            NativeMethods.ApplyMica(Handle, _lightTheme);
        }

        Invalidate();
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle)
        {
            BeginInvoke(ApplyTheme);
        }
    }

    private void OnDragMouseDown(object? sender, MouseEventArgs e)
    {
        if (_settings.Locked || e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragging = true;
        _dragOffset = new Point(e.X, e.Y);
    }

    private void OnDragMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        Location = new Point(Left + e.X - _dragOffset.X, Top + e.Y - _dragOffset.Y);
    }

    private void OnDragMouseUp(object? sender, MouseEventArgs e)
    {
        _dragging = false;
        SavePosition();
        NativeMethods.SendToDesktopLayer(Handle);
    }

    internal static bool IsLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
        }
        catch
        {
            return false;
        }
    }
}
