using System.Text.Json.Serialization;

namespace MacroMaker;

/// <summary>Types d'actions autorisés dans une macro (volontairement limités).</summary>
// Sérialisé en texte ("Key") plutôt qu'en nombre : fichier lisible et robuste aux réordonnancements.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActionKind
{
    Key,
    Text,
    Pause,
}
