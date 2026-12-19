using System;
using Microsoft.Win32;

namespace TNDrop.Platform;

/// <summary>
/// Reads Windows' "Transparency effects" switch (Settings > Personalization > Colors).
/// The glass shelf theme turns its panel opaque when this is off, so text keeps its contrast.
/// </summary>
public static class WindowsTransparency
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string ValueName = "EnableTransparency";

    /// <summary>False only when the registry value is 0. A missing or unreadable value counts as
    /// enabled (Windows' own default), and no exception leaves this method.</summary>
    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
            return !(key?.GetValue(ValueName) is int v && v == 0);
        }
        catch (Exception)
        {
            return true;
        }
    }
}
