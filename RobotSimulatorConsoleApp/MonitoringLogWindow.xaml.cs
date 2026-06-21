using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;

namespace RobotSimulatorConsoleApp
{
    public partial class MonitoringLogWindow : Window
    {
        // Binds the monitoring log window to the shared log collection.
        public MonitoringLogWindow(ObservableCollection<LogEntry> source)
        {
            InitializeComponent();
            MonitoringListView.ItemsSource = source;
            
            if (source is INotifyCollectionChanged notifyCollection)
            {
                notifyCollection.CollectionChanged += (s, e) =>
                {
                    if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems != null)
                    {
                        // Refresh items to update the display
                        MonitoringListView.Items.Refresh();
                    }
                };
            }
        }
    }
}
