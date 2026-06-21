using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace RobotSimulatorConsoleApp
{
    public static class LogAttachments
    {
        // Applies the formatted log text to the target TextBlock.
        public static void SetInlineBehavior(TextBlock textBlock, LogEntry logEntry)
        {
            if (logEntry != null)
            {
                textBlock.Inlines.Clear();
                var inline = logEntry.GetFormattedInline();
                textBlock.Inlines.Add(inline);
            }
        }

        // Attached dependency property that binds a LogEntry to a TextBlock.
        public static readonly DependencyProperty LogEntryProperty =
            DependencyProperty.RegisterAttached(
                "LogEntry",
                typeof(LogEntry),
                typeof(LogAttachments),
                new PropertyMetadata(null, OnLogEntryChanged));

        // Returns the current attached LogEntry value for a dependency object.
        public static LogEntry GetLogEntry(DependencyObject obj)
        {
            return (LogEntry)obj.GetValue(LogEntryProperty);
        }

        // Sets the attached LogEntry value for a dependency object.
        public static void SetLogEntry(DependencyObject obj, LogEntry value)
        {
            obj.SetValue(LogEntryProperty, value);
        }

        // Updates the TextBlock contents whenever the attached LogEntry changes.
        private static void OnLogEntryChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TextBlock textBlock && e.NewValue is LogEntry logEntry)
            {
                SetInlineBehavior(textBlock, logEntry);
            }
        }
    }
}
