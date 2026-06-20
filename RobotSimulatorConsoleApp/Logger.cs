using System;
using System.Threading;

namespace RobotSimulatorConsoleApp
{
    // Simple logger that prints structured logs requested by the user.
    public static class Logger
    {
        // Log an event related to a RobotTask.
        public static void LogTaskEvent(RobotTask task, string eventTag)
        {
            var ts = DateTime.Now.ToString("HH:mm:ss.fff");
            var threadId = Thread.CurrentThread.ManagedThreadId;
            Console.WriteLine($"[{ts}]");
            Console.WriteLine($"[Thread:{threadId}]");
            Console.WriteLine($"[TaskId:{task.Id}]");
            Console.WriteLine($"[Task:{task.Name}]");
            Console.WriteLine($"[{task.Type}]");
            Console.WriteLine(eventTag);
            Console.WriteLine();
        }

        public static void LogLine(string message)
        {
            var ts = DateTime.Now.ToString("HH:mm:ss.fff");
            var threadId = Thread.CurrentThread.ManagedThreadId;
            Console.WriteLine($"[{ts}] [Thread:{threadId}] {message}");
        }
    }
}
