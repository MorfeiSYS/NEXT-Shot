using System.Text;
using System.Windows.Input;
using NEXTShot.Native;

namespace NEXTShot.Helpers;

public static class HotkeySpecHelper
{
    public const string DefaultRegion = "44";
    public const string DefaultActiveWindow = "18,44";
    public const string DefaultFullScreen = "16,44";
    public const string DefaultVideo = "17,16,44";

    public static string FormatDisplay(string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) return "—";
        var parts = spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return "—";

        var sb = new StringBuilder();
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (sb.Length > 0) sb.Append(" + ");
            sb.Append(ModifierName(parts[i]));
        }

        if (sb.Length > 0) sb.Append(" + ");
        sb.Append(KeyName(parts[^1]));
        return sb.ToString();
    }

    public static bool TryBuildFromKeyEvent(KeyEventArgs e, out string spec)
    {
        spec = "";
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin or Key.ImeProcessed)
        {
            e.Handled = true;
            return false;
        }

        var vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk is NativeMethods.VkControl or NativeMethods.VkShift or NativeMethods.VkMenu)
        {
            e.Handled = true;
            return false;
        }

        var parts = new List<string>();
        var mods = Keyboard.Modifiers;
        if (mods.HasFlag(ModifierKeys.Control)) parts.Add(NativeMethods.VkControl.ToString());
        if (mods.HasFlag(ModifierKeys.Alt)) parts.Add(NativeMethods.VkMenu.ToString());
        if (mods.HasFlag(ModifierKeys.Shift)) parts.Add(NativeMethods.VkShift.ToString());
        parts.Add(vk.ToString());
        spec = string.Join(",", parts);
        e.Handled = true;
        return true;
    }

    private static string ModifierName(string part) => part switch
    {
        "17" => "Ctrl",
        "16" => "Shift",
        "18" => "Alt",
        _ => part
    };

    private static string KeyName(string part) => part switch
    {
        "44" => "Print Screen",
        "13" => "Enter",
        "27" => "Esc",
        "32" => "Пробел",
        _ => int.TryParse(part, out var vk) ? ((Key)KeyInterop.KeyFromVirtualKey(vk)).ToString() : part
    };
}