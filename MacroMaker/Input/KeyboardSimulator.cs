using System.Runtime.InteropServices;
using System.Threading; // retiré des using implicites par les projets WPF
using System.Threading.Tasks;
using static MacroMaker.NativeMethods;

namespace MacroMaker;

/// <summary>Simule des frappes clavier et des clics de souris via SendInput (Windows uniquement).</summary>
public static class KeyboardSimulator
{
    private const ushort VkTab = 0x09;
    private const ushort VkReturn = 0x0D;

    // Code de touche « non attribué » : sert à masquer un relâchement de Alt/Win (voir MaskMenuKey).
    private const ushort VkUnassigned = 0xE8;

    // Shift, Ctrl, Alt (Menu), Win gauche, Win droite
    private static readonly int[] ModifierKeyCodes = { 0x10, 0x11, 0x12, 0x5B, 0x5C };

    /// <summary>
    /// Exécute une combinaison : presse les modificateurs, puis la touche ou le bouton de souris,
    /// puis relâche le tout dans l'ordre inverse. Fonctionne aussi pour un modificateur seul (« Ctrl »).
    /// </summary>
    public static void Press(KeyChord chord)
    {
        IReadOnlyList<ushort> modifiers = chord.ModifierVirtualKeys;
        var inputs = new List<INPUT>();

        foreach (ushort modifier in modifiers) inputs.Add(Key(modifier, extended: false, up: false));

        if (chord.IsMouse)
        {
            inputs.Add(Mouse(chord.VirtualKey, up: false));
            inputs.Add(Mouse(chord.VirtualKey, up: true));
        }
        else
        {
            inputs.Add(Key(chord.VirtualKey, chord.IsExtended, up: false));
            inputs.Add(Key(chord.VirtualKey, chord.IsExtended, up: true));
        }

        for (int i = modifiers.Count - 1; i >= 0; i--) inputs.Add(Key(modifiers[i], extended: false, up: true));

        Send(inputs.ToArray());
    }

    /// <summary>
    /// Insère une frappe « neutre ». Sans elle, relâcher Alt (ou Win) juste après un raccourci dont la
    /// touche a été bloquée ouvre le menu de l'application (ou le menu Démarrer).
    /// </summary>
    public static void MaskMenuKey() =>
        Send(new[] { Key(VkUnassigned, extended: false, up: false), Key(VkUnassigned, extended: false, up: true) });

    /// <summary>Saisit un texte caractère par caractère ; interruptible entre deux caractères.</summary>
    public static void TypeText(string text, CancellationToken token)
    {
        foreach (char c in text.Replace("\r\n", "\n"))
        {
            token.ThrowIfCancellationRequested();

            switch (c)
            {
                case '\n':
                case '\r':
                    PressVirtualKey(VkReturn); // un paquet Unicode « \n » ne produit pas Entrée
                    break;
                case '\t':
                    PressVirtualKey(VkTab);
                    break;
                default:
                    Send(new[] { Unicode(c, up: false), Unicode(c, up: true) });
                    break;
            }
        }
    }

    /// <summary>
    /// Attend que l'utilisateur relâche Ctrl/Alt/Shift/Win : sinon, lancée par un raccourci,
    /// la macro taperait « Ctrl+Alt+lettre » au lieu de la lettre.
    /// </summary>
    public static async Task WaitForModifierReleaseAsync(TimeSpan timeout, CancellationToken token)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (AreModifiersDown() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20, token);
        }
    }

    private static bool AreModifiersDown()
    {
        foreach (int code in ModifierKeyCodes)
        {
            if ((GetAsyncKeyState(code) & 0x8000) != 0) return true;
        }

        return false;
    }

    private static void PressVirtualKey(ushort virtualKey) =>
        Send(new[] { Key(virtualKey, extended: false, up: false), Key(virtualKey, extended: false, up: true) });

    private static INPUT Key(ushort virtualKey, bool extended, bool up)
    {
        uint flags = (extended ? KEYEVENTF_EXTENDEDKEY : 0u) | (up ? KEYEVENTF_KEYUP : 0u);
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = virtualKey,
                    wScan = (ushort)MapVirtualKey(virtualKey, 0), // code de balayage : meilleure compatibilité
                    dwFlags = flags,
                },
            },
        };
    }

    /// <summary>Appui ou relâchement d'un bouton de souris, à la position actuelle du curseur.</summary>
    private static INPUT Mouse(ushort button, bool up)
    {
        (uint flags, uint data) = button switch
        {
            KeyChord.VkMouseLeft => (up ? MOUSEEVENTF_LEFTUP : MOUSEEVENTF_LEFTDOWN, 0u),
            KeyChord.VkMouseRight => (up ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_RIGHTDOWN, 0u),
            KeyChord.VkMouseMiddle => (up ? MOUSEEVENTF_MIDDLEUP : MOUSEEVENTF_MIDDLEDOWN, 0u),
            KeyChord.VkMouseX1 => (up ? MOUSEEVENTF_XUP : MOUSEEVENTF_XDOWN, XBUTTON1),
            _ => (up ? MOUSEEVENTF_XUP : MOUSEEVENTF_XDOWN, XBUTTON2),
        };

        return new INPUT
        {
            type = INPUT_MOUSE,
            U = new InputUnion { mi = new MOUSEINPUT { dwFlags = flags, mouseData = data } },
        };
    }

    private static INPUT Unicode(char c, bool up) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wScan = c,
                dwFlags = KEYEVENTF_UNICODE | (up ? KEYEVENTF_KEYUP : 0u),
            },
        },
    };

    private static void Send(INPUT[] inputs)
    {
        uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        if (sent != inputs.Length)
        {
            throw new InvalidOperationException(
                $"Windows a refusé l'envoi d'une frappe (code {Marshal.GetLastWin32Error()}). " +
                "Vérifiez que l'application cible n'est pas exécutée en administrateur.");
        }
    }
}
