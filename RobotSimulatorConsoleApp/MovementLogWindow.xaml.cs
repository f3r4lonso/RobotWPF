using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;

namespace RobotSimulatorConsoleApp
{
    public partial class MovementLogWindow : Window
    {
        // Binds the movement log window to the shared log collection.
        public MovementLogWindow(ObservableCollection<LogEntry> source)
        {
            InitializeComponent();
            MovementListView.ItemsSource = source;
            
            if (source is INotifyCollectionChanged notifyCollection)
            {
                notifyCollection.CollectionChanged += (s, e) =>
                {
                    if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems != null)
                    {
                        // Refresh items to update the display
                        MovementListView.Items.Refresh();
                    }
                };
            }
        }
    }
}
