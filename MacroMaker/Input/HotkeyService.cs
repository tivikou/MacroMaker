using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using static MacroMaker.NativeMethods;

namespace MacroMaker;

/// <summary>Enregistre des raccourcis globaux Windows (RegisterHotKey) pour une fenêtre WPF.</summary>
public sealed class HotkeyService : IDisposable
{
    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _callbacks = new();
    private int _nextId;

    public HotkeyService(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).EnsureHandle();
        _source = HwndSource.FromHwnd(handle)
            ?? throw new InvalidOperationException("Impossible d'obtenir le handle de la fenêtre.");
        _source.AddHook(WndProc);
    }

    /// <summary>Enregistre un raccourci ; en cas d'échec, <paramref name="error"/> dit pourquoi.</summary>
    public bool TryRegister(KeyChord chord, Action callback, out string error)
    {
        int id = ++_nextId;
        if (!RegisterHotKey(_source.Handle, id, (uint)chord.Modifiers | MOD_NOREPEAT, chord.VirtualKey))
        {
            int code = Marshal.GetLastWin32Error();
            error = code == ERROR_HOTKEY_ALREADY_REGISTERED
                ? "est déjà utilisé par Windows ou une autre application"
                : $"a été refusé par Windows (code {code})";
            return false;
        }

        _callbacks[id] = callback;
        error = "";
        return true;
    }

    public void Dispose()
    {
        foreach (int id in _callbacks.Keys) UnregisterHotKey(_source.Handle, id);
        _callbacks.Clear();
        _source.RemoveHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _callbacks.TryGetValue(wParam.ToInt32(), out Action? callback))
        {
            handled = true;
            callback();
        }

        return IntPtr.Zero;
    }
}
