using System.Diagnostics.CodeAnalysis;

namespace MacroMaker;

/// <summary>Modificateurs d'une combinaison de touches.</summary>
[Flags]
public enum KeyModifiers : uint
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>
/// Combinaison « modificateurs + touche » lue depuis un texte comme « Ctrl+Alt+M », « Ctrl »
/// (modificateur seul) ou « Ctrl+MouseMiddle » (bouton de souris).
/// Classe sans dépendance à WPF ni à Windows : elle est donc testable partout.
/// </summary>
/// <remarks>
/// Pour un modificateur seul (« Ctrl+Alt »), le dernier modificateur dans l'ordre Ctrl, Alt, Shift, Win
/// joue le rôle de « touche » et les autres restent dans <see cref="Modifiers"/> : l'ordre de saisie
/// n'a ainsi aucune importance pour comparer deux combinaisons.
/// </remarks>
public sealed record KeyChord(KeyModifiers Modifiers, ushort VirtualKey)
{
    // Codes de touches virtuelles Windows (les boutons de souris ont aussi les leurs).
    public const ushort VkMouseLeft = 0x01;
    public const ushort VkMouseRight = 0x02;
    public const ushort VkMouseMiddle = 0x04;
    public const ushort VkMouseX1 = 0x05;
    public const ushort VkMouseX2 = 0x06;
    public const ushort VkShift = 0x10;
    public const ushort VkControl = 0x11;
    public const ushort VkAlt = 0x12;
    public const ushort VkWin = 0x5B;

    private static readonly Dictionary<string, ushort> KeyCodes = BuildKeyTable();

    // Touches « étendues » : sans ce drapeau, SendInput émettrait celles du pavé numérique.
    private static readonly HashSet<ushort> ExtendedKeys = new()
    {
        0x21, 0x22, 0x23, 0x24, // PageUp, PageDown, End, Home
        0x25, 0x26, 0x27, 0x28, // flèches
        0x2D, 0x2E,             // Insert, Delete
    };

    /// <summary>Vrai si la « touche » est un bouton de souris.</summary>
    public bool IsMouse => VirtualKey is 0x01 or 0x02 or 0x04 or 0x05 or 0x06;

    /// <summary>Vrai pour un modificateur utilisé seul (« Ctrl », « Ctrl+Alt »…).</summary>
    public bool IsModifierOnly => ModifierOf(VirtualKey) != KeyModifiers.None;

    /// <summary>Tous les modificateurs de la combinaison, y compris celui qui joue le rôle de touche.</summary>
    public KeyModifiers AllModifiers => Modifiers | ModifierOf(VirtualKey);

    public bool IsExtended => ExtendedKeys.Contains(VirtualKey);

    /// <summary>Codes des touches de modificateur à presser, dans un ordre fixe.</summary>
    public IReadOnlyList<ushort> ModifierVirtualKeys => VirtualKeysOf(Modifiers);

    /// <summary>Modificateur correspondant à un code de touche (None si ce n'est pas un modificateur).</summary>
    public static KeyModifiers ModifierOf(ushort virtualKey) => virtualKey switch
    {
        VkControl => KeyModifiers.Control,
        VkAlt => KeyModifiers.Alt,
        VkShift => KeyModifiers.Shift,
        VkWin => KeyModifiers.Win,
        _ => KeyModifiers.None,
    };

    /// <param name="spec">Texte à analyser, par exemple « Ctrl+Alt+M », « F5 » ou « Ctrl ».</param>
    /// <param name="isTrigger">
    /// Vrai pour un raccourci qui déclenche une macro : une touche seule est alors refusée
    /// (elle volerait la frappe normale), de même que les clics gauche/droit seuls.
    /// </param>
    /// <param name="error">Explication en français si l'analyse échoue.</param>
    public static bool TryParse(string? spec, bool isTrigger, [NotNullWhen(true)] out KeyChord? chord, out string error)
    {
        chord = null;
        var modifiers = KeyModifiers.None;
        ushort? key = null;

        string[] parts = (spec ?? "").Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            error = "Saisissez une touche, un modificateur ou un bouton de souris.";
            return false;
        }

        foreach (string part in parts)
        {
            if (TryParseModifier(part, out KeyModifiers modifier))
            {
                modifiers |= modifier;
            }
            else if (KeyCodes.TryGetValue(part, out ushort code))
            {
                if (key is not null)
                {
                    error = "Une seule touche (ou un seul bouton) est autorisée, en plus des modificateurs.";
                    return false;
                }

                key = code;
            }
            else
            {
                error = $"Touche inconnue : « {part} ».";
                return false;
            }
        }

