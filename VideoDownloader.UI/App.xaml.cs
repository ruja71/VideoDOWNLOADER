using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using VideoDownloader.Application;
using VideoDownloader.Infrastructure;
using VideoDownloader.UI.ViewModels;

namespace VideoDownloader.UI;

public partial class App : System.Windows.Application
{
    private IServiceProvider? _serviceProvider;

    public App()
    {
        Dispatcher.UnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        try
        {
            var services = new ServiceCollection();

            services.AddVideoDownloaderApplication();
            services.AddVideoDownloaderInfrastructure();
            services.AddSingleton<MainViewModel>();
            services.AddTransient<MainWindow>();

            _serviceProvider = services.BuildServiceProvider();

            var vm = _serviceProvider.GetRequiredService<MainViewModel>();
            vm.LoadPersistedQueue();

            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            var logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VideoDownloader-error.log");
            try
            {
                var logMsg = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Fatal startup error\n";
                logMsg += $"Type: {ex.GetType().FullName}\n";
                logMsg += $"Message: {ex.Message}\n";
                logMsg += $"HResult: {ex.HResult}\n";
                logMsg += $"Source: {ex.Source}\n";
                if (ex is System.Windows.Markup.XamlParseException xamlEx)
                    logMsg += $"Line: {xamlEx.LineNumber}, Position: {xamlEx.LinePosition}\n";
                if (ex.InnerException != null)
                {
                    logMsg += $"\nInner Exception:\n";
                    logMsg += $"  Type: {ex.InnerException.GetType().FullName}\n";
                    logMsg += $"  Message: {ex.InnerException.Message}\n";
                    logMsg += $"  StackTrace: {ex.InnerException.StackTrace}\n";
                }
                else
                {
                    logMsg += "\nInner Exception: (none)\n";
                }
                logMsg += $"\nFull StackTrace:\n{ex.StackTrace}\n";
                System.IO.File.WriteAllText(logPath, logMsg);
            }
            catch { }

            var msg = $"VideoDownloader failed to start.\n\n{ex.GetType().Name}: {ex.Message}\n"
                    + $"Details saved to:\n{logPath}";
            System.Windows.MessageBox.Show(msg, "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        var vm = _serviceProvider?.GetService<MainViewModel>();
        vm?.SaveQueue();
        vm?.Dispose();
        base.OnExit(e);
    }

    private static void LogException(Exception ex, string label)
    {
        var logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VideoDownloader-runtime-error.log");
        try
        {
            var logMsg = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {label}\n";
            logMsg += $"Type: {ex.GetType().FullName}\n";
            logMsg += $"Message: {ex.Message}\n";
            logMsg += $"Source: {ex.Source}\n";
            logMsg += $"StackTrace:\n{ex.StackTrace}\n";
            if (ex.InnerException is not null)
                logMsg += $"Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}\n";
            System.IO.File.AppendAllText(logPath, logMsg);
        }
        catch { }
    }

    private static void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        LogException(e.Exception, "Dispatcher unhandled exception");
        System.Windows.MessageBox.Show(
            $"An unexpected error occurred:\n\n{e.Exception.GetType().Name}: {e.Exception.Message}",
            "VideoDownloader Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            LogException(ex, "AppDomain unhandled exception");
            System.Windows.MessageBox.Show(
                $"A fatal error occurred:\n\n{ex.GetType().Name}: {ex.Message}",
                "VideoDownloader Fatal Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
