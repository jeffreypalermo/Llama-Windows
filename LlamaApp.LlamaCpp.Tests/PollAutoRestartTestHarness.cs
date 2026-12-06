using System.Threading;
using LlamaApp.Llama;

namespace LlamaApp.LlamaCpp.Tests;

internal sealed class PollAutoRestartTestHarness
{
    private readonly TaskCompletionSource _delayEntered =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource _releaseDelay =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _startCalls;

    public void Wire(LlamaManager mgr)
    {
        mgr.AutoRestartTestDelayAsync = async (_, _) =>
        {
            _delayEntered.TrySetResult();
            await _releaseDelay.Task;
        };
        mgr.AutoRestartTestStartServerAsync = _ =>
        {
            Interlocked.Increment(ref _startCalls);
            return Task.FromResult(false);
        };
    }

    public Task WaitUntilDelayWorkerEnteredAsync(TimeSpan timeout)
        => _delayEntered.Task.WaitAsync(timeout);

    public void ReleaseDelay() => _releaseDelay.TrySetResult();

    public int StartCalls => _startCalls;
}
