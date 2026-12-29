using System.ComponentModel;
using System.IO;
using System.Net.Http;

namespace SnapAnchor.Services;

internal enum UpdateFailure { Other, AccessDenied, FileBusy, Network, Timeout }

internal static class UpdateOperations
{
    private static readonly int[] RetryDelays = [250, 750, 1500];

    internal static UpdateFailure Classify(Exception error)
    {
        for (Exception? ex = error; ex != null; ex = ex.InnerException)
        {
            if (ex is HttpRequestException or HttpIOException or System.Net.Sockets.SocketException) return UpdateFailure.Network;
            if (ex is TimeoutException or OperationCanceledException) return UpdateFailure.Timeout;
            if (ex is UnauthorizedAccessException) return UpdateFailure.AccessDenied;
            var code = ex switch
            {
                Win32Exception win => win.NativeErrorCode,
                IOException io when (io.HResult & 0xffff0000) == 0x80070000 => io.HResult & 0xffff,
                _ => 0
            };
            if (code == 5) return UpdateFailure.AccessDenied;
            if (code is 32 or 33) return UpdateFailure.FileBusy;
        }
        return UpdateFailure.Other;
    }

    internal static string Describe(Exception error) => Classify(error) switch
    {
        UpdateFailure.AccessDenied => LocalizationService.Current("Windows denied access to an update file or folder. Check your permissions and try again."),
        UpdateFailure.FileBusy => LocalizationService.Current("An update file is in use. Close any program using it and try again."),
        UpdateFailure.Timeout => LocalizationService.Current("The update timed out. Check your connection and try again."),
        UpdateFailure.Network when error is HttpRequestException { StatusCode: { } status } =>
            LocalizationService.Format("The update server returned HTTP {0}. Try again later.", (int)status),
        UpdateFailure.Network => LocalizationService.Current("The update server could not be reached. Check your connection and try again."),
        _ => LocalizationService.Format("The update failed. {0}", error.Message)
    };

    // Retry a single file operation. Never replay prompts, a whole install or a successful process launch.
    internal static async Task<T> RetryAsync<T>(string operation, string path, Func<Task<T>> action,
        CancellationToken token = default)
    {
        for (var attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try { return await action(); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                var kind = Classify(ex);
                var retry = attempt < RetryDelays.Length && kind is UpdateFailure.AccessDenied or UpdateFailure.FileBusy;
                DiagnosticsService.Log(retry ? "update-retry" : "update-failure",
                    $"{operation} | {path} | {kind} | attempt {attempt + 1} | 0x{ex.HResult:X8}", ex);
                if (!retry) throw;
                await Task.Delay(RetryDelays[attempt], token);
            }
        }
    }

    internal static Task FileAsync(string operation, string path, Action action, CancellationToken token = default) =>
        RetryAsync(operation, path, () => { action(); return Task.FromResult(true); }, token);
}
