using NEXTShot.Native;

namespace NEXTShot.Services;

public static class FullscreenAppDetector
{
    /// <summary>
    /// Игра / exclusive fullscreen: окно без заголовка, закрывает монитор.
    /// Развёрнутые окна с рамкой (браузер, проводник) не считаются полноэкранными.
    /// </summary>
    public static bool IsForegroundLikelyFullscreen()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;

        if (!NativeMethods.GetWindowRect(hwnd, out var wr) || wr.Width < 100 || wr.Height < 100)
            return false;

        var style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GwlStyle);
        if ((style & NativeMethods.WsCaption) != 0)
            return false;

        var cx = NativeMethods.GetSystemMetrics(NativeMethods.SmCxScreen);
        var cy = NativeMethods.GetSystemMetrics(NativeMethods.SmCyScreen);
        return wr.Width >= cx - 8 && wr.Height >= cy - 8 && wr.Left <= 4 && wr.Top <= 4;
    }
}