using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace RobotSimulatorConsoleApp
{
    public static class LogAttachments
    {
        public static Inline GetInlines(LogEntry logEntry)
        {
            return logEntry?.GetFormattedInline() ?? new Span();
        }

        public static void SetInlineBehavior(TextBlock textBlock, LogEntry logEntry)
        {
            if (logEntry != null)
            {
                textBlock.Inlines.Clear();
                var inline = logEntry.GetFormattedInline();
                textBlock.Inlines.Add(inline);
            }
        }

        public static readonly DependencyProperty LogEntryProperty =
            DependencyProperty.RegisterAttached(
                "LogEntry",
                typeof(LogEntry),
                typeof(LogAttachments),
                new PropertyMetadata(null, OnLogEntryChanged));

        public static LogEntry GetLogEntry(DependencyObject obj)
        {
            return (LogEntry)obj.GetValue(LogEntryProperty);
        }

        public static void SetLogEntry(DependencyObject obj, LogEntry value)
        {
            obj.SetValue(LogEntryProperty, value);
        }

        private static void OnLogEntryChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TextBlock textBlock && e.NewValue is LogEntry logEntry)
            {
                SetInlineBehavior(textBlock, logEntry);
            }
        }
    }
}
