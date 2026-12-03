using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace MacroMaker;

/// <summary>Une macro : un nom, un raccourci global optionnel et une suite d'actions.</summary>
public sealed class MacroDefinition : INotifyPropertyChanged
{
    private string _name = "Nouvelle macro";
    private string _shortcut = "";
    private bool _enabled = true;
    private bool _swallowTrigger;
    private bool _isRunning;
    private bool _isPaused;
    private string? _problem;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => Set(ref _name, value);
    }

    /// <summary>
    /// Raccourci global : « Ctrl+Alt+M », un modificateur seul (« Ctrl »), un bouton de souris
    /// (« MouseMiddle », « Ctrl+MouseLeft »)… Vide = pas de raccourci.
    /// </summary>
    public string Shortcut
    {
        get => _shortcut;
        set => Set(ref _shortcut, value);
    }

    /// <summary>Une macro désactivée ne se déclenche pas (elle reste utilisable avec « Tester »).</summary>
    public bool Enabled
    {
        get => _enabled;
        set => Set(ref _enabled, value);
    }

    /// <summary>Vrai : la touche du raccourci n'est pas transmise à l'application qui a le focus.</summary>
    public bool SwallowTrigger
    {
        get => _swallowTrigger;
        set => Set(ref _swallowTrigger, value);
    }

    public ObservableCollection<MacroAction> Actions { get; set; } = new();

    // ---- État d'exécution : jamais enregistré dans le fichier, alimente le voyant.

    [JsonIgnore]
    public bool IsRunning
    {
        get => _isRunning;
        set => Set(ref _isRunning, value);
    }

    /// <summary>Vrai quand le bouton général a suspendu toutes les macros.</summary>
    [JsonIgnore]
    public bool IsPaused
    {
        get => _isPaused;
        set => Set(ref _isPaused, value);
    }

    /// <summary>Raison pour laquelle le raccourci n'est pas actif (invalide, en double…), sinon null.</summary>
    [JsonIgnore]
    public string? Problem
    {
        get => _problem;
        set => Set(ref _problem, value);
    }

    [JsonIgnore]
    public MacroState State =>
        _isRunning ? MacroState.Running :
        !_enabled ? MacroState.Disabled :
        _isPaused ? MacroState.Paused :
        string.IsNullOrWhiteSpace(_shortcut) ? MacroState.NoShortcut :
        _problem is not null ? MacroState.Problem :
        MacroState.Armed;

    [JsonIgnore]
    public string StateText => State switch
    {
        MacroState.Running => "En cours d'exécution",
        MacroState.Disabled => "Désactivée",
        MacroState.Paused => "En pause (toutes les macros sont suspendues)",
        MacroState.NoShortcut => "Active, sans raccourci (utilisez « Tester »)",
        MacroState.Problem => _problem ?? "Raccourci invalide",
        _ => $"Active : prête sur {_shortcut.Trim()}",
    };

    /// <summary>Copie indépendante, sans raccourci (évite un conflit immédiat avec l'original).</summary>
    public MacroDefinition Duplicate() => new()
    {
        Name = $"{Name} (copie)",
        Actions = new ObservableCollection<MacroAction>(Actions.Select(action => action.Clone())),
    };

    private void Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;

        field = value;
        Raise(property);

        // Ces propriétés changent le voyant.
        if (property is nameof(Shortcut) or nameof(Enabled) or nameof(IsRunning) or nameof(IsPaused) or nameof(Problem))
        {
            Raise(nameof(State));
            Raise(nameof(StateText));
        }
    }

    private void Raise(string? property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
