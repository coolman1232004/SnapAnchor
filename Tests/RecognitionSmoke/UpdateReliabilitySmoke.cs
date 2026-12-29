using SnapAnchor.Services;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using static SnapAnchor.RecognitionSmoke.SmokeAssert;

namespace SnapAnchor.RecognitionSmoke;

internal static class UpdateReliabilitySmoke
{
    internal static async Task RunAsync()
    {
        var root = UpdateService.UpdateRoot();
        Require(root.StartsWith(Path.Combine(Path.GetTempPath(), "snapanchor-smoke-state-"), StringComparison.OrdinalIgnoreCase),
            "updater tests must run outside the user's update cache");
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "locked-package.exe");
        File.WriteAllBytes(path, [1, 2, 3, 4, 5]);
        var expected = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var check = new UpdateCheckResult(true, "test", Version: "3.0.1", Sha256: expected);
        await UpdateService.SavePendingAsync(new PreparedUpdate(check, path));

        // Keep the file locked through the first real File.OpenRead, then release it during backoff.
        Task<PreparedUpdate?> pending;
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            pending = UpdateService.TryLoadPendingAsync(check);
            Require(!pending.IsCompleted, "locked cached package waits for a retry");
        }
        Require((await pending)?.PackagePath == path, "verified cached package resumes without downloading again");
        var log = string.Join("\n", Directory.GetFiles(DiagnosticsService.FolderPath, "*.log").Select(File.ReadAllText));
        Require(log.Contains("verify package | " + path + " | FileBusy | attempt 1"), "log identifies locked file and stage");
        Require(await UpdateService.TryLoadPendingAsync(check with { Sha256 = new string('0', 64) }) is null &&
            !UpdateService.HasPendingUpdate(check), "corrupt pending package rejected");

        var attempts = 0;
        try
        {
            await UpdateOperations.FileAsync("probe", path, () => { attempts++; throw new UnauthorizedAccessException(); });
            throw new InvalidOperationException("persistent denial must propagate");
        }
        catch (UnauthorizedAccessException) { Require(attempts == 4, "initial attempt plus exactly three retries"); }

        using var cancel = new CancellationTokenSource();
        attempts = 0;
        var waiting = UpdateOperations.FileAsync("probe", path, () => { attempts++; throw new Win32Exception(32); }, cancel.Token);
        cancel.Cancel();
        try { await waiting; throw new InvalidOperationException("cancellation ignored"); }
        catch (OperationCanceledException) { Require(attempts == 1, "cancel interrupts backoff"); }

        foreach (var error in new Exception[] { new IOException("unrelated IO"), new InvalidDataException("bad package"),
            new HttpRequestException("HTTP", new UnauthorizedAccessException(), System.Net.HttpStatusCode.Forbidden),
            new Win32Exception(1223) })
        {
            attempts = 0;
            try
            {
                await UpdateOperations.FileAsync("probe", path, () => { attempts++; throw error; });
                throw new InvalidOperationException("failure swallowed");
            }
            catch (Exception ex) when (ReferenceEquals(ex, error)) { Require(attempts == 1, "non-file failures do not retry"); }
        }

        Require(UpdateOperations.Classify(new IOException("replace", new Win32Exception(5))) == UpdateFailure.AccessDenied &&
            UpdateOperations.Classify(new Win32Exception(33)) == UpdateFailure.FileBusy &&
            UpdateOperations.Classify(new TaskCanceledException()) == UpdateFailure.Timeout &&
            UpdateOperations.Describe(new HttpRequestException("HTTP", null, System.Net.HttpStatusCode.Forbidden)).Contains("403"),
            "differentiate network, permission, timeout and sharing failures");

        var finish = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = UpdateWorkflowService.RunExclusiveAsync(() => finish.Task);
        var rejected = 0;
        var second = await UpdateWorkflowService.RunExclusiveAsync(() => throw new InvalidOperationException("duplicate ran"), () => rejected++);
        Require(!second && rejected == 1, "reject overlapping update actions");
        finish.SetResult(false);
        await active;
        try { await UpdateWorkflowService.RunExclusiveAsync(() => Task.FromException<bool>(new IOException())); }
        catch (IOException) { }
        var ran = false;
        await UpdateWorkflowService.RunExclusiveAsync(() => { ran = true; return Task.FromResult(false); });
        Require(ran, "release guard on cancel and failure");

        var manual = new UpdateCheckResult(true, "download", "https://example.invalid/unused", "3.0.1", expected);
        var cached = Path.Combine(root, "SnapAnchor-Setup-3.0.1.exe");
        File.Copy(path, cached);
        Task<PreparedUpdate> preparing;
        using (File.Open(cached, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            preparing = UpdateService.PrepareAsync(manual);
            Require(!preparing.IsCompleted, "existing installer should wait for the lock to clear");
        }
        Require((await preparing).PackagePath == cached && UpdateService.HasPendingUpdate(manual),
            "locked installer resumes, verifies and saves pending state without network access");
        Console.WriteLine("UPDATE RELIABILITY: real file lock recovery, retry limits, cancellation, diagnostic paths, error categories and overlapping checks verified");
    }
}
