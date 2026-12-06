using System.Diagnostics;
using System.Reflection;
using LlamaApp.Llama;
using Xunit;

namespace LlamaApp.LlamaCpp.Tests;

public sealed class LlamaManagerPollAutoRestartRegressionTests : IDisposable
{
    private readonly string _dir;

    public LlamaManagerPollAutoRestartRegressionTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "llama-poll-restart-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public async Task ApplyPolledStatus_WhenRunningToFailed_MatchingPidFile_SchedulesRestart()
    {
        const int managedPid = 9_999_991;
        var mgr = NewManager();
        mgr.AutoRestartOnUnexpectedExit = true;
        var harness = new PollAutoRestartTestHarness();
        harness.Wire(mgr);
        File.WriteAllText(Path.Combine(_dir, ".llama.pid"), managedPid.ToString());
        SetServerStatus(mgr, LlamaManager.ServerState.Running);
        SetManagedPid(mgr, managedPid);

        InvokeApplyPolledStatus(mgr, LlamaManager.ServerState.Failed);

        await harness.WaitUntilDelayWorkerEnteredAsync(TimeSpan.FromSeconds(10));
        Assert.True(mgr.AutoRestartPending);
        Assert.False(File.Exists(Path.Combine(_dir, ".llama.pid")));
        harness.ReleaseDelay();
        await Task.Delay(200);
        Assert.True(harness.StartCalls >= 1);
    }

    [Fact]
    public async Task ApplyPolledStatus_WhenRunningToFailed_WithExitedSpawnHandle_SchedulesRestart()
    {
        using var exited = TestProcessHelpers.StartExitedChild();
        Assert.True(exited.HasExited);

        var mgr = NewManager();
        mgr.AutoRestartOnUnexpectedExit = true;
        var harness = new PollAutoRestartTestHarness();
        harness.Wire(mgr);
        File.WriteAllText(Path.Combine(_dir, ".llama.pid"), exited.Id.ToString());
        SetServerStatus(mgr, LlamaManager.ServerState.Running);
        SetManagedPid(mgr, exited.Id);
        SetServerProcess(mgr, exited);

        InvokeApplyPolledStatus(mgr, LlamaManager.ServerState.Failed);

        await harness.WaitUntilDelayWorkerEnteredAsync(TimeSpan.FromSeconds(10));
        Assert.True(mgr.AutoRestartPending);
        Assert.False(File.Exists(Path.Combine(_dir, ".llama.pid")));
        harness.ReleaseDelay();
        await Task.Delay(200);
        Assert.True(harness.StartCalls >= 1);
    }

    private static readonly Type Manager = typeof(LlamaManager);

    private LlamaManager NewManager()
        => new(
            2276,
            "127.0.0.1",
            null,
            new UserModelOverrides(Path.Combine(_dir, UserModelOverrides.FileName)),
            _dir,
            startSupervisor: false);

    private static void InvokeApplyPolledStatus(LlamaManager mgr, LlamaManager.ServerState derived)
    {
        var method = Manager.GetMethod(
            "ApplyPolledStatus",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        method.Invoke(mgr, [derived]);
    }

    private static void SetServerStatus(LlamaManager mgr, LlamaManager.ServerState status)
        => Manager.GetProperty(nameof(LlamaManager.ServerStatus))!.SetValue(mgr, status);

    private static void SetManagedPid(LlamaManager mgr, int pid)
    {
        var tailGate = Manager.GetField("_tailGate", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(mgr);
        lock (tailGate!)
        {
            Manager.GetField(
                "_serverManagedPid",
                BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(mgr, pid);
        }
    }

    private static void SetServerProcess(LlamaManager mgr, Process process)
    {
        var tailGate = Manager.GetField("_tailGate", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(mgr);
        lock (tailGate!)
            Manager.GetField(
                "_serverProcess",
                BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(mgr, process);
    }
}