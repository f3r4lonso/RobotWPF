using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace RobotSimulatorConsoleApp
{
    public static class LogMessageHelper
    {
        public static void SetLogMessage(TextBlock textBlock, string message)
        {
            textBlock.Inlines.Clear();

            // Split message by START and FINISH keywords and colorize them
            var parts = System.Text.RegularExpressions.Regex.Split(message, @"(START|FINISH)");

            foreach (var part in parts)
            {
                if (part == "START")
                {
                    var run = new Run { Text = part, Foreground = Brushes.Blue, FontWeight = System.Windows.FontWeights.Bold };
                    textBlock.Inlines.Add(run);
                }
                else if (part == "FINISH")
                {
                    var run = new Run { Text = part, Foreground = Brushes.Red, FontWeight = System.Windows.FontWeights.Bold };
                    textBlock.Inlines.Add(run);
                }
                else if (!string.IsNullOrEmpty(part))
                {
                    var run = new Run { Text = part };
                    textBlock.Inlines.Add(run);
                }
            }
        }
    }
}
