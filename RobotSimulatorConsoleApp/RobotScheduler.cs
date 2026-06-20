using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Collections.Concurrent;

namespace RobotSimulatorConsoleApp;

    // RobotScheduler: administra la recepción y ejecución de RobotTask.
    // KISS: canales separados para movimiento y monitoreo; movimientos seriales, monitoreo paralelo limitado.
    public class RobotScheduler
    {
        private readonly Channel<RobotTask> _inbound = Channel.CreateUnbounded<RobotTask>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
        private readonly Channel<RobotTask> _movementChannel = Channel.CreateUnbounded<RobotTask>(new UnboundedChannelOptions { SingleReader = true });
        private readonly Channel<RobotTask> _monitoringChannel = Channel.CreateUnbounded<RobotTask>(new UnboundedChannelOptions { SingleReader = true });

        // Semaphore para permitir await dentro de la sección crítica de movimiento (serializa).
        private readonly SemaphoreSlim _movementSemaphore = new(1, 1);
        // Semaphore para limitar concurrencia de monitoreo.
        private readonly SemaphoreSlim _monitoringSemaphore = new(4, 4);

        private Task? _distributorTask;
        private Task? _movementProcessorTask;
        private Task? _monitoringDispatcherTask;

        // Guardamos workers de monitoreo para poder esperarlos al final.
        private readonly ConcurrentBag<Task> _monitoringWorkers = new();

        private CancellationTokenSource? _cts;
        private TaskCompletionSource<bool>? _pauseTcs;

        private bool _stopMovementRequested = false;
        private bool _stopMonitoringRequested = false;
        private bool _stopRequested = false;

        public Task Completion { get; private set; } = Task.CompletedTask;

        // Events to notify external UI
        public event Action<string, ConsoleColor>? ThreadStarted; // thread name, color
        public event Action<RobotTask, string>? TaskEvent; // task and status: START/FINISH
        public event Action<string>? SchedulerEvent; // scheduler status: STOP, STOPPED

        public bool TryEnqueue(RobotTask task)
        {
            if (task == null)
                throw new ArgumentNullException(nameof(task));

            return _inbound.Writer.TryWrite(task);
        }

        public void Complete()
        {
            _inbound.Writer.Complete();
        }

        // Stop accepting new tasks but let running tasks complete
        public void Stop()
        {
            try
            {
                _stopRequested = true;
                SchedulerEvent?.Invoke("STOP");
                _pauseTcs?.TrySetResult(true);
            }
            catch { }
        }

        // Stop only movement tasks (no new movement tasks, but complete running ones)
        public void StopMovement()
        {
            try
            {
                SchedulerEvent?.Invoke("STOP_MOVEMENT");
                _stopMovementRequested = true;
            }
            catch { }
        }

        // Stop only monitoring tasks (no new monitoring tasks, but complete running ones)
        public void StopMonitoring()
        {
            try
            {
                SchedulerEvent?.Invoke("STOP_MONITORING");
                _stopMonitoringRequested = true;
            }
            catch { }
        }

        // StartProcessingAsync: ejecuta el distribuidor y los procesadores.
        // Antes se aguardaba al distribuidor para luego arrancar procesadores, lo que impedía
        // iniciar procesamiento mientras el canal inbound permanecía abierto por la UI.
        public async Task StartProcessingAsync(CancellationToken externalToken = default)
        {
            _cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
            var token = _cts.Token;

            // Resetear los flags
            _stopMovementRequested = false;
            _stopMonitoringRequested = false;
            _stopRequested = false;
            _pauseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            // Inicia el distribuidor (no await aquí) para que pueda mover tareas a canales internos
            // mientras los procesadores estén en ejecución y la UI siga encolando.
            _distributorTask = Task.Run(() => DistributorLoop(token), token);

            // Start processors immediately so incoming tasks are handled as they arrive
            ThreadStarted?.Invoke("Movement", ConsoleColor.Red);
            _movementProcessorTask = Task.Run(() => MovementProcessorLoop(token), token);

            ThreadStarted?.Invoke("Monitoring", ConsoleColor.Yellow);
            _monitoringDispatcherTask = Task.Run(() => MonitoringDispatcherLoop(token), token);

            // Completion incluye distributor y ambos procesadores; await hará que StartProcessingAsync
            // termine cuando todo haya finalizado.
            Completion = Task.WhenAll(new Task[] { _distributorTask!, _movementProcessorTask!, _monitoringDispatcherTask! });

            try
            {
                await Completion.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // propagate cancellation
                throw;
            }

            SchedulerEvent?.Invoke("STOPPED");
        }

        // Mensaje por tarea: invoca evento para UI y mantiene el logging en consola si existe.
        private void OnTaskEvent(RobotTask task, string status, ConsoleColor color)
        {
            // Notify UI
            TaskEvent?.Invoke(task, status);

            // Also write to console in color (keeps previous behaviour)
            var timestamp = DateTime.Now.ToString("o");
            var id = task?.Id ?? "<null>";
            var name = task?.Name ?? "<null>";
            var type = task?.Type ?? "<null>";
            var message = $"{timestamp} Task:{id} Name:{name} Type:{type} {status}";

            var prev = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(message);
            Console.ForegroundColor = prev;
        }

        // Reenviar tareas desde inbound a canales por tipo.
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

                    // Skip task if its channel is stopped
                    if (task.Type == "Movement" && _stopMovementRequested)
                        continue;
                    if (task.Type == "Monitoring" && _stopMonitoringRequested)
                        continue;

                    switch (task.Type)
                    {
                        case "Movement":
                            await _movementChannel.Writer.WriteAsync(task, token);
                            break;
                        case "Monitoring":
                            await _monitoringChannel.Writer.WriteAsync(task, token);
                            break;
                    }
                }

                if (_stopRequested)
                    break;
            }
        }

        // Procesar movimientos uno a uno; log START/FINISH en rojo.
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

                    await _movementSemaphore.WaitAsync(token);
                    try
                    {
                        OnTaskEvent(task, "START", ConsoleColor.Red);
                        await Task.Delay(task.ExecutionTimeMs, token);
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

        // Procesar monitoreo con concurrencia limitada; log START/FINISH en amarillo.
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
                            await Task.Delay(task.ExecutionTimeMs, token);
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

            try
            {
                await Task.WhenAll(_monitoringWorkers.ToArray());
            }
            catch (OperationCanceledException)
            {
                throw;
            }
        }
    }
