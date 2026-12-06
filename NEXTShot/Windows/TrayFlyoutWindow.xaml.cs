using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NEXTShot.Windows;

public partial class TrayFlyoutWindow : Window
{
    private bool _closing;
    private long _lastHideTick;

    public TrayFlyoutWindow()
    {
        InitializeComponent();
        VersionText.Text = GetVersionLabel();
        LoadHeaderIcon();
    }

    public event Action? RegionRequested;
    public event Action? WindowRequested;
    public event Action? FullRequested;
    public event Action? VideoRequested;
    public event Action? SettingsRequested;
    public event Action? ExitRequested;

    public void SetVideoActive(bool active)
    {
        TxtVideo.Text = active ? "Остановить запись" : "Запись видео";
        IconVideo.Text = active ? "\uE71A" : "\uE714";
    }

    public void Toggle()
    {
        if (IsVisible && !_closing)
        {
            HideAnimated();
            return;
        }
        // клик по иконке трея сначала деактивирует (скрывает) окно - не открывать заново
        if (Environment.TickCount64 - _lastHideTick < 300) return;
        ShowAnimated();
    }

    public void ShowAnimated()
    {
        _closing = false;
        Opacity = 0;
        CardScale.ScaleX = 0.92;
        CardScale.ScaleY = 0.92;
        CardSlide.Y = 12;
        foreach (var el in AnimatedElements())
            el.Opacity = 0;

        PositionNearCursor();
        Show();
        Activate();
        Focus();

        var open = new Storyboard();
        AddOpacity(open, this, 1, 0.22);
        AddScale(open, CardScale, 1, 0.28);
        AddTranslateY(open, CardSlide, 0, 0.28);
        var delay = 0.04;
        foreach (var el in AnimatedElements())
        {
            AddOpacity(open, el, 1, 0.2, delay);
            delay += 0.035;
        }
        open.Begin();
    }

    public void HideAnimated(Action? after = null)
    {
        if (_closing || !IsVisible)
        {
            RunAfter(after);
            return;
        }
        _closing = true;
        var close = new Storyboard();
        AddOpacity(close, this, 0, 0.15);
        AddScale(close, CardScale, 0.94, 0.15);
        AddTranslateY(close, CardSlide, 8, 0.15);
        close.Completed += (_, _) =>
        {
            Hide();
            _closing = false;
            _lastHideTick = Environment.TickCount64;
            RunAfter(after);
        };
        close.Begin();
    }

    // небольшая пауза, чтобы окно не попало в кадр скриншота
    private static void RunAfter(Action? action)
    {
        if (action is null) return;
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            action();
        };
        t.Start();
    }

    private void Fire(Action? handler) => HideAnimated(handler);

    private void BtnRegion_Click(object sender, RoutedEventArgs e) => Fire(RegionRequested);
    private void BtnWindow_Click(object sender, RoutedEventArgs e) => Fire(WindowRequested);
    private void BtnFull_Click(object sender, RoutedEventArgs e) => Fire(FullRequested);
    private void BtnVideo_Click(object sender, RoutedEventArgs e) => Fire(VideoRequested);
    private void BtnSettings_Click(object sender, RoutedEventArgs e) => Fire(SettingsRequested);
    private void BtnExit_Click(object sender, RoutedEventArgs e) => Fire(ExitRequested);

    private void OnDeactivated(object? sender, EventArgs e) => HideAnimated();

    private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Escape) return;
        HideAnimated();
        e.Handled = true;
    }

    private IEnumerable<UIElement> AnimatedElements()
    {
        yield return HeaderPanel;
        yield return BtnRegion;
        yield return BtnWindow;
        yield return BtnFull;
        yield return BtnVideo;
        yield return BtnSettings;
        yield return BtnExit;
    }

    #region Position

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
    }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFO mi);

    private void PositionNearCursor()
    {
        GetCursorPos(out var cursor);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        RECT work;
        if (GetMonitorInfo(MonitorFromPoint(cursor, 2), ref mi))
            work = mi.rcWork;
        else
            work = new RECT { Left = 0, Top = 0, Right = (int)SystemParameters.PrimaryScreenWidth, Bottom = (int)SystemParameters.PrimaryScreenHeight };

        var dpi = VisualTreeHelper.GetDpi(this);
        UpdateLayout();
        var w = (ActualWidth > 0 ? ActualWidth : 280) * dpi.DpiScaleX;
        var h = (ActualHeight > 0 ? ActualHeight : 320) * dpi.DpiScaleY;

        double left = cursor.X - w + 8;
        double top = cursor.Y - h - 10;
        if (left < work.Left) left = work.Left + 8;
        if (left + w > work.Right) left = work.Right - w - 8;
        if (top < work.Top) top = cursor.Y + 12;
        if (top + h > work.Bottom) top = work.Bottom - h - 8;

        Left = left / dpi.DpiScaleX;
        Top = top / dpi.DpiScaleY;
    }

    #endregion

    private void LoadHeaderIcon()
    {
        try
        {
            var decoder = BitmapDecoder.Create(new Uri("pack://application:,,,/Resources/app.ico"),
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            BitmapFrame? best = null;
            foreach (var f in decoder.Frames)
                if (best is null || f.PixelWidth > best.PixelWidth) best = f;
            if (best is not null) HeaderIcon.Source = best;
        }
        catch
        {
            // optional
        }
    }

    private static string GetVersionLabel()
    {
        var v = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return string.IsNullOrEmpty(v) ? "v1.0" : $"v{v.Split('+')[0]}";
    }

    private static void AddOpacity(Storyboard sb, DependencyObject target, double to, double sec, double beginSec = 0)
    {
        var anim = new DoubleAnimation(to, TimeSpan.FromSeconds(sec))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            BeginTime = TimeSpan.FromSeconds(beginSec)
        };
        Storyboard.SetTarget(anim, target);
        Storyboard.SetTargetProperty(anim, new PropertyPath(UIElement.OpacityProperty));
        sb.Children.Add(anim);
    }

    private static void AddScale(Storyboard sb, ScaleTransform target, double to, double sec)
    {
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var ax = new DoubleAnimation(to, TimeSpan.FromSeconds(sec)) { EasingFunction = ease };
        Storyboard.SetTarget(ax, target);
        Storyboard.SetTargetProperty(ax, new PropertyPath(ScaleTransform.ScaleXProperty));
        sb.Children.Add(ax);
        var ay = new DoubleAnimation(to, TimeSpan.FromSeconds(sec)) { EasingFunction = ease };
        Storyboard.SetTarget(ay, target);
        Storyboard.SetTargetProperty(ay, new PropertyPath(ScaleTransform.ScaleYProperty));
        sb.Children.Add(ay);
    }

    private static void AddTranslateY(Storyboard sb, TranslateTransform target, double to, double sec)
    {
        var anim = new DoubleAnimation(to, TimeSpan.FromSeconds(sec))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(anim, target);
        Storyboard.SetTargetProperty(anim, new PropertyPath(TranslateTransform.YProperty));
        sb.Children.Add(anim);
    }
}
