using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using TNDrop.Core;
using TNDrop.Services;

namespace TNDrop.Platform;

public enum HotKeyRegistration { Off, Registered, InUse, Failed }

/// <summary>
/// Global shelf hot key: RegisterHotKey on a message-only window. The production constructor
/// must run on a thread with a Dispatcher (the UI thread); <see cref="Pressed"/> is raised there.
/// </summary>
public sealed class GlobalHotKey : IDisposable
{
    private const string Module = "hotkey";
    private const int WM_HOTKEY = 0x0312;
    private const int HotKeyId = 1;
    private const int ErrorHotKeyAlreadyRegistered = 1409;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly FileLogger? _log;
    private readonly HwndSource? _source;
    private readonly HwndSourceHook? _hook;
    private readonly Func<uint, uint, int> _register;
    private readonly Func<bool> _unregister;
    private bool _registered;
    private bool _disposed;

    public event Action? Pressed;

    public HotKeyRegistration Current { get; private set; } = HotKeyRegistration.Off;

    public GlobalHotKey(FileLogger? log)
    {
        _log = log;
        // Message-only window (parent HWND_MESSAGE): never shown, no z-order, no broadcast messages.
        _source = new HwndSource(new HwndSourceParameters("TNDropHotKey") { ParentWindow = HWND_MESSAGE });
        _hook = WndProc;
        _source.AddHook(_hook);
        _register = (mod, vk) =>
            RegisterHotKey(_source.Handle, HotKeyId, mod, vk) ? 0 : Marshal.GetLastPInvokeError();
        _unregister = () => UnregisterHotKey(_source.Handle, HotKeyId);
    }

    /// <summary>Test constructor: no window, no real RegisterHotKey. register returns 0 or a Win32 error code.</summary>
    internal GlobalHotKey(Func<uint, uint, int> register, Func<bool> unregister)
    {
        _register = register;
        _unregister = unregister;
    }

    /// <summary>
    /// Replaces the registered key. Always unregisters first and never restores the old key on
    /// failure, so the settings UI and the key that actually works cannot diverge.
    /// </summary>
    public HotKeyRegistration SetKey(ShelfHotKey key)
    {
        if (_registered)
        {
            if (!_unregister())
                Info($"UnregisterHotKey failed (Win32 error {Marshal.GetLastPInvokeError()})");
            _registered = false;
        }

        var resolved = HotKeyMap.Resolve(key);
        if (resolved is null)
        {
            Current = HotKeyRegistration.Off;
            Info("hot key off");
            return Current;
        }

        var error = _register(resolved.Value.Modifiers, resolved.Value.VirtualKey);
        if (error == 0)
        {
            _registered = true;
            Current = HotKeyRegistration.Registered;
            Info($"registered {key}");
        }
        else
        {
            Current = error == ErrorHotKeyAlreadyRegistered ? HotKeyRegistration.InUse : HotKeyRegistration.Failed;
            Info($"RegisterHotKey failed for {key} (Win32 error {error})");
        }
        return Current;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HotKeyId)
        {
            handled = true;
            Pressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    private void Info(string message) => (_log ?? FileLogger.Instance)?.Info(Module, message);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_registered)
        {
            _unregister();
            _registered = false;
        }
        if (_source is not null)
        {
            _source.RemoveHook(_hook!);
            _source.Dispose();
        }
    }
}
