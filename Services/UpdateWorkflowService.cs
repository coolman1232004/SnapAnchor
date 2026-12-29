using SnapAnchor.Windows;
using System.ComponentModel;
using System.Windows;

namespace SnapAnchor.Services;

internal static class UpdateWorkflowService
{
    private static int _running;

    // A successful handoff stays locked until this application exits.
    internal static async Task<bool> RunExclusiveAsync(Func<Task<bool>> action, Action? busy = null)
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            busy?.Invoke();
            return false;
        }
        var launched = false;
        try
        {
            launched = await action();
            return launched;
        }
        finally { if (!launched) Interlocked.Exchange(ref _running, 0); }
    }

    internal static Task<bool> CheckAndRunAsync(Window owner, string? feedUrl, bool automatic) =>
        RunExclusiveAsync(async () =>
        {
            var update = await UpdateService.CheckAsync(feedUrl);
            UpdateCheckScheduleService.MarkChecked(DateTimeOffset.UtcNow);
            if (!update.UpdateAvailable || string.IsNullOrWhiteSpace(update.DownloadUrl))
            {
                if (!automatic)
                    MessageBox.Show(owner, update.Message, LocalizationService.Current("SnapAnchor update"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
            if (!automatic) return await RunAvailableCoreAsync(owner, update);
            if (owner is MainWindow dashboard) dashboard.NotifyUpdateAvailable(update);
            return false;
        }, automatic ? null : () => ShowBusy(owner));

    internal static Task<bool> RunAvailableAsync(Window owner, UpdateCheckResult update) =>
        RunExclusiveAsync(() => RunAvailableCoreAsync(owner, update), () => ShowBusy(owner));

    private static void ShowBusy(Window owner) =>
        MessageBox.Show(owner, LocalizationService.Current("An update is already in progress. Please wait for it to finish."),
            LocalizationService.Current("SnapAnchor update"), MessageBoxButton.OK, MessageBoxImage.Information);

    internal static void ShowFailure(Window owner, Exception ex)
    {
        DiagnosticsService.Log("manual-update", UpdateOperations.Classify(ex).ToString(), ex);
        if (ex is Win32Exception { NativeErrorCode: 1223 }) return; // User declined the Windows prompt.
        MessageBox.Show(owner, UpdateOperations.Describe(ex) + Environment.NewLine + Environment.NewLine +
            LocalizationService.Format("Diagnostic logs are in {0}", DiagnosticsService.FolderPath),
            LocalizationService.Current("SnapAnchor update"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static async Task<bool> RunAvailableCoreAsync(Window owner, UpdateCheckResult update)
    {
        var prepared = await UpdateService.TryLoadPendingAsync(update);
        if (prepared is null)
        {
            if (!UpdateAvailableWindow.Ask(owner, update)) return false;
            prepared = UpdateProgressWindow.Run(owner, update);
            if (prepared is null) return false;
        }

        // Preparation already persisted the pending update, including when the user chooses Later.
        if (UpdateReadyWindow.Ask(owner, prepared) != UpdateReadyDecision.ApplyNow) return false;
        return await UpdateService.LaunchPreparedAsync(prepared);
    }
}
