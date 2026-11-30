using Microsoft.UI.Dispatching;

namespace Repair.Frontend.Abstraction;

public interface IUiDispatcher
{
    bool TryEnqueue(Action action);

    Task Enqueue(Action action);
}

public sealed class UiDispatcher(DispatcherQueue dispatcherQueue) : IUiDispatcher
{
    public bool TryEnqueue(Action action)
    {
        return dispatcherQueue.TryEnqueue(() => action());
    }

    public Task Enqueue(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        if (!TryEnqueue(() => ExecuteAction(action, completion)))
        {
            completion.TrySetException(new InvalidOperationException("Failed to enqueue action on the UI dispatcher."));
        }

        return completion.Task;
    }

    private void ExecuteAction(Action action, TaskCompletionSource completion)
    {
        try
        {
            action();
            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    }
}
