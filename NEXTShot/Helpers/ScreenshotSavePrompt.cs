using System.IO;
using Microsoft.Win32;
using NEXTShot.Services;

namespace NEXTShot.Helpers;

public static class ScreenshotSavePrompt
{
    public static bool TryResolveScreenshotSavePath(AppSettings settings, out string? path)
    {
        if (!settings.PromptScreenshotSavePath)
        {
            path = ScreenCaptureService.BuildScreenshotPath(settings);
            return true;
        }

        var fileName = ScreenCaptureService.BuildDefaultScreenshotFileName(settings);
        var asJpeg = settings.ScreenshotFileType == 1;
        var initialDir = ScreenCaptureService.ResolveScreenshotDirectory(settings);

        var dlg = new SaveFileDialog
        {
            FileName = fileName,
            InitialDirectory = initialDir,
            Filter = asJpeg ? "JPEG (*.jpg)|*.jpg" : "PNG (*.png)|*.png",
            DefaultExt = asJpeg ? ".jpg" : ".png",
            Title = "Сохранить скриншот"
        };

        if (dlg.ShowDialog() != true)
        {
            path = null;
            return false;
        }

        path = dlg.FileName;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            settings.LastScreenshotSaveDirectory = dir;
            settings.Save();
        }

        return true;
    }
}