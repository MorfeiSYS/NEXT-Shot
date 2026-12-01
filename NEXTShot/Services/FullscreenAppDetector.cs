using System.Text;
using NEXTShot.Native;

namespace NEXTShot.Services;

public static class FullscreenAppDetector
{
  private static readonly string[] ShellDesktopClassNames =
  [
      "Progman",
      "WorkerW",
      "Shell_TrayWnd",
      "Shell_SecondaryTrayWnd",
      "SysListView32",
      "SHELLDLL_DefView"
  ];

    /// <summary>
    /// Игра / exclusive fullscreen: окно без заголовка, закрывает монитор.
    /// Рабочий стол, панель задач и развёрнутые окна с рамкой не считаются полноэкранными.
    /// </summary>
    public static bool IsForegroundLikelyFullscreen()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return false;
        if (IsShellOrDesktopWindow(hwnd)) return false;

        if (!NativeMethods.GetWindowRect(hwnd, out var wr) || wr.Width < 100 || wr.Height < 100)
            return false;

        var style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GwlStyle);
        if ((style & NativeMethods.WsCaption) != 0)
            return false;

        var cx = NativeMethods.GetSystemMetrics(NativeMethods.SmCxScreen);
        var cy = NativeMethods.GetSystemMetrics(NativeMethods.SmCyScreen);
        return wr.Width >= cx - 8 && wr.Height >= cy - 8 && wr.Left <= 4 && wr.Top <= 4;
    }

    private static bool IsShellOrDesktopWindow(IntPtr hwnd)
    {
        while (hwnd != IntPtr.Zero)
        {
            var className = GetClassName(hwnd);
            if (className.Length > 0)
            {
                foreach (var shell in ShellDesktopClassNames)
                {
                    if (string.Equals(className, shell, StringComparison.Ordinal))
                        return true;
                }
            }

            hwnd = NativeMethods.GetParent(hwnd);
        }

        return false;
    }

    private static string GetClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        return NativeMethods.GetClassName(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : "";
    }
}