namespace MacroMaker;

/// <summary>État affiché par le voyant de chaque macro.</summary>
public enum MacroState
{
    /// <summary>Désactivée par l'utilisateur (voyant gris).</summary>
    Disabled,

    /// <summary>Active, mais sans raccourci : utilisable seulement avec « Tester » (voyant vide).</summary>
    NoShortcut,

    /// <summary>Active et prête à se déclencher (voyant vert).</summary>
    Armed,

    /// <summary>En cours d'exécution (voyant orange clignotant).</summary>
    Running,

    /// <summary>Active, mais toutes les macros sont suspendues (voyant jaune).</summary>
    Paused,

    /// <summary>Raccourci invalide ou déjà utilisé (voyant rouge).</summary>
    Problem,
}
