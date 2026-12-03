namespace MacroMaker;

/// <summary>
/// Cœur des déclencheurs : reçoit chaque pression/relâchement (clavier ou souris), détecte les
/// combinaisons enregistrées et dit s'il faut bloquer l'événement.
/// Aucune dépendance à Windows : le hook système (GlobalInputHook) ne fait que l'alimenter.
/// </summary>
public sealed class TriggerEngine
{
    private sealed record Binding(KeyChord Chord, bool Swallow, Func<bool> IsEnabled, Action Triggered);

    private static readonly ushort[] ModifierKeys =
    {
        KeyChord.VkControl, KeyChord.VkAlt, KeyChord.VkShift, KeyChord.VkWin,
    };

    private readonly List<Binding> _bindings = new();
    private readonly HashSet<ushort> _held = new();      // touches physiquement enfoncées
    private readonly HashSet<ushort> _swallowed = new(); // touches dont la pression a été bloquée
    private readonly Func<ushort, bool>? _isPhysicallyDown;

    /// <param name="isPhysicallyDown">
    /// Interroge l'état réel d'une touche (GetAsyncKeyState). Sert à oublier une touche dont le
    /// relâchement n'a pas été reçu (changement de bureau, verrouillage…). Facultatif.
    /// </param>
    public TriggerEngine(Func<ushort, bool>? isPhysicallyDown = null)
    {
        _isPhysicallyDown = isPhysicallyDown;
    }

    /// <summary>Quand c'est vrai, rien ne se déclenche (ex. pendant la saisie d'un raccourci).</summary>
    public bool IsSuspended { get; set; }

    /// <param name="swallow">Vrai : la touche du raccourci n'est pas transmise à l'application.</param>
    /// <param name="isEnabled">Interrogé à chaque pression : permet d'activer/désactiver sans réenregistrer.</param>
    /// <param name="triggered">Appelé dans le hook : doit rendre la main immédiatement.</param>
    public void Add(KeyChord chord, bool swallow, Func<bool> isEnabled, Action triggered) =>
        _bindings.Add(new Binding(chord, swallow, isEnabled, triggered));

    public void ClearBindings() => _bindings.Clear();

    /// <summary>Ramène les variantes gauche/droite d'un modificateur à un seul code.</summary>
    public static ushort Normalize(int virtualKey) => virtualKey switch
    {
        0xA0 or 0xA1 => KeyChord.VkShift,
        0xA2 or 0xA3 => KeyChord.VkControl,
        0xA4 or 0xA5 => KeyChord.VkAlt,
        0x5C => KeyChord.VkWin,
        _ => (ushort)virtualKey,
    };

    /// <summary>Traite un événement ; renvoie vrai s'il faut l'empêcher d'atteindre l'application.</summary>
    /// <param name="key">Code normalisé (voir <see cref="Normalize"/>) ; les boutons de souris ont les leurs.</param>
    public bool OnInput(ushort key, bool isDown)
    {
        if (!isDown)
        {
            _held.Remove(key);
            return _swallowed.Remove(key); // une pression bloquée bloque aussi son relâchement
        }

        DropStaleModifiers(key);

        // Répétition automatique d'une touche maintenue : on ne redéclenche pas, mais on continue de bloquer.
        bool isRepeat = _held.Contains(key)
            && (_swallowed.Contains(key) || _isPhysicallyDown?.Invoke(key) != false);
        if (isRepeat) return _swallowed.Contains(key);

        _held.Add(key);
        if (IsSuspended) return false;

        KeyModifiers held = HeldModifiers();
        bool swallow = false;

        foreach (Binding binding in _bindings)
        {
            if (!Matches(binding.Chord, key, held) || !binding.IsEnabled()) continue;

            binding.Triggered();
            swallow |= binding.Swallow;
        }

        if (swallow) _swallowed.Add(key);
        return swallow;
    }

    private static bool Matches(KeyChord chord, ushort key, KeyModifiers held) =>
        chord.IsModifierOnly
            // Modificateur seul : se déclenche quand le dernier modificateur du groupe est pressé, quel que soit l'ordre.
            ? KeyChord.ModifierOf(key) != KeyModifiers.None && held == chord.AllModifiers
            // Touche normale : modificateurs exactement identiques (Ctrl+Maj+M ne déclenche pas Ctrl+M).
            : key == chord.VirtualKey && held == chord.Modifiers;

    private KeyModifiers HeldModifiers()
    {
        var result = KeyModifiers.None;
        foreach (ushort modifier in ModifierKeys)
        {
            if (_held.Contains(modifier)) result |= KeyChord.ModifierOf(modifier);
        }

        return result;
    }

    private void DropStaleModifiers(ushort current)
    {
        if (_isPhysicallyDown is null) return;

        foreach (ushort modifier in ModifierKeys)
        {
            if (modifier != current && _held.Contains(modifier) && !_isPhysicallyDown(modifier))
            {
                _held.Remove(modifier);
            }
        }
    }
}
