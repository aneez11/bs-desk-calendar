using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Windows.Widgets.Providers;

namespace BSCalendar.WidgetProvider;

/// <summary>
/// Windows 11 Widgets-board provider (Windows App SDK 1.8,
/// <see cref="IWidgetProvider"/>). Card content comes entirely from
/// <see cref="CardBuilder"/>, which calls <c>BSCalendar.Core</c> — no
/// conversion logic lives here. COM callbacks may arrive off the UI
/// thread, so widget state is a <see cref="ConcurrentDictionary{TKey,TValue}"/>
/// and every update is guarded: a failed conversion or a concurrently
/// deleted widget must never crash the COM server.
/// </summary>
[ComVisible(true)]
[Guid("6E3B4A12-1111-4B2A-9A1B-0000000000A1")]
[ClassInterface(ClassInterfaceType.None)]
[ComDefaultInterface(typeof(IWidgetProvider))]
public sealed class BSWidgetProvider : IWidgetProvider
{
    private readonly ConcurrentDictionary<string, WidgetContext> _widgets = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public void CreateWidget(WidgetContext widgetContext)
    {
        ArgumentNullException.ThrowIfNull(widgetContext);
        _widgets[widgetContext.Id] = widgetContext;
        UpdateWidget(widgetContext.Id);
    }

    /// <inheritdoc />
    public void Activate(WidgetContext widgetContext)
    {
        ArgumentNullException.ThrowIfNull(widgetContext);
        _widgets[widgetContext.Id] = widgetContext;
        UpdateWidget(widgetContext.Id);
    }

    /// <inheritdoc />
    public void Deactivate(string widgetId) => _widgets.TryRemove(widgetId, out _);

    /// <inheritdoc />
    public void DeleteWidget(string widgetId, string customState) => _widgets.TryRemove(widgetId, out _);

    /// <inheritdoc />
    public void OnActionInvoked(WidgetActionInvokedArgs actionContext)
    {
        // Any action (e.g. the card's refresh verb) re-renders the card.
        // Rehydrate-on-miss: after a Widgets-host restart our dictionary is
        // empty until Activate fires, so never no-op on an unknown id.
        var ctx = actionContext?.WidgetContext;
        if (ctx is null) return;
        _widgets[ctx.Id] = ctx;
        UpdateWidget(ctx.Id);
    }

    /// <inheritdoc />
    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedContext)
    {
        var ctx = contextChangedContext?.WidgetContext;
        if (ctx is null) return;
        _widgets[ctx.Id] = ctx;
        UpdateWidget(ctx.Id);
    }

    private void UpdateWidget(string widgetId)
    {
        try
        {
            string cardJson = CardBuilder.BuildCardJson(DateTime.Today);
            var options = new WidgetUpdateRequestOptions(widgetId) { Template = cardJson };
            WidgetManager.GetDefault()?.UpdateWidget(options);
        }
        catch (Exception ex)
        {
            // Conversion range errors and deleted-widget races land here;
            // log instead of crashing the provider process.
            Log($"UpdateWidget({widgetId}) failed: {ex}");
        }
    }

    private static void Log(string message)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BSCalendar");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "widgetprovider.log"),
                $"{DateTime.Now:O} {message}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never throw into a COM callback.
        }
    }
}
