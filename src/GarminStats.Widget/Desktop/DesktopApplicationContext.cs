using GarminStats;
using Windows.ApplicationModel;

namespace GarminStats.Widget.Desktop;

internal sealed class DesktopApplicationContext : ApplicationContext
{
    public const string StartupTaskId = "GarminStatsDesktopStartup";
    public const string MutexName = @"Local\Nick.GarminStats.Desktop";
    public const string ShowEventName = @"Local\Nick.GarminStats.Desktop.Show";

    private readonly StatsService _stats = new();
    private readonly DesktopCardSettings _settings;
    private readonly string _settingsPath;
    private readonly DesktopCardForm _form;
    private readonly NotifyIcon _tray;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly EventWaitHandle _showEvent;
    private readonly CancellationTokenSource _showWait = new();
    private readonly ToolStripMenuItem _lockItem;
    private readonly ToolStripMenuItem _startupItem;

    public DesktopApplicationContext()
    {
        var dataDirectory = ApiKeyStore.DefaultDataDirectory();
        _settingsPath = DesktopCardSettings.DefaultPath(dataDirectory);
        _settings = DesktopCardSettings.Load(_settingsPath);
        _form = new DesktopCardForm(_settings, _settingsPath);
        _form.Bind(DesktopCardModel.FromSnapshot(_stats.LoadCachedOrPlaceholder()));

        _lockItem = new ToolStripMenuItem("Lock position") { Checked = _settings.Locked, CheckOnClick = true };
        _startupItem = new ToolStripMenuItem("Start with Windows") { Checked = _settings.StartWithWindows, CheckOnClick = true };
        _lockItem.CheckedChanged += (_, _) => _form.PositionLocked = _lockItem.Checked;
        _startupItem.CheckedChanged += async (_, _) => await SetStartupAsync(_startupItem.Checked);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Refresh", null, async (_, _) => await RefreshAsync());
        menu.Items.Add(_lockItem);
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => ExitThread());
        _form.ContextMenuStrip = menu;

        _tray = new NotifyIcon
        {
            Text = "Garmin Stats",
            Icon = LoadTrayIcon(),
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) => _form.ShowCard();

        _timer = new System.Windows.Forms.Timer { Interval = (int)RefreshDefaults.Interval.TotalMilliseconds };
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _ = Task.Run(WaitForShowRequests);

        _form.ShowCard();
        _ = RefreshAsync();
        _ = EnsureStartupDefaultAsync();
        AppUpdateService.StartBackgroundChecks();
    }

    protected override void ExitThreadCore()
    {
        _timer.Stop();
        _tray.Visible = false;
        _showWait.Cancel();
        _showEvent.Set();
        _form.Close();
        _tray.Dispose();
        _showEvent.Dispose();
        _showWait.Dispose();
        base.ExitThreadCore();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var snapshot = await _stats.RefreshAsync().ConfigureAwait(true);
            _form.Bind(DesktopCardModel.FromSnapshot(snapshot));
        }
        catch
        {
            // Keep the last rendered card if a refresh fails unexpectedly.
        }
    }

    private async Task EnsureStartupDefaultAsync()
    {
        if (!_settings.StartWithWindows)
        {
            _startupItem.Checked = false;
            return;
        }

        await SetStartupAsync(true);
    }

    private async Task SetStartupAsync(bool enabled)
    {
        _settings.StartWithWindows = enabled;
        _settings.Save(_settingsPath);

        try
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            if (enabled)
            {
                if (task.State is StartupTaskState.Disabled)
                {
                    var state = await task.RequestEnableAsync();
                    _startupItem.Checked = state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
                    _settings.StartWithWindows = _startupItem.Checked;
                    _settings.Save(_settingsPath);
                }
            }
            else if (task.State is StartupTaskState.Enabled)
            {
                task.Disable();
            }
        }
        catch
        {
            // Unpackaged local runs cannot talk to the packaged StartupTask.
        }
    }

    private void WaitForShowRequests()
    {
        while (!_showWait.IsCancellationRequested)
        {
            _showEvent.WaitOne();
            if (_showWait.IsCancellationRequested)
            {
                return;
            }

            try
            {
                _form.BeginInvoke(_form.ShowCard);
            }
            catch
            {
                return;
            }
        }
    }

    private static Icon LoadTrayIcon()
    {
        var png = Path.Combine(AppContext.BaseDirectory, "Assets", "Square44x44Logo.png");
        if (File.Exists(png))
        {
            using var bitmap = new Bitmap(png);
            return Icon.FromHandle(bitmap.GetHicon());
        }

        return SystemIcons.Application;
    }
}
