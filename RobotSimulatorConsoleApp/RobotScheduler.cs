using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace RobotSimulatorConsoleApp;

// RobotScheduler: administra la recepcion y ejecucion de RobotTask.
// KISS: canales separados para movimiento y monitoreo; movimientos seriales, monitoreo paralelo limitado.
public class RobotScheduler
{
    private static readonly UnboundedChannelOptions InboundOptions = new() { SingleReader = true, SingleWriter = false };
    private static readonly UnboundedChannelOptions SingleReaderOptions = new() { SingleReader = true };

    private readonly Channel<RobotTask> _inbound = Channel.CreateUnbounded<RobotTask>(InboundOptions);
    private readonly Channel<RobotTask> _movementChannel = Channel.CreateUnbounded<RobotTask>(SingleReaderOptions);
    private readonly Channel<RobotTask> _monitoringChannel = Channel.CreateUnbounded<RobotTask>(SingleReaderOptions);
    private readonly SemaphoreSlim _movementSemaphore = new(1, 1);
    private readonly SemaphoreSlim _monitoringSemaphore = new(4, 4);
    private readonly ConcurrentBag<Task> _monitoringWorkers = new();

    private Task? _distributorTask;
    private Task? _movementProcessorTask;
    private Task? _monitoringDispatcherTask;
    private TaskCompletionSource<bool>? _pauseTcs;

    private bool _stopMovementRequested;
    private bool _stopMonitoringRequested;
    private bool _stopRequested;

    public Task Completion { get; private set; } = Task.CompletedTask;

    public event Action<string, ConsoleColor>? ThreadStarted;
    public event Action<RobotTask, string>? TaskEvent;
    public event Action<string>? SchedulerEvent;

    // Adds a task to the inbound queue if the writer is still open.
    public bool TryEnqueue(RobotTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        return _inbound.Writer.TryWrite(task);
    }

    // Closes the inbound queue for writers.
    public void Complete()
    {
        _inbound.Writer.Complete();
    }

    // Pauses dispatching and processing; running work finishes first.
    public void Stop()
    {
        try
        {
            _stopRequested = true;
            SchedulerEvent?.Invoke("STOP");
            _pauseTcs?.TrySetResult(true);
        }
        catch
        {
        }
    }

    // Requests that movement tasks stop being dispatched from the queue.
    public void StopMovement()
    {
        try
        {
            SchedulerEvent?.Invoke("STOP_MOVEMENT");
            _stopMovementRequested = true;
        }
        catch
        {
        }
    }

    // Requests that monitoring tasks stop being dispatched from the queue.
    public void StopMonitoring()
    {
        try
        {
            SchedulerEvent?.Invoke("STOP_MONITORING");
            _stopMonitoringRequested = true;
        }
        catch
        {
        }
    }

    // Starts the distributor and worker loops for the current task queue.
    public async Task StartProcessingAsync(CancellationToken externalToken = default)
    {
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        var token = linkedCts.Token;

        _stopMovementRequested = false;
        _stopMonitoringRequested = false;
        _stopRequested = false;
        _pauseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _distributorTask = Task.Run(() => DistributorLoop(token), token);

        ThreadStarted?.Invoke("Movement", ConsoleColor.Red);
        _movementProcessorTask = Task.Run(() => MovementProcessorLoop(token), token);

        ThreadStarted?.Invoke("Monitoring", ConsoleColor.Yellow);
        _monitoringDispatcherTask = Task.Run(() => MonitoringDispatcherLoop(token), token);

        Completion = Task.WhenAll(_distributorTask, _movementProcessorTask, _monitoringDispatcherTask);

        await Completion.ConfigureAwait(false);
        SchedulerEvent?.Invoke("STOPPED");
    }

    // Sends a task event to the UI and logs the same event to the console.
    private void OnTaskEvent(RobotTask task, string status, ConsoleColor color)
    {
        TaskEvent?.Invoke(task, status);

        var message = $"{DateTime.Now:O} Task:{task?.Id ?? "<null>"} Name:{task?.Name ?? "<null>"} Type:{task?.Type ?? "<null>"} {status}";
        var previousColor = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine(message);
        Console.ForegroundColor = previousColor;
    }