        if (key is null)
        {
            // Tous les éléments sont des modificateurs : le dernier (ordre fixe) devient la « touche ».
            KeyModifiers last = LastModifier(modifiers);
            key = VirtualKeysOf(last)[0];
            modifiers &= ~last;
        }
        else if (isTrigger && modifiers == KeyModifiers.None && !TryAllowBare(key.Value, out error))
        {
            return false;
        }

        chord = new KeyChord(modifiers, key.Value);
        error = "";
        return true;
    }

    /// <summary>Touche seule comme déclencheur : interdite, sauf certains boutons de souris.</summary>
    private static bool TryAllowBare(ushort key, out string error)
    {
        error = "";
        switch (key)
        {
            case VkMouseMiddle or VkMouseX1 or VkMouseX2:
                return true;
            case VkMouseLeft or VkMouseRight:
                error = "Un clic gauche ou droit seul est interdit comme raccourci (vous ne pourriez plus cliquer) : ajoutez un modificateur, par exemple Ctrl+MouseLeft.";
                return false;
            default:
                error = "Ajoutez au moins un modificateur (Ctrl, Alt, Shift ou Win), ou utilisez un modificateur seul.";
                return false;
        }
    }

    private static bool TryParseModifier(string name, out KeyModifiers modifier)
    {
        modifier = name.ToLowerInvariant() switch
        {
            "ctrl" or "control" => KeyModifiers.Control,
            "alt" => KeyModifiers.Alt,
            "shift" or "maj" => KeyModifiers.Shift,
            "win" or "windows" => KeyModifiers.Win,
            _ => KeyModifiers.None,
        };
        return modifier != KeyModifiers.None;
    }

    /// <summary>Ordre fixe : Ctrl, Alt, Shift, Win.</summary>
    private static readonly (KeyModifiers Flag, ushort Key)[] ModifierOrder =
    {
        (KeyModifiers.Control, VkControl),
        (KeyModifiers.Alt, VkAlt),
        (KeyModifiers.Shift, VkShift),
        (KeyModifiers.Win, VkWin),
    };

    private static KeyModifiers LastModifier(KeyModifiers modifiers)
    {
        KeyModifiers last = KeyModifiers.None;
        foreach ((KeyModifiers flag, _) in ModifierOrder)
        {
            if (modifiers.HasFlag(flag)) last = flag;
        }

        return last;
    }

    private static IReadOnlyList<ushort> VirtualKeysOf(KeyModifiers modifiers)
    {
        var keys = new List<ushort>();
        foreach ((KeyModifiers flag, ushort key) in ModifierOrder)
        {
            if (modifiers.HasFlag(flag)) keys.Add(key);
        }

        return keys;
    }

    /// <summary>Noms acceptés (insensibles à la casse) → code de touche virtuelle Windows.</summary>
    private static Dictionary<string, ushort> BuildKeyTable()
    {
        var table = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase)
        {
            ["Enter"] = 0x0D, ["Return"] = 0x0D,
            ["Tab"] = 0x09,
            ["Space"] = 0x20,
            ["Esc"] = 0x1B, ["Escape"] = 0x1B,
            ["Backspace"] = 0x08, ["Back"] = 0x08,
            ["Delete"] = 0x2E, ["Del"] = 0x2E,
            ["Insert"] = 0x2D, ["Ins"] = 0x2D,
            ["Home"] = 0x24,
            ["End"] = 0x23,
            ["PageUp"] = 0x21, ["PgUp"] = 0x21,
            ["PageDown"] = 0x22, ["PgDn"] = 0x22,
            ["Left"] = 0x25, ["Up"] = 0x26, ["Right"] = 0x27, ["Down"] = 0x28,
            ["PrintScreen"] = 0x2C,
            ["Pause"] = 0x13,
            ["Plus"] = 0xBB, ["Comma"] = 0xBC, ["Minus"] = 0xBD, ["Period"] = 0xBE,

            // Boutons de souris
            ["MouseLeft"] = VkMouseLeft,
            ["MouseRight"] = VkMouseRight,
            ["MouseMiddle"] = VkMouseMiddle,
            ["Mouse4"] = VkMouseX1, ["XButton1"] = VkMouseX1,
            ["Mouse5"] = VkMouseX2, ["XButton2"] = VkMouseX2,
        };

        // Lettres : le code de touche virtuelle est le code ASCII de la majuscule.
        for (char c = 'A'; c <= 'Z'; c++) table[c.ToString()] = c;

        // Chiffres : « 1 » et « D1 » désignent la touche 1 (jamais une valeur numérique d'énumération).
        for (char c = '0'; c <= '9'; c++)
        {
            table[c.ToString()] = c;
            table["D" + c] = c;
        }

        for (int i = 0; i <= 9; i++) table["NumPad" + i] = (ushort)(0x60 + i);
        for (int i = 1; i <= 24; i++) table["F" + i] = (ushort)(0x6F + i);

        return table;
    }
}
