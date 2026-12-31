using GarminStats;
using Microsoft.Win32;

namespace GarminStats.Widget.Desktop;

internal sealed class DesktopCardForm : Form
{
    private readonly Label _title = CreateLabel(11, FontStyle.Bold);
    private readonly Label _activityType = CreateLabel(16, FontStyle.Bold);
    private readonly Label _activityWhen = CreateLabel(9, FontStyle.Regular, subtle: true);
    private readonly Label _activitySummary = CreateLabel(9, FontStyle.Regular);
    private readonly Label _stepsCaption = CreateLabel(8, FontStyle.Regular, subtle: true);
    private readonly Label _stepsValue = CreateLabel(11, FontStyle.Bold);
    private readonly Label _hrCaption = CreateLabel(8, FontStyle.Regular, subtle: true);
    private readonly Label _hrValue = CreateLabel(11, FontStyle.Bold);
    private readonly Label _recovery = CreateLabel(9, FontStyle.Regular, subtle: true);
    private readonly Label _status = CreateLabel(8, FontStyle.Regular, subtle: true);
    private readonly Label _message = CreateLabel(9, FontStyle.Regular);
    private readonly DesktopCardSettings _settings;
    private readonly string _settingsPath;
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
        Width = 340;
        Height = 292;
        DoubleBuffered = true;
        Padding = new Padding(18);
        Font = new Font("Segoe UI", 9f);

        _stepsCaption.Text = "Steps";
        _hrCaption.Text = "Resting HR";

        Controls.Add(_title);
        Controls.Add(_activityType);
        Controls.Add(_activityWhen);
        Controls.Add(_activitySummary);
        Controls.Add(_stepsCaption);
        Controls.Add(_stepsValue);
        Controls.Add(_hrCaption);
        Controls.Add(_hrValue);
        Controls.Add(_recovery);
        Controls.Add(_message);
        Controls.Add(_status);

        foreach (Control control in Controls)
        {
            control.MouseDown += OnDragMouseDown;
            control.MouseMove += OnDragMouseMove;
            control.MouseUp += OnDragMouseUp;
        }

        MouseDown += OnDragMouseDown;
        MouseMove += OnDragMouseMove;
        MouseUp += OnDragMouseUp;
        Load += (_, _) =>
        {
            ApplyTheme();
            PlaceOnScreen();
            NativeMethods.ApplyRoundedCorners(Handle);
            NativeMethods.SendToDesktopLayer(Handle);
        };
        LocationChanged += (_, _) => SavePosition();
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
        _title.Text = model.Title;
        if (model.MissingKey)
        {
            _activityType.Text = "Add your Garmin key";
            _activityWhen.Text = "";
            _activitySummary.Text = "";
            _message.Text = model.MissingKeyMessage;
            _message.Visible = true;
            _stepsCaption.Visible = false;
            _stepsValue.Visible = false;
            _hrCaption.Visible = false;
            _hrValue.Visible = false;
            _recovery.Visible = false;
        }
        else
        {
            _activityType.Text = model.ActivityType;
            _activityWhen.Text = model.ActivityWhen;
            _activitySummary.Text = model.ActivitySummary;
            _message.Visible = model.HasError;
            _message.Text = model.ErrorMessage;
            _stepsCaption.Visible = true;
            _stepsValue.Visible = true;
            _hrCaption.Visible = true;
            _hrValue.Visible = true;
            _stepsValue.Text = model.StepsLine;
            _hrValue.Text = model.RestingHr;
            _recovery.Visible = model.HasRecovery;
            _recovery.Text = model.RecoveryLine;
        }

        _status.Text = model.UpdatedLine;
        LayoutCard();
        ApplyTheme();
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
        NativeMethods.ApplyRoundedCorners(Handle);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        base.Dispose(disposing);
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

    private void LayoutCard()
    {
        var x = 18;
        var width = ClientSize.Width - 36;
        _title.SetBounds(x, 16, width, 22);
        _activityType.SetBounds(x, 44, width, 28);
        _activityWhen.SetBounds(x, 74, width, 20);
        _activitySummary.SetBounds(x, 96, width, 36);
        _stepsCaption.SetBounds(x, 140, 140, 16);
        _stepsValue.SetBounds(x, 156, 140, 22);
        _hrCaption.SetBounds(x + 160, 140, 140, 16);
        _hrValue.SetBounds(x + 160, 156, 140, 22);
        _recovery.SetBounds(x, 188, width, 22);
        _message.SetBounds(x, 214, width, 40);
        _status.SetBounds(x, 258, width, 18);
    }

    private void ApplyTheme()
    {
        _lightTheme = IsLightTheme();
        BackColor = _lightTheme ? Color.FromArgb(243, 243, 243) : Color.FromArgb(32, 32, 32);
        var text = _lightTheme ? Color.FromArgb(26, 26, 26) : Color.White;
        var subtle = _lightTheme ? Color.FromArgb(96, 96, 96) : Color.FromArgb(180, 180, 180);
        var warning = _lightTheme ? Color.FromArgb(157, 93, 0) : Color.FromArgb(255, 185, 0);

        foreach (Control control in Controls)
        {
            control.BackColor = BackColor;
            control.ForeColor = text;
        }

        _activityWhen.ForeColor = subtle;
        _stepsCaption.ForeColor = subtle;
        _hrCaption.ForeColor = subtle;
        _recovery.ForeColor = subtle;
        _status.ForeColor = subtle;
        _message.ForeColor = warning;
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
        var screen = sender is Control control ? control.PointToScreen(e.Location) : PointToScreen(e.Location);
        _dragOffset = new Point(screen.X - Left, screen.Y - Top);
    }

    private void OnDragMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        var screen = sender is Control control ? control.PointToScreen(e.Location) : PointToScreen(e.Location);
        Location = new Point(screen.X - _dragOffset.X, screen.Y - _dragOffset.Y);
    }

    private void OnDragMouseUp(object? sender, MouseEventArgs e)
    {
        _dragging = false;
        SavePosition();
        NativeMethods.SendToDesktopLayer(Handle);
    }

    private static bool IsLightTheme()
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

    private static Label CreateLabel(float size, FontStyle style, bool subtle = false) =>
        new()
        {
            AutoSize = false,
            Font = new Font("Segoe UI", size, style),
            ForeColor = subtle ? Color.Gray : Color.White,
        };
}
