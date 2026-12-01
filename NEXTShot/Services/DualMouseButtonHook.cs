using System.Diagnostics;
using System.Runtime.InteropServices;
using NEXTShot.Native;

namespace NEXTShot.Services;

/// <summary>Одновременное нажатие ЛКМ и ПКМ.</summary>
public sealed class DualMouseButtonHook : IDisposable
{
    private const int ChordWindowMs = 500;

    private IntPtr _hook;
    private NativeMethods.LowLevelMouseProc? _proc;
    private bool _enabled;
    private bool _blockInFullscreen;
    private int _captureAction;
    private Action? _regionCapture;
    private Action? _fullCapture;
    private long _lastFireTick;
    private bool _leftHeld;
    private bool _rightHeld;
    private long _leftDownTick;
    private long _rightDownTick;

    public bool HookInstalled => _hook != IntPtr.Zero;

    public void Configure(AppSettings settings, Action regionCapture, Action fullCapture)
    {
        _enabled = settings.DualMouseButtonsEnabled;
        _blockInFullscreen = settings.BlockDualMouseInFullscreen;
        _captureAction = settings.DualMouseCaptureAction;
        _regionCapture = regionCapture;
        _fullCapture = fullCapture;
        EnsureInstalled();
    }

    public void Dispose()
    {
        if (_hook == IntPtr.Zero) return;
        NativeMethods.UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
        _proc = null;
    }

    private void EnsureInstalled()
    {
        _proc ??= HookProc;
        if (_hook != IntPtr.Zero) return;

        _hook = InstallMouseHook(_proc);
    }

    private static IntPtr InstallMouseHook(NativeMethods.LowLevelMouseProc proc)
    {
        var hMod = NativeMethods.GetAppModuleHandle();
        var hook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLl, proc, hMod, 0);
        if (hook != IntPtr.Zero) return hook;

        hook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLl, proc, NativeMethods.GetModuleHandle(null), 0);
        if (hook != IntPtr.Zero) return hook;

        Debug.WriteLine($"DualMouseButtonHook: SetWindowsHookEx failed, last error {Marshal.GetLastWin32Error()}");
        return IntPtr.Zero;
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _enabled)
        {
            var now = Environment.TickCount64;
            switch (wParam.ToInt32())
            {
                case NativeMethods.WmLButtonDown:
                    _leftHeld = true;
                    _leftDownTick = now;
                    TryChord();
                    break;
                case NativeMethods.WmRButtonDown:
                    _rightHeld = true;
                    _rightDownTick = now;
                    TryChord();
                    break;
                case NativeMethods.WmLButtonUp:
                    _leftHeld = false;
                    break;
                case NativeMethods.WmRButtonUp:
                    _rightHeld = false;
                    break;
            }
        }

        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void TryChord()
    {
        var left = _leftHeld || ButtonDown(NativeMethods.VkLButton);
        var right = _rightHeld || ButtonDown(NativeMethods.VkRButton);
        if (!left || !right) return;

        var now = Environment.TickCount64;
        if (_leftDownTick <= 0) _leftDownTick = now;
        if (_rightDownTick <= 0) _rightDownTick = now;

        if (Math.Abs(_leftDownTick - _rightDownTick) > ChordWindowMs)
            return;

        TryFire();
    }

    private static bool ButtonDown(int vk) => (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

    private void TryFire()
    {
        var now = Environment.TickCount64;
        if (now - _lastFireTick < 500) return;
        _lastFireTick = now;

        if (_blockInFullscreen && FullscreenAppDetector.IsForegroundLikelyFullscreen())
            return;

        if (_captureAction == 1)
            _fullCapture?.Invoke();
        else
            _regionCapture?.Invoke();
    }
}