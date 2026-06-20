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
        private ObservableCollection<RobotTask> _pending = new();
        private ObservableCollection<LogEntry> _movementLogs = new();
        private ObservableCollection<LogEntry> _monitoringLogs = new();
        private bool _processingStarted = false;
        private Task? _processingTask;

        private MovementLogWindow? _movementLogWindow;
        private MonitoringLogWindow? _monitoringLogWindow;

        public MainWindow()
        {
            InitializeComponent();

            PendingListView.ItemsSource = _pending;

            // Create windows but defer Owner assignment and Show until Loaded
            _movementLogWindow = new MovementLogWindow(_movementLogs);
            _monitoringLogWindow = new MonitoringLogWindow(_monitoringLogs);

            Loaded += MainWindow_Loaded;

            // Subscribe to scheduler events to update UI
            _scheduler.TaskEvent += OnSchedulerTaskEvent;
            _scheduler.ThreadStarted += OnSchedulerThreadStarted;
            _scheduler.SchedulerEvent += OnSchedulerEvent;
        }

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

        private void OnSchedulerThreadStarted(string threadName, System.ConsoleColor color)
        {
            var message = $"{DateTime.Now:HH:mm:ss} Thread:{threadName} START";

            if (threadName == "Movement")
            {
                Dispatcher.Invoke(() => _movementLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Green }));
            }
            else
            {
                Dispatcher.Invoke(() => _monitoringLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Green }));
            }
        }

        private void OnSchedulerTaskEvent(RobotTask task, string status)
        {
            // Update UI: when a task finishes, remove it from pending list
            if (status == "FINISH")
            {
                Dispatcher.Invoke(() =>
                {
                    var existing = _pending.FirstOrDefault(t => t.Id == task.Id);
                    if (existing != null)
                        _pending.Remove(existing);
                });
            }

            // Add log entry for START/FINISH into respective window
            var message = $"{DateTime.Now:HH:mm:ss} {task.Name} {status}";

            if (task.Type == "Movement")
            {
                Dispatcher.Invoke(() => _movementLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Black }));
            }
            else
            {
                Dispatcher.Invoke(() => _monitoringLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Black }));
            }
        }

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

        private RobotTask CreateMovement(string name, int ms)
        {
            return new RobotTask { Id = Guid.NewGuid().ToString(), Name = name, Type = "Movement", ExecutionTimeMs = ms };
        }

        private RobotTask CreateMonitoring(string name, int ms)
        {
            return new RobotTask { Id = Guid.NewGuid().ToString(), Name = name, Type = "Monitoring", ExecutionTimeMs = ms };
        }

        // Button handlers: add task to pending list and enqueue
        private void OnMoveForward(object? sender, RoutedEventArgs? e)
        {
            var t = CreateMovement("Move Forward", 2000);
            if (_scheduler.TryEnqueue(t))
            {
                _pending.Add(t);
            }
        }

        private void OnMoveBack(object? sender, RoutedEventArgs? e)
        {
            var t = CreateMovement("Move Back", 2000);
            if (_scheduler.TryEnqueue(t))
            {
                _pending.Add(t);
            }
        }

        private void OnMoveLeft(object? sender, RoutedEventArgs? e)
        {
            var t = CreateMovement("Move Left", 1500);
            if (_scheduler.TryEnqueue(t))
            {
                _pending.Add(t);
            }
        }

        private void OnMoveRight(object? sender, RoutedEventArgs? e)
        {
            var t = CreateMovement("Move Right", 1500);
            if (_scheduler.TryEnqueue(t))
            {
                _pending.Add(t);
            }
        }

        private void OnCam1(object? sender, RoutedEventArgs? e)
        {
            var t = CreateMonitoring("Camera 1", 2500);
            if (_scheduler.TryEnqueue(t))
            {
                _pending.Add(t);
            }
        }

        private void OnCam2(object? sender, RoutedEventArgs? e)
        {
            var t = CreateMonitoring("Camera 2", 2500);
            if (_scheduler.TryEnqueue(t))
            {
                _pending.Add(t);
            }
        }

        private void OnSensor1(object? sender, RoutedEventArgs? e)
        {
            var t = CreateMonitoring("Sensor 1", 1200);
            if (_scheduler.TryEnqueue(t))
            {
                _pending.Add(t);
            }
        }

        private void OnSensor2(object? sender, RoutedEventArgs? e)
        {
            var t = CreateMonitoring("Sensor 2", 1200);
            if (_scheduler.TryEnqueue(t))
            {
                _pending.Add(t);
            }
        }

        private async void OnStartRobot(object sender, RoutedEventArgs e)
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

        private async void OnStopRobot(object sender, RoutedEventArgs e)
        {
            if (!_processingStarted)
                return;

            // Signal scheduler to stop
            _scheduler.Stop();

            // Wait for completion (all running tasks to finish)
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
                // Expected when stopping
            }

            _processingStarted = false;
            _processingTask = null;
        }

        private void OnClear(object sender, RoutedEventArgs e)
        {
            // Clear pending list and recreate scheduler
            _pending.Clear();

            _scheduler.Stop();
            _scheduler = new RobotScheduler();
            _scheduler.TaskEvent += OnSchedulerTaskEvent;
            _scheduler.ThreadStarted += OnSchedulerThreadStarted;
            _scheduler.SchedulerEvent += OnSchedulerEvent;
            _processingStarted = false;
            _processingTask = null;
        }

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
                    OnCam1(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.D2:
                    OnCam2(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.D3:
                    OnSensor1(null, null);
                    e.Handled = true;
                    break;
                case System.Windows.Input.Key.D4:
                    OnSensor2(null, null);
                    e.Handled = true;
                    break;
            }
        }

        private void OnStopMovement(object? sender, RoutedEventArgs? e)
        {
            _scheduler.StopMovement();
            var message = $"{DateTime.Now:HH:mm:ss} Movement stopped";
            Dispatcher.Invoke(() =>
            {
                _movementLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Red });
            });
        }

        private void OnStopMonitoring(object? sender, RoutedEventArgs? e)
        {
            _scheduler.StopMonitoring();
            var message = $"{DateTime.Now:HH:mm:ss} Monitoring stopped";
            Dispatcher.Invoke(() =>
            {
                _monitoringLogs.Insert(0, new LogEntry { Message = message, Color = Brushes.Red });
            });
        }

        private void OnClearLogs(object? sender, RoutedEventArgs? e)
        {
            _movementLogs.Clear();
            _monitoringLogs.Clear();
        }
    }
}
