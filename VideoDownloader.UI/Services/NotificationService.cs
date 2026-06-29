using VideoDownloader.UI.Localization;

namespace VideoDownloader.UI.Services;

public static class NotificationService
{
    public static void ShowDownloadComplete(string title)
    {
        var app = System.Windows.Application.Current;
        if (app is null) return;

        var loc = LocalizationManager.Instance;
        var message = $"{title} - {loc["Status.Completed"]}";

        app.Dispatcher.Invoke(() =>
        {
            var notification = new System.Windows.Forms.NotifyIcon
            {
                Icon = System.Drawing.SystemIcons.Information,
                BalloonTipTitle = loc["Header.Title"],
                BalloonTipText = message,
                BalloonTipIcon = System.Windows.Forms.ToolTipIcon.Info,
                Visible = true
            };

            void Cleanup(object? s, EventArgs e)
            {
                notification.BalloonTipClosed -= Cleanup;
                notification.BalloonTipClicked -= Cleanup;
                notification.Visible = false;
                notification.Dispose();
            }

            notification.BalloonTipClosed += Cleanup;
            notification.BalloonTipClicked += Cleanup;

            notification.ShowBalloonTip(3000);
        });
    }
}
