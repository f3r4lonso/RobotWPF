using System.Windows.Data;
using System.Windows.Media;

namespace RobotSimulatorConsoleApp
{
    public class TaskTypeColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is string taskType)
            {
                return taskType switch
                {
                    "Movement" => Brushes.Blue,
                    "Monitoring" => Brushes.Green,
                    _ => Brushes.Black
                };
            }
            return Brushes.Black;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
