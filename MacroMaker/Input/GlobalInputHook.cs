using System.Runtime.InteropServices;
using static MacroMaker.NativeMethods;

namespace MacroMaker;

/// <summary>
/// Hooks Windows « bas niveau » sur le clavier et la souris : alimente le <see cref="TriggerEngine"/>
/// et bloque l'événement quand le moteur le demande.
/// À créer sur le thread d'interface (il doit pomper des messages), et à libérer avec Dispose.
/// </summary>
/// <remarks>
/// Windows retire silencieusement un hook trop lent (~300 ms) : les callbacks du moteur doivent
/// donc rendre la main tout de suite (la fenêtre principale reporte le vrai travail).
/// </remarks>
public sealed class GlobalInputHook : IDisposable
{
    private readonly TriggerEngine _engine;

    // Gardés dans des champs : sinon le ramasse-miettes libérerait les délégués alors que Windows les appelle encore.
    private readonly LowLevelHookProc _keyboardProc;
    private readonly LowLevelHookProc _mouseProc;

    private IntPtr _keyboardHook;
    private IntPtr _mouseHook;

    public GlobalInputHook(TriggerEngine engine)
    {
        _engine = engine;
        _keyboardProc = KeyboardProc;
        _mouseProc = MouseProc;

        IntPtr module = GetModuleHandle(null);
        _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, module, 0);
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, module, 0);

        if (_keyboardHook == IntPtr.Zero || _mouseHook == IntPtr.Zero)
        {
            int code = Marshal.GetLastWin32Error();
            Dispose();
            throw new InvalidOperationException($"Impossible d'installer la surveillance du clavier et de la souris (code {code}).");
        }
    }

    public void Dispose()
    {
        if (_keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(_keyboardHook);
        if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook);
        _keyboardHook = IntPtr.Zero;
        _mouseHook = IntPtr.Zero;
    }

    private IntPtr KeyboardProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

                // Les frappes simulées par nos macros (flag « injecté ») sont ignorées : pas de boucle infinie.
                if ((data.flags & LLKHF_INJECTED) == 0)
                {
                    int message = wParam.ToInt32();
                    bool isDown = message is WM_KEYDOWN or WM_SYSKEYDOWN;
                    if (_engine.OnInput(TriggerEngine.Normalize((int)data.vkCode), isDown)) return (IntPtr)1;
                }
            }
            catch
            {
                // Un hook ne doit jamais lever d'exception : au pire, l'événement passe normalement.
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);

                if ((data.flags & LLMHF_INJECTED) == 0
                    && TryGetButton(wParam.ToInt32(), data.mouseData, out ushort button, out bool isDown)
                    && _engine.OnInput(button, isDown))
                {
                    return (IntPtr)1;
                }
            }
            catch
            {
                // Voir KeyboardProc.
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    /// <summary>Traduit un message souris en « touche » (1, 2, 4, 5, 6) ; les mouvements et la molette sont ignorés.</summary>
    private static bool TryGetButton(int message, uint mouseData, out ushort button, out bool isDown)
    {
        isDown = message is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_XBUTTONDOWN;
        button = message switch
        {
            WM_LBUTTONDOWN or WM_LBUTTONUP => KeyChord.VkMouseLeft,
            WM_RBUTTONDOWN or WM_RBUTTONUP => KeyChord.VkMouseRight,
            WM_MBUTTONDOWN or WM_MBUTTONUP => KeyChord.VkMouseMiddle,
            WM_XBUTTONDOWN or WM_XBUTTONUP => (mouseData >> 16) == XBUTTON1 ? KeyChord.VkMouseX1 : KeyChord.VkMouseX2,
            _ => (ushort)0,
        };
        return button != 0;
    }
}
