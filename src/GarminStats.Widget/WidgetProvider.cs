using System.Runtime.InteropServices;
using Microsoft.Windows.Widgets.Providers;

namespace GarminStats.Widget;

[ComVisible(true)]
[ComDefaultInterface(typeof(IWidgetProvider))]
[Guid(WidgetProvider.Clsid)]
public sealed class WidgetProvider : IWidgetProvider
{
    public const string Clsid = "B4E91C27-6A50-4D8F-9E13-7C2A5F8B0D41";
    public const string DefinitionId = "Garmin_Stats_Widget";
    public static readonly TimeSpan RefreshInterval = RefreshDefaults.Interval;

    private static readonly ManualResetEvent EmptyWidgetListEvent = new(false);
    private readonly object _sync = new();
    private readonly Dictionary<string, RunningWidget> _running = new(StringComparer.Ordinal);
    private readonly StatsService _stats = new();
    private readonly System.Threading.Timer _timer;
    private StatsSnapshot _snapshot;

    public WidgetProvider()
    {
        _snapshot = _stats.LoadCachedOrPlaceholder();
        RecoverRunningWidgets();
        _timer = new System.Threading.Timer(_ => _ = RefreshAllAsync(), null, RefreshInterval, RefreshInterval);
        _ = RefreshAllAsync();
        AppUpdateService.StartBackgroundChecks();
    }

    public static ManualResetEvent GetEmptyWidgetListEvent() => EmptyWidgetListEvent;

    public void CreateWidget(WidgetContext widgetContext)
    {
        var widget = Track(widgetContext);
        Push(widget);
        _ = RefreshAllAsync();
    }

    public void DeleteWidget(string widgetId, string customState)
    {
        lock (_sync)
        {
            _running.Remove(widgetId);
            if (_running.Count == 0)
            {
                EmptyWidgetListEvent.Set();
            }
        }
    }

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs)
    {
        if (!string.Equals(actionInvokedArgs.Verb, "refresh", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _ = RefreshAllAsync();
    }

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs)
    {
        RunningWidget? widget;
        lock (_sync)
        {
            _running.TryGetValue(contextChangedArgs.WidgetContext.Id, out widget);
        }

        if (widget is not null)
        {
            Push(widget);
        }
    }

    public void Activate(WidgetContext widgetContext)
    {
        var widget = Track(widgetContext);
        widget.IsActive = true;
        Push(widget);
        _ = RefreshAllAsync();
    }

    public void Deactivate(string widgetId)
    {
        lock (_sync)
        {
            if (_running.TryGetValue(widgetId, out var widget))
            {
                widget.IsActive = false;
            }
        }
    }

    private void RecoverRunningWidgets()
    {
        try
        {
            var infos = WidgetManager.GetDefault().GetWidgetInfos();
            if (infos is null)
            {
                return;
            }

            lock (_sync)
            {
                foreach (var info in infos)
                {
                    var context = info.WidgetContext;
                    _running[context.Id] = new RunningWidget
                    {
                        WidgetId = context.Id,
                        DefinitionId = context.DefinitionId,
                    };
                }

                if (_running.Count == 0)
                {
                    EmptyWidgetListEvent.Set();
                }
                else
                {
                    EmptyWidgetListEvent.Reset();
                }
            }
        }
        catch
        {
            // WidgetManager can throw before the host is ready.
        }
    }

    private RunningWidget Track(WidgetContext context)
    {
        lock (_sync)
        {
            if (!_running.TryGetValue(context.Id, out var widget))
            {
                widget = new RunningWidget
                {
                    WidgetId = context.Id,
                    DefinitionId = context.DefinitionId,
                };
                _running[context.Id] = widget;
            }

            EmptyWidgetListEvent.Reset();
            return widget;
        }
    }

    private async Task RefreshAllAsync()
    {
        try
        {
            var snapshot = await _stats.RefreshAsync().ConfigureAwait(false);
            List<RunningWidget> widgets;
            lock (_sync)
            {
                _snapshot = snapshot;
                widgets = _running.Values.ToList();
            }

            foreach (var widget in widgets)
            {
                Push(widget);
            }
        }
        catch
        {
            // Keep the last rendered card if a refresh fails unexpectedly.
        }
    }

    private void Push(RunningWidget widget)
    {
        StatsSnapshot snapshot;
        lock (_sync)
        {
            snapshot = _snapshot;
        }

        try
        {
            var update = new WidgetUpdateRequestOptions(widget.WidgetId)
            {
                Template = WidgetCardBuilder.TemplateJson,
                Data = WidgetCardBuilder.BuildDataJson(snapshot),
                CustomState = snapshot.FetchedAt.ToUnixTimeSeconds().ToString(),
            };
            WidgetManager.GetDefault().UpdateWidget(update);
        }
        catch
        {
            // Host updates can fail if the widget was unpinned mid-refresh.
        }
    }

    private sealed class RunningWidget
    {
        public string WidgetId { get; init; } = "";
        public string DefinitionId { get; init; } = "";
        public bool IsActive { get; set; }
    }
}
