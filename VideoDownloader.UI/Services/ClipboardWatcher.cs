using System.Timers;
using Timer = System.Timers.Timer;

namespace VideoDownloader.UI.Services;

public class ClipboardWatcher : IDisposable
{
    private readonly Timer _timer;
    private string _lastText = string.Empty;
    private readonly Action<string> _onUrlDetected;
    private bool _isEnabled;

    public ClipboardWatcher(Action<string> onUrlDetected)
    {
        _onUrlDetected = onUrlDetected;
        _timer = new Timer(1000);
        _timer.Elapsed += CheckClipboard;
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            _isEnabled = value;
            if (value)
            {
                try { _lastText = System.Windows.Clipboard.GetText(); } catch { }
                _timer.Start();
            }
            else
            {
                _timer.Stop();
            }
        }
    }

    private void CheckClipboard(object? sender, ElapsedEventArgs e)
    {
        try
        {
            string? text = null;
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                if (System.Windows.Clipboard.ContainsText())
                    text = System.Windows.Clipboard.GetText();
            });

            if (!string.IsNullOrEmpty(text) && text != _lastText)
            {
                _lastText = text;
                if (IsLikelyUrl(text))
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() => _onUrlDetected(text));
                }
            }
        }
        catch
        {
        }
    }

    private static bool IsLikelyUrl(string text)
    {
        return text.StartsWith("http://") || text.StartsWith("https://") || text.StartsWith("www.");
    }

    public void Dispose()
    {
        _timer.Dispose();
    }
}
