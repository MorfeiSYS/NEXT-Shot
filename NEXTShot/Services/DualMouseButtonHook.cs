using NEXTShot.Native;

namespace NEXTShot.Services;

/// <summary>Одновременное нажатие ЛКМ и ПКМ.</summary>
public sealed class DualMouseButtonHook : IDisposable
{
    private const int ChordWindowMs = 300;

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
        if (_hook != IntPtr.Zero) return;
        _proc = HookProc;
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLl, _proc, NativeMethods.GetModuleHandle(null), 0);
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _enabled)
        {
            var msg = wParam.ToInt32();
            switch (msg)
            {
                case NativeMethods.WmLButtonDown:
                    OnButtonDown(left: true);
                    break;
                case NativeMethods.WmRButtonDown:
                    OnButtonDown(left: false);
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

    private void OnButtonDown(bool left)
    {
        var now = Environment.TickCount64;
        if (left)
        {
            _leftHeld = true;
            _leftDownTick = now;
            if (_rightHeld && now - _rightDownTick <= ChordWindowMs)
                TryFire();
        }
        else
        {
            _rightHeld = true;
            _rightDownTick = now;
            if (_leftHeld && now - _leftDownTick <= ChordWindowMs)
                TryFire();
        }
    }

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