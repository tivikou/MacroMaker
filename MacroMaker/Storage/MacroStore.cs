using System.IO; // retiré des using implicites par les projets WPF
using System.Text.Json;

namespace MacroMaker;

/// <summary>Lecture et écriture des macros dans un fichier JSON local.</summary>
public sealed class MacroStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _path;

    /// <param name="filePath">Chemin du fichier ; par défaut %LOCALAPPDATA%\MacroMaker\macros.json.</param>
    public MacroStore(string? filePath = null)
    {
        _path = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MacroMaker",
            "macros.json");
    }

    /// <summary>
    /// Charge les macros. Si le fichier est illisible, il est copié en .bak (pour qu'un
    /// enregistrement ultérieur ne le détruise pas) puis une exception explicite est levée.
    /// </summary>
    public List<MacroDefinition> Load()
    {
        if (!File.Exists(_path)) return new();

        try
        {
            return JsonSerializer.Deserialize<List<MacroDefinition>>(File.ReadAllText(_path), JsonOptions) ?? new();
        }
        catch (JsonException)
        {
            string backup = $"{_path}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.bak";
            File.Copy(_path, backup, overwrite: true);
            throw new InvalidDataException($"Le fichier de macros est illisible. Une copie a été conservée : {backup}");
        }
    }

    /// <summary>Écrit dans un fichier temporaire puis le substitue : jamais de fichier à moitié écrit.</summary>
    public void Save(IEnumerable<MacroDefinition> macros)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);

        string temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(macros, JsonOptions));
        File.Move(temporary, _path, overwrite: true);
    }
}
