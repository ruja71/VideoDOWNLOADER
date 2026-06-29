using System.Windows;
using VideoDownloader.UI.ViewModels;

namespace VideoDownloader.UI;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Closed += (_, _) => viewModel.Dispose();
    }

    private void Window_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.Text))
        {
            var text = e.Data.GetData(System.Windows.DataFormats.Text) as string;
            if (!string.IsNullOrWhiteSpace(text) && DataContext is MainViewModel vm)
            {
                vm.Url = text;
                vm.DownloadCommand.Execute(null);
            }
        }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.V && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Control) == System.Windows.Input.ModifierKeys.Control)
        {
            if (DataContext is MainViewModel vm && string.IsNullOrWhiteSpace(vm.Url))
            {
                if (System.Windows.Clipboard.ContainsText())
                {
                    vm.Url = System.Windows.Clipboard.GetText();
                    e.Handled = true;
                }
            }
        }
        else if (e.Key == System.Windows.Input.Key.Enter)
        {
            if (DataContext is MainViewModel vm && !string.IsNullOrWhiteSpace(vm.Url))
            {
                vm.DownloadCommand.Execute(null);
                e.Handled = true;
            }
        }
    }
}
