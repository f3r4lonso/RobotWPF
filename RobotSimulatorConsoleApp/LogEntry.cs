using System.Windows.Documents;
using System.Windows.Media;

namespace RobotSimulatorConsoleApp
{
    // Represents one line in a log window.
    public class LogEntry
    {
        public string Message { get; set; } = string.Empty;
        public Brush Color { get; set; } = Brushes.White;
        
        // Splits the message into colored inline runs for display.
        public Inline GetFormattedInline()
        {
            var span = new Span();
            var parts = System.Text.RegularExpressions.Regex.Split(Message, @"(START|FINISH)");

            foreach (var part in parts)
            {
                if (part == "START")
                {
                    span.Inlines.Add(new Run { Text = part, Foreground = Brushes.Blue, FontWeight = System.Windows.FontWeights.Bold });
                }
                else if (part == "FINISH")
                {
                    span.Inlines.Add(new Run { Text = part, Foreground = Brushes.Red, FontWeight = System.Windows.FontWeights.Bold });
                }
                else if (!string.IsNullOrEmpty(part))
                {
                    span.Inlines.Add(new Run { Text = part, Foreground = Color });
                }
            }

            return span;
        }
    }
}
