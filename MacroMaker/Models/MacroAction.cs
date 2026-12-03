namespace MacroMaker;

/// <summary>Une étape d'une macro : touche, texte, clic de souris ou pause.</summary>
public sealed class MacroAction
{
    public const int MaxPauseMs = 60_000;

    public ActionKind Kind { get; set; }

    /// <summary>
    /// Touche ou combinaison (Key), bouton de souris tel que « MouseLeft » (Mouse) ou texte à saisir (Text).
    /// Inutilisé pour une pause.
    /// </summary>
    public string Value { get; set; } = "";

    /// <summary>Durée de la pause en millisecondes (Pause uniquement).</summary>
    public int DelayMs { get; set; } = 500;

    public MacroAction Clone() => new() { Kind = Kind, Value = Value, DelayMs = DelayMs };

    /// <summary>Libellé affiché dans la liste des actions.</summary>
    public override string ToString() => Kind switch
    {
        ActionKind.Key => $"Touche : {Value}",
        ActionKind.Text => $"Texte : {Value}",
        ActionKind.Mouse => $"Souris : {Value}",
        _ => $"Pause : {DelayMs} ms",
    };
}
