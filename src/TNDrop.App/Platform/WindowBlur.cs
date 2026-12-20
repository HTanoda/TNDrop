using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using TNDrop.Core;
using TNDrop.Services;

namespace TNDrop.Platform;

/// <summary>
/// Frosted-glass backdrop for the glass shelf (v1.9, design 3.7): the undocumented but long-stable
/// SetWindowCompositionAttribute acrylic, plus a window region that keeps the blur inside the
/// panel's rounded corners (the acrylic fills the whole rectangle of the layered window).
/// Every native call is wrapped: a failure logs one line and returns false, never throws.
/// </summary>
internal static class WindowBlur
{
    private const string Module = "WindowBlur";
    private const int WCA_ACCENT_POLICY = 19;
    private const int ACCENT_DISABLED = 0;
    private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
    // Nearly transparent white: the tint comes from the panel's own 35% ground, the acrylic only blurs (design 3.7).
    private const uint AcrylicGradientColor = 0x01FFFFFF;

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy { public int AccentState, AccentFlags; public uint GradientColor; public int AnimationId; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData { public int Attribute; public IntPtr Data; public int SizeOfData; }

    [DllImport("user32.dll")]
    private static extern bool SetWindowCompositionAttribute(IntPtr hWnd, ref WindowCompositionAttributeData data);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

    /// <summary>Blur only the glass shelf, and only while Windows' transparency effects are on.</summary>
    internal static bool ShouldBlur(ShelfTheme theme, bool transparencyEnabled)
        => theme == ShelfTheme.Glass && transparencyEnabled;

    /// <summary>Region rectangle and corner ellipse size, in physical pixels (window coordinates).</summary>
    internal readonly record struct RegionSpec(int Left, int Top, int Right, int Bottom, int EllipseW, int EllipseH);

    /// <summary>
    /// CreateRoundRectRgn rounds all four corners. A square corner is made by pushing that side of
    /// the region past the window edge by the radius, so only the rounded part stays visible.
    /// </summary>
    internal static RegionSpec ComputeRegion(int w, int h, CornerRadius corners, double dpiScale)
    {
        // w, h are the real window size in pixels; only the radius is scaled from DIP.
        var r = (int)Math.Round(Math.Max(Math.Max(corners.TopLeft, corners.TopRight),
            Math.Max(corners.BottomLeft, corners.BottomRight)) * dpiScale);
        var left = corners.TopLeft == 0 && corners.BottomLeft == 0 ? -r : 0;
        var right = corners.TopRight == 0 && corners.BottomRight == 0 ? w + r : w;
        return new RegionSpec(left, 0, right, h, 2 * r, 2 * r);
    }

    /// <summary>Applies (or removes) acrylic and the rounded region. False on any failure.</summary>
    internal static bool Apply(IntPtr hwnd, bool blur, CornerRadius corners, double dpiScale)
    {
        try
        {
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }

            var ok = SetAccent(hwnd, blur);
            if (blur)
            {
                ok = ok && CutRegion(hwnd, corners, dpiScale);
                if (!ok)
                {
                    // Keep the current look: no acrylic without the rounded region (it would fill the square corners).
                    SetAccent(hwnd, false);
                    SetWindowRgn(hwnd, IntPtr.Zero, true);
                }
            }
            else
            {
                SetWindowRgn(hwnd, IntPtr.Zero, true);
            }

            if (!ok)
            {
                FileLogger.Instance?.Warn(Module, "blur: failed");
            }
            else
            {
                _regionFailLogged = false;
            }

            return ok;
        }
        catch (Exception ex)
        {
            FileLogger.Instance?.Warn(Module, $"blur: failed ({ex.GetType().Name}: {ex.Message})");
            return false;
        }
    }

    // Logs a failed re-cut once per failure streak, not on every SizeChanged.
    private static bool _regionFailLogged;

    /// <summary>Re-cuts only the region (size or DPI changed while blurred).</summary>
    internal static bool UpdateRegion(IntPtr hwnd, CornerRadius corners, double dpiScale)
    {
        try
        {
            var ok = hwnd != IntPtr.Zero && CutRegion(hwnd, corners, dpiScale);
            if (ok)
            {
                _regionFailLogged = false;
            }
            else if (!_regionFailLogged)
            {
                _regionFailLogged = true;
                FileLogger.Instance?.Warn(Module, "blur: failed (region)");
            }

            return ok;
        }
        catch (Exception ex)
        {
            if (!_regionFailLogged)
            {
                _regionFailLogged = true;
                FileLogger.Instance?.Warn(Module, $"blur: failed ({ex.GetType().Name}: {ex.Message})");
            }

            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

    private static bool CutRegion(IntPtr hwnd, CornerRadius corners, double dpiScale)
    {
        if (!GetWindowRect(hwnd, out var rc) || rc.Right <= rc.Left || rc.Bottom <= rc.Top)
        {
            return false;
        }

        return SetRegion(hwnd, ComputeRegion(rc.Right - rc.Left, rc.Bottom - rc.Top, corners, dpiScale));
    }

    private static bool SetAccent(IntPtr hwnd, bool blur)
    {
        var accent = new AccentPolicy
        {
            AccentState = blur ? ACCENT_ENABLE_ACRYLICBLURBEHIND : ACCENT_DISABLED,
            GradientColor = blur ? AcrylicGradientColor : 0,
        };
        var size = Marshal.SizeOf(accent);
        var ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, ptr, false);
            var data = new WindowCompositionAttributeData { Attribute = WCA_ACCENT_POLICY, Data = ptr, SizeOfData = size };
            return SetWindowCompositionAttribute(hwnd, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    private static bool SetRegion(IntPtr hwnd, RegionSpec r)
    {
        var rgn = CreateRoundRectRgn(r.Left, r.Top, r.Right, r.Bottom, r.EllipseW, r.EllipseH);
        if (rgn == IntPtr.Zero)
        {
            return false;
        }

        // On success the system owns the region; only a failed call leaves it ours to delete.
        if (SetWindowRgn(hwnd, rgn, true) == 0)
        {
            DeleteObject(rgn);
            return false;
        }

        return true;
    }
}
