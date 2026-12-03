using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;

namespace MacroMaker;

/// <summary>Une macro : un nom, un raccourci global optionnel et une suite d'actions.</summary>
public sealed class MacroDefinition : INotifyPropertyChanged
{
    private string _name = "Nouvelle macro";

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Notifie l'interface : la liste des macros se met à jour sans rafraîchissement manuel.</summary>
    public string Name
    {
        get => _name;
        set
        {
            if (_name == value) return;
            _name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    /// <summary>Raccourci global, par exemple « Ctrl+Alt+M ». Vide = pas de raccourci.</summary>
    public string Shortcut { get; set; } = "";

    public ObservableCollection<MacroAction> Actions { get; set; } = new();

    /// <summary>Copie indépendante, sans raccourci (évite un conflit immédiat avec l'original).</summary>
    public MacroDefinition Duplicate() => new()
    {
        Name = $"{Name} (copie)",
        Actions = new ObservableCollection<MacroAction>(Actions.Select(action => action.Clone())),
    };
}
