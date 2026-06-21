using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace RobotSimulatorConsoleApp
{
    public partial class MainWindow : Window
    {
        private RobotScheduler _scheduler = new();
        private readonly ObservableCollection<RobotTask> _pending = new();
        private readonly ObservableCollection<LogEntry> _movementLogs = new();
        private readonly ObservableCollection<LogEntry> _monitoringLogs = new();
        private bool _processingStarted = false;
        private Task? _processingTask;

        private readonly MovementLogWindow? _movementLogWindow;
        private readonly MonitoringLogWindow? _monitoringLogWindow;

        // Initializes the UI, log windows, and scheduler event wiring.
        public MainWindow()
        {
            InitializeComponent();

            PendingListView.ItemsSource = _pending;

            // Create windows but defer Owner assignment and Show until Loaded
            _movementLogWindow = new MovementLogWindow(_movementLogs);
            _monitoringLogWindow = new MonitoringLogWindow(_monitoringLogs);
            HookKeyboardShortcuts(_movementLogWindow);
            HookKeyboardShortcuts(_monitoringLogWindow);

            Loaded += MainWindow_Loaded;

            AttachSchedulerEvents(_scheduler);
        }

        // Positions the main window and log windows on the screen at startup.
        private void MainWindow_Loaded(object? sender, RoutedEventArgs e)
        {
            Loaded -= MainWindow_Loaded;

            ArrangeStartupWindows();

            // Now MainWindow is shown; safe to set Owner and show child windows
            _movementLogWindow!.Owner = this;
            _monitoringLogWindow!.Owner = this;

            _movementLogWindow.Show();
            _monitoringLogWindow.Show();

            // Set focus for keyboard input
            Focus();
        }

        // Hooks keyboard shortcuts for a given window so shortcuts work even when focus moves.
        private void HookKeyboardShortcuts(Window window)
        {
            window.PreviewKeyDown += MainWindow_KeyDown;
            window.KeyDown += MainWindow_KeyDown;
        }

        // Arranges the three windows in the same layout every time the app starts.
        private void ArrangeStartupWindows()
        {
            var workArea = SystemParameters.WorkArea;
            var left = workArea.Left;
            var top = workArea.Top;
            var mainWidth = Math.Min(980, Math.Max(900, (int)(workArea.Width * 0.52)));
            var rightWidth = Math.Max(420, (int)(workArea.Width - mainWidth));
            var topHeight = Math.Max(280, (int)(workArea.Height * 0.47));
            var bottomHeight = Math.Max(280, (int)(workArea.Height - topHeight));

            Left = left;
            Top = top;
            Width = mainWidth;
            Height = workArea.Height;

            if (_monitoringLogWindow != null)
            {
                _monitoringLogWindow.Left = left + mainWidth;
                _monitoringLogWindow.Top = top;
                _monitoringLogWindow.Width = rightWidth;
                _monitoringLogWindow.Height = topHeight;
            }

            if (_movementLogWindow != null)
            {
                _movementLogWindow.Left = left + mainWidth;
                _movementLogWindow.Top = top + topHeight;
                _movementLogWindow.Width = rightWidth;
                _movementLogWindow.Height = bottomHeight;
            }
        }

        // Writes a start log entry for the scheduler worker that just came up.
        private void OnSchedulerThreadStarted(string threadName, System.ConsoleColor color)
        {
            var message = $"{DateTime.Now:HH:mm:ss} Thread:{threadName} START";

            if (threadName == "Movement")
            {
                AddLog(_movementLogs, message, Brushes.Green);
            }
            else
            {
                AddLog(_monitoringLogs, message, Brushes.Green);
            }
        }

        // Updates the pending list and writes execution logs when a task starts or finishes.
        private void OnSchedulerTaskEvent(RobotTask task, string status)
        {
            if (status == "FINISH")
            {
                Dispatcher.Invoke(() =>
                {
                    var existing = _pending.FirstOrDefault(t => t.Id == task.Id);
                    if (existing != null)
                        _pending.Remove(existing);
                });
            }

            var message = $"{DateTime.Now:HH:mm:ss} {task.Name} {status}";

            if (task.Type == "Movement")
            {
                AddLog(_movementLogs, message, Brushes.Black);
            }
            else
            {
                AddLog(_monitoringLogs, message, Brushes.Black);
            }
        }

        // Inserts a log message into a specific log window collection.
        private void AddLog(ObservableCollection<LogEntry> target, string message, Brush color)
        {
            Dispatcher.Invoke(() => target.Insert(0, new LogEntry { Message = message, Color = color }));
        }

        // Subscribes the main window to scheduler events.
        private void AttachSchedulerEvents(RobotScheduler scheduler)
        {
            scheduler.TaskEvent += OnSchedulerTaskEvent;
            scheduler.ThreadStarted += OnSchedulerThreadStarted;
            scheduler.SchedulerEvent += OnSchedulerEvent;
        }

        // Replaces the current scheduler with a fresh instance and reattaches event handlers.
        private void ResetScheduler()
        {
            _scheduler = new RobotScheduler();
            AttachSchedulerEvents(_scheduler);
        }

        // Handles lifecycle messages from the scheduler and mirrors them into the logs.
        private void OnSchedulerEvent(string status)
        {
            Dispatcher.Invoke(() =>
            {
                if (status == "STOP")
                {
                    var message = $"{DateTime.Now:HH:mm:ss} Robot stopping...";
                    _movementLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Red });
                    _monitoringLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Red });
                }
                else if (status == "STOP_MOVEMENT")
                {
                    var message = $"{DateTime.Now:HH:mm:ss} Movement stopping...";
                    _movementLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Red });
                }
                else if (status == "STOP_MONITORING")
                {
                    var message = $"{DateTime.Now:HH:mm:ss} Monitoring stopping...";
                    _monitoringLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Red });
                }
                else if (status == "STOPPED")
                {
                    var message = $"{DateTime.Now:HH:mm:ss} Robot completely stopped";
                    _movementLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Black });
                    _monitoringLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Black });
                }
            });
        }

        // Creates a task object with the supplied name, type, and execution time.
        private RobotTask CreateTask(string name, string type, int ms)
        {
            return new RobotTask { Id = Guid.NewGuid().ToString(), Name = name, Type = type, ExecutionTimeMs = ms };
        }

        // Enqueues a task and adds it to the pending list only if the scheduler accepted it.
        private void EnqueueTask(RobotTask task)
        {
            if (_scheduler.TryEnqueue(task))
            {
                _pending.Add(task);
            }
        }

        // Queues a forward movement task.
        private void OnMoveForward(object? sender, RoutedEventArgs? e)
        {
            EnqueueTask(CreateTask("Move Forward", "Movement", 2000));
        }

        // Queues a backward movement task.
        private void OnMoveBack(object? sender, RoutedEventArgs? e)
        {
            EnqueueTask(CreateTask("Move Back", "Movement", 2000));
        }

        // Queues a left movement task.
        private void OnMoveLeft(object? sender, RoutedEventArgs? e)
        {
            EnqueueTask(CreateTask("Move Left", "Movement", 1500));
        }

        // Queues a right movement task.
        private void OnMoveRight(object? sender, RoutedEventArgs? e)
        {
            EnqueueTask(CreateTask("Move Right", "Movement", 1500));
        }

        // Queues camera task 1.
        private void OnCam1(object? sender, RoutedEventArgs? e)
        {
            EnqueueTask(CreateTask("Camera 1", "Monitoring", 2500));
        }

        // Queues camera task 2.
        private void OnCam2(object? sender, RoutedEventArgs? e)
        {
            EnqueueTask(CreateTask("Camera 2", "Monitoring", 2500));
        }

        // Queues sensor task 1.
        private void OnSensor1(object? sender, RoutedEventArgs? e)
        {
            EnqueueTask(CreateTask("Sensor 1", "Monitoring", 1200));
        }

        // Queues sensor task 2.
        private void OnSensor2(object? sender, RoutedEventArgs? e)
        {
            EnqueueTask(CreateTask("Sensor 2", "Monitoring", 1200));
        }

        // Starts processing the current queue without resetting it.
        private void OnStartRobot(object sender, RoutedEventArgs e)
        {
            if (_processingStarted)
                return;

            _processingStarted = true;
            _processingTask = _scheduler.StartProcessingAsync();

            _ = Task.Run(async () =>
            {
                try
                {
                    await _processingTask;
                }
                catch { }
            });
        }

        // Pauses processing and waits for the currently running work to finish.
        private async void OnStopRobot(object sender, RoutedEventArgs e)
        {
            if (!_processingStarted)
                return;

            _scheduler.Stop();

            try
            {
                if (_processingTask != null)
                {
                    await _processingTask;
                }
                else
                {
                    await _scheduler.Completion;
                }
            }
            catch (OperationCanceledException)
            {
            }

            _processingStarted = false;
            _processingTask = null;
        }

        // Clears the pending list and replaces the scheduler with a fresh one.
        private void OnClear(object sender, RoutedEventArgs e)
        {
            _pending.Clear();

            _scheduler.Stop();
            ResetScheduler();
            _processingStarted = false;
            _processingTask = null;
        }

        // Maps keyboard shortcuts to the same task actions used by the buttons.
        private void MainWindow_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            switch (e.Key)
            {
                case System.Windows.Input.Key.Up:
                    OnMoveForward(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.Down:
                    OnMoveBack(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.Left:
                    OnMoveLeft(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.Right:
                    OnMoveRight(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.D1:
                case System.Windows.Input.Key.NumPad1:
                    OnCam1(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.D2:
                case System.Windows.Input.Key.NumPad2:
                    OnCam2(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.D3:
                case System.Windows.Input.Key.NumPad3:
                    OnSensor1(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.D4:
                case System.Windows.Input.Key.NumPad4:
                    OnSensor2(null, null);
                    e.Handled = true;
                    break;
            }
        }

        // Requests the movement queue to stop accepting new work.
        private void OnStopMovement(object? sender, RoutedEventArgs? e)
        {
            _scheduler.StopMovement();
            var message = $"{DateTime.Now:HH:mm:ss} Movement stopped";
            AddLog(_movementLogs, message, Brushes.Red);
        }

        // Requests the monitoring queue to stop accepting new work.
        private void OnStopMonitoring(object? sender, RoutedEventArgs? e)
        {
            _scheduler.StopMonitoring();
            var message = $"{DateTime.Now:HH:mm:ss} Monitoring stopped";
            AddLog(_monitoringLogs, message, Brushes.Red);
        }

        // Clears both log windows.
        private void OnClearLogs(object? sender, RoutedEventArgs? e)
        {
            _movementLogs.Clear();
            _monitoringLogs.Clear();
        }
    }
}
