using System.Windows.Data;
using System.Windows.Media;

namespace RobotSimulatorConsoleApp
{
    // Maps a task type to the brush used in the pending tasks list.
    public class TaskTypeColorConverter : IValueConverter
    {
        // Converts a task type string into a display brush.
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is string taskType)
            {
                return taskType switch
                {
                    "Movement" => Brushes.LightGreen,
                    "Monitoring" => Brushes.Khaki,
                    _ => Brushes.Black
                };
            }
            return Brushes.Black;
        }

        // This converter is one-way only.
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
