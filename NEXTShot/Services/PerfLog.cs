using System.Diagnostics;
using System.IO;
using System.Windows.Threading;

namespace NEXTShot.Services;

/// <summary>Необязательный журнал замеров (Настройки → О программе). Файл: %LocalAppData%\NEXTShot\diagnostics.log.</summary>
public static class PerfLog
{
    private const long MaxBytes = 1_000_000;
    private const double StallThresholdMs = 300;
    private static readonly object Gate = new();
    private static Timer? _watchdog;
    private static int _pingInFlight;

    public static volatile bool Enabled;

    public static string FilePath => Path.Combine(AppSettings.SettingsDirectory, "diagnostics.log");

    public static void Apply(bool enabled, Dispatcher? dispatcher)
    {
        Enabled = enabled;
        _watchdog?.Dispose();
        _watchdog = null;
        if (!enabled || dispatcher is null) return;
        Log("--- диагностика включена ---");
        _watchdog = new Timer(_ => Ping(dispatcher), null, 1000, 250);
    }

    public static long Start() => Enabled ? Stopwatch.GetTimestamp() : 0;

    public static void End(string name, long t0)
    {
        if (t0 == 0) return;
        Log($"{name}: {Stopwatch.GetElapsedTime(t0).TotalMilliseconds:F0} мс");
    }

    public static void Log(string message)
    {
        if (!Enabled) return;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppSettings.SettingsDirectory);
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > MaxBytes)
                    fi.Delete();
                File.AppendAllText(FilePath,
                    $"{DateTime.Now:HH:mm:ss.fff} [{Environment.CurrentManagedThreadId}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // журнал не должен влиять на работу
        }
    }

    // Пинг UI-потока: если ответ задерживается дольше порога - это фриз интерфейса.
    private static void Ping(Dispatcher dispatcher)
    {
        if (Interlocked.CompareExchange(ref _pingInFlight, 1, 0) != 0) return;
        var t0 = Stopwatch.GetTimestamp();
        try
        {
            dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
            {
                var ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                Interlocked.Exchange(ref _pingInFlight, 0);
                if (ms > StallThresholdMs)
                    Log($"UI-поток не отвечал {ms:F0} мс");
            });
        }
        catch
        {
            Interlocked.Exchange(ref _pingInFlight, 0);
        }
    }
}
