using System.Windows;

namespace PhantomMotion;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = $"Version {UpdateService.Version}  •  Windows x64";
        DataPathText.Text = $"Local data: {AppData.Root}";
        RefreshLogs();
    }

    private void RefreshLogsButton_Click(object sender, RoutedEventArgs e) => RefreshLogs();

    private void ClearLogsButton_Click(object sender, RoutedEventArgs e)
    {
        LogService.Clear();
        RefreshLogs();
    }

    private void RefreshLogs()
    {
        LogList.ItemsSource = LogService.GetEntries()
            .OrderByDescending(entry => entry.Timestamp)
            .Select(entry => $"{entry.Timestamp:HH:mm:ss} [{entry.Level}] {entry.Message}")
            .ToList();
    }
}