    // Moves inbound tasks into the movement or monitoring channels.
    private async Task DistributorLoop(CancellationToken token)
    {
        var reader = _inbound.Reader;

        while (true)
        {
            var waitReadTask = reader.WaitToReadAsync(token).AsTask();
            var completed = await Task.WhenAny(waitReadTask, _pauseTcs!.Task).ConfigureAwait(false);
            if (completed == _pauseTcs.Task)
                break;

            if (!await waitReadTask.ConfigureAwait(false))
                break;

            if (_stopRequested)
                break;

            while (reader.TryRead(out var task))
            {
                if (_stopRequested)
                    break;

                if (task.Type == "Movement" && _stopMovementRequested)
                    continue;

                if (task.Type == "Monitoring" && _stopMonitoringRequested)
                    continue;

                switch (task.Type)
                {
                    case "Movement":
                        await _movementChannel.Writer.WriteAsync(task, token).ConfigureAwait(false);
                        break;
                    case "Monitoring":
                        await _monitoringChannel.Writer.WriteAsync(task, token).ConfigureAwait(false);
                        break;
                }
            }

            if (_stopRequested)
                break;
        }
    }

    // Processes movement tasks one at a time.
    private async Task MovementProcessorLoop(CancellationToken token)
    {
        var reader = _movementChannel.Reader;

        while (true)
        {
            var waitReadTask = reader.WaitToReadAsync(token).AsTask();
            var completed = await Task.WhenAny(waitReadTask, _pauseTcs!.Task).ConfigureAwait(false);
            if (completed == _pauseTcs.Task)
                break;

            if (!await waitReadTask.ConfigureAwait(false))
                break;

            if (_stopRequested)
                break;

            while (reader.TryRead(out var task))
            {
                if (_stopRequested)
                    break;

                await _movementSemaphore.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    OnTaskEvent(task, "START", ConsoleColor.Red);
                    await Task.Delay(task.ExecutionTimeMs, token).ConfigureAwait(false);
                    OnTaskEvent(task, "FINISH", ConsoleColor.Red);
                }
                finally
                {
                    _movementSemaphore.Release();
                }
            }

            if (_stopRequested)
                break;
        }
    }

    // Dispatches monitoring tasks with up to four concurrent workers.
    private async Task MonitoringDispatcherLoop(CancellationToken token)
    {
        var reader = _monitoringChannel.Reader;

        while (true)
        {
            var waitReadTask = reader.WaitToReadAsync(token).AsTask();
            var completed = await Task.WhenAny(waitReadTask, _pauseTcs!.Task).ConfigureAwait(false);
            if (completed == _pauseTcs.Task)
                break;

            if (!await waitReadTask.ConfigureAwait(false))
                break;

            if (_stopRequested)
                break;

            while (reader.TryRead(out var task))
            {
                if (_stopRequested)
                    break;

                var waitSlotTask = _monitoringSemaphore.WaitAsync(token);
                var slotCompleted = await Task.WhenAny(waitSlotTask, _pauseTcs.Task).ConfigureAwait(false);
                if (slotCompleted == _pauseTcs.Task)
                    break;

                await waitSlotTask.ConfigureAwait(false);

                if (_stopRequested)
                {
                    _monitoringSemaphore.Release();
                    break;
                }

                var worker = Task.Run(async () =>
                {
                    try
                    {
                        OnTaskEvent(task, "START", ConsoleColor.Yellow);
                        await Task.Delay(task.ExecutionTimeMs, token).ConfigureAwait(false);
                        OnTaskEvent(task, "FINISH", ConsoleColor.Yellow);
                    }
                    finally
                    {
                        _monitoringSemaphore.Release();
                    }
                }, token);

                _monitoringWorkers.Add(worker);
            }

            if (_stopRequested)
                break;
        }

        await Task.WhenAll(_monitoringWorkers.ToArray()).ConfigureAwait(false);
    }
}
