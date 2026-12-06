using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NEXTShot.Services;

namespace NEXTShot.Helpers;

/// <summary>
/// Запись в буфер обмена через Win32 без блокировки UI-потока: WPF Clipboard при занятом буфере
/// (синхронизация RustDesk/AnyDesk/RDP) ждёт секундами в UI-потоке и зависает.
/// </summary>
public static class ClipboardHelper
{
    public const uint HrClipbrdCantOpen = 0x800401D0;

    public const string ClipboardBusyMessage =
        "Не удалось скопировать в буфер обмена. Закройте синхронизацию буфера в RustDesk или другой программе удалённого доступа и повторите попытку.";

    private const int MaxAttempts = 60;
    private const int RetryDelayMs = 50;
    private const uint CfDib = 8;
    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;

    private static IntPtr _ownerHwnd;

    public static async Task<bool> TrySetImageAsync(BitmapSource image)
    {
        var t0 = PerfLog.Start();
        byte[] dib;
        try
        {
            EnsureOwner();
            dib = ToDib(image);
        }
        catch (Exception ex)
        {
            PerfLog.Log($"clipboard: подготовка изображения не удалась: {ex.Message}");
            return false;
        }

        PerfLog.End($"clipboard: подготовка DIB ({dib.Length / 1024} КБ)", t0);
        var owner = _ownerHwnd;
        return await Task.Run(() => SetData(owner, CfDib, dib)).ConfigureAwait(true);
    }

    public static async Task<bool> TrySetTextAsync(string text)
    {
        EnsureOwner();
        var owner = _ownerHwnd;
        var bytes = System.Text.Encoding.Unicode.GetBytes(text + "\0");
        return await Task.Run(() => SetData(owner, CfUnicodeText, bytes)).ConfigureAwait(true);
    }

    private static bool SetData(IntPtr owner, uint format, byte[] data)
    {
        var t0 = PerfLog.Start();
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            if (!OpenClipboard(owner))
            {
                Thread.Sleep(RetryDelayMs);
                continue;
            }

            try
            {
                EmptyClipboard();
                var h = GlobalAlloc(GmemMoveable, (UIntPtr)data.Length);
                if (h == IntPtr.Zero) return false;
                var p = GlobalLock(h);
                if (p == IntPtr.Zero)
                {
                    GlobalFree(h);
                    return false;
                }

                Marshal.Copy(data, 0, p, data.Length);
                GlobalUnlock(h);
                if (SetClipboardData(format, h) == IntPtr.Zero)
                {
                    GlobalFree(h);
                    return false;
                }

                PerfLog.End($"clipboard: записано (попыток: {attempt + 1})", t0);
                return true;
            }
            finally
            {
                CloseClipboard();
            }
        }

        PerfLog.End("clipboard: буфер занят, отказ", t0);
        return false;
    }

    // Скрытое message-only окно - владелец буфера (при hwnd = NULL SetClipboardData не работает).
    private static void EnsureOwner()
    {
        if (_ownerHwnd != IntPtr.Zero) return;
        var src = new HwndSource(new HwndSourceParameters("NEXTShotClipboardOwner")
        {
            ParentWindow = new IntPtr(-3), // HWND_MESSAGE
            Width = 0,
            Height = 0
        });
        _ownerHwnd = src.Handle;
    }

    private static byte[] ToDib(BitmapSource image)
    {
        var conv = new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0);
        var w = conv.PixelWidth;
        var h = conv.PixelHeight;
        var stride = w * 4;
        var px = new byte[stride * h];
        conv.CopyPixels(px, stride, 0);

        var dib = new byte[40 + px.Length];
        BitConverter.GetBytes(40).CopyTo(dib, 0);        // biSize
        BitConverter.GetBytes(w).CopyTo(dib, 4);         // biWidth
        BitConverter.GetBytes(h).CopyTo(dib, 8);         // biHeight (снизу вверх)
        BitConverter.GetBytes((short)1).CopyTo(dib, 12); // biPlanes
        BitConverter.GetBytes((short)32).CopyTo(dib, 14); // biBitCount
        BitConverter.GetBytes(px.Length).CopyTo(dib, 20); // biSizeImage
        for (var y = 0; y < h; y++)
        {
            var dst = 40 + (h - 1 - y) * stride;
            Buffer.BlockCopy(px, y * stride, dib, dst, stride);
            for (var x = 3; x < stride; x += 4)
                dib[dst + x] = 0xFF;
        }

        return dib;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr hWndNewOwner);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalLock(IntPtr hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalUnlock(IntPtr hMem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalFree(IntPtr hMem);
}
