using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MacroMaker;

/// <summary>Fenêtre principale : liste des macros, édition des actions, test et enregistrement.</summary>
public partial class MainWindow : Window
{
    private const string AppTitle = "MacroMaker";

    /// <summary>Arrêt d'urgence global : fonctionne même quand une autre application a le focus.</summary>
    private const string StopShortcut = "Ctrl+Alt+Esc";

    /// <summary>Délai avant un test, pour avoir le temps de cliquer dans l'application cible.</summary>
    private const int TestCountdownSeconds = 3;

    private readonly MacroStore _store = new();
    private readonly ObservableCollection<MacroDefinition> _macros = new();
    private readonly MacroRunner _runner = new();
    private HotkeyService? _hotkeys;
    private bool _isLoadingSelection;
    private bool _isDirty;

    public MainWindow()
    {
        InitializeComponent();

        LoadMacros();
        MacroList.ItemsSource = _macros;
        if (_macros.Count == 0) CreateMacro();
        SetDirty(false);

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private MacroDefinition? CurrentMacro => MacroList.SelectedItem as MacroDefinition;

    // ---------------------------------------------------------------- cycle de vie

    private void LoadMacros()
    {
        try
        {
            foreach (MacroDefinition macro in _store.Load()) _macros.Add(macro);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Chargement", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        List<string> problems = RegisterHotkeys();
        if (problems.Count > 0) ShowStatus("Raccourcis non activés :\n" + string.Join("\n", problems));
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_isDirty)
        {
            MessageBoxResult answer = MessageBox.Show(
                "Enregistrer les modifications avant de quitter ?", AppTitle,
                MessageBoxButton.YesNoCancel, MessageBoxImage.Question);

            if (answer == MessageBoxResult.Cancel || (answer == MessageBoxResult.Yes && !Save()))
            {
                e.Cancel = true;
                return;
            }
        }

        _runner.Stop();
        _hotkeys?.Dispose();
    }

    private void SetDirty(bool dirty)
    {
        _isDirty = dirty;
        Title = dirty ? $"{AppTitle} *" : AppTitle;
    }

    private void ShowStatus(string message) => StatusText.Text = message;

    // ---------------------------------------------------------------- liste des macros

    private void CreateMacro()
    {
        var macro = new MacroDefinition();
        _macros.Add(macro);
        MacroList.SelectedItem = macro;
    }

    private void MacroList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _isLoadingSelection = true; // évite que le remplissage des champs ne soit pris pour une modification
        MacroDefinition? macro = CurrentMacro;
        NameBox.Text = macro?.Name ?? "";
        ShortcutBox.Text = macro?.Shortcut ?? "";
        ActionList.ItemsSource = macro?.Actions;
        _isLoadingSelection = false;
    }

    private void Edit_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isLoadingSelection || CurrentMacro is not { } macro) return;

        macro.Name = NameBox.Text;
        macro.Shortcut = ShortcutBox.Text;
        SetDirty(true);
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        CreateMacro();
        SetDirty(true);
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentMacro is not { } macro) return;

        MacroDefinition copy = macro.Duplicate();
        _macros.Add(copy);
        MacroList.SelectedItem = copy;
        SetDirty(true);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentMacro is not { } macro) return;

        MessageBoxResult answer = MessageBox.Show(
            $"Supprimer la macro « {macro.Name} » ?", "Suppression",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        int index = MacroList.SelectedIndex;
        _macros.Remove(macro);
        if (_macros.Count == 0) CreateMacro();
        MacroList.SelectedIndex = Math.Min(index, _macros.Count - 1);
        SetDirty(true);
    }

    // ---------------------------------------------------------------- actions d'une macro

    private void AddKey_Click(object sender, RoutedEventArgs e) =>
        AddValueAction(ActionKind.Key, "Touche ou combinaison (ex. A, Enter, F1, Ctrl+C) :");

    private void AddText_Click(object sender, RoutedEventArgs e) =>
        AddValueAction(ActionKind.Text, "Texte à saisir :");

    private void AddPause_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentMacro is not { } macro) return;

        macro.Actions.Add(new MacroAction { Kind = ActionKind.Pause, DelayMs = 500 });
        SetDirty(true);
    }

    private void AddValueAction(ActionKind kind, string prompt)
    {
        if (CurrentMacro is not { } macro) return;

        string value = Ask(prompt, "Ajouter une action");
        if (value.Length == 0 || !IsValidAction(kind, value)) return;

        macro.Actions.Add(new MacroAction { Kind = kind, Value = value });
        SetDirty(true);
    }

    private void EditAction_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentMacro is not { } macro || ActionList.SelectedItem is not MacroAction action) return;

        int index = ActionList.SelectedIndex;
        MacroAction edited = action.Clone();

        if (action.Kind == ActionKind.Pause)
        {
            string input = Ask("Durée en millisecondes (0–60000) :", "Modifier la pause", action.DelayMs.ToString());
            if (!int.TryParse(input, out int milliseconds)) return;

            edited.DelayMs = Math.Clamp(milliseconds, 0, MacroAction.MaxPauseMs);
        }
        else
        {
            string prompt = action.Kind == ActionKind.Key ? "Touche ou combinaison :" : "Texte :";
            string input = Ask(prompt, "Modifier l'action", action.Value);
            if (input.Length == 0 || !IsValidAction(action.Kind, input)) return;

            edited.Value = input;
        }

        macro.Actions[index] = edited; // le remplacement met la liste à jour sans rafraîchissement manuel
        ActionList.SelectedIndex = index;
        SetDirty(true);
    }

    private void RemoveAction_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentMacro is not { } macro || ActionList.SelectedIndex < 0) return;

        int index = ActionList.SelectedIndex;
        macro.Actions.RemoveAt(index);
        if (macro.Actions.Count > 0) ActionList.SelectedIndex = Math.Min(index, macro.Actions.Count - 1);
        SetDirty(true);
    }

    private void Up_Click(object sender, RoutedEventArgs e) => MoveSelectedAction(-1);

    private void Down_Click(object sender, RoutedEventArgs e) => MoveSelectedAction(1);

    private void MoveSelectedAction(int offset)
    {
        if (CurrentMacro is not { } macro) return;

        int from = ActionList.SelectedIndex;
        int to = from + offset;
        if (from < 0 || to < 0 || to >= macro.Actions.Count) return;

        macro.Actions.Move(from, to);
        ActionList.SelectedIndex = to;
        SetDirty(true);
    }

    /// <summary>Une touche invalide est refusée dès la saisie plutôt qu'à l'exécution.</summary>
    private static bool IsValidAction(ActionKind kind, string value)
    {
        if (kind != ActionKind.Key) return true;
        if (KeyChord.TryParse(value, requireModifier: false, out _, out string error)) return true;

        MessageBox.Show(error, "Touche invalide", MessageBoxButton.OK, MessageBoxImage.Warning);
        return false;
    }

    private static string Ask(string prompt, string title, string defaultValue = "") =>
        Microsoft.VisualBasic.Interaction.InputBox(prompt, title, defaultValue);

    // ---------------------------------------------------------------- enregistrement et raccourcis

    private void Save_Click(object sender, RoutedEventArgs e) => Save();

    /// <returns>Vrai si le fichier a bien été écrit.</returns>
    private bool Save()
    {
        try
        {
            _store.Save(_macros);
        }
        catch (Exception ex)
        {
            ShowStatus($"Erreur d'enregistrement : {ex.Message}");
            return false;
        }

        SetDirty(false);
        List<string> problems = RegisterHotkeys();
        ShowStatus(problems.Count == 0
            ? "Macros enregistrées localement."
            : "Macros enregistrées, mais certains raccourcis ne sont pas actifs :\n" + string.Join("\n", problems));
        return true;
    }

    /// <summary>(Ré)enregistre l'arrêt d'urgence et les raccourcis des macros ; renvoie les problèmes rencontrés.</summary>
    private List<string> RegisterHotkeys()
    {
        _hotkeys?.Dispose();
        var hotkeys = new HotkeyService(this);
        _hotkeys = hotkeys;

        var problems = new List<string>();
        var usedChords = new HashSet<KeyChord>(); // comparés par combinaison : « Ctrl+Alt+M » = « alt+ctrl+m »

        Bind(StopShortcut, "Arrêt d'urgence", _runner.Stop);
        foreach (MacroDefinition macro in _macros.Where(m => !string.IsNullOrWhiteSpace(m.Shortcut)))
        {
            Bind(macro.Shortcut, $"« {macro.Name} »", () => _ = RunMacroAsync(macro));
        }

        return problems;

        void Bind(string shortcut, string label, Action action)
        {
            if (!KeyChord.TryParse(shortcut, requireModifier: true, out KeyChord? chord, out string error))
            {
                problems.Add($"{label} : {error}");
            }
            else if (!usedChords.Add(chord))
            {
                problems.Add($"{label} : « {shortcut.Trim()} » est attribué plusieurs fois (ou réservé à l'arrêt).");
            }
            else if (!hotkeys.TryRegister(chord, action, out error))
            {
                problems.Add($"{label} : « {shortcut.Trim()} » {error}.");
            }
        }
    }

    // ---------------------------------------------------------------- exécution

    private void Test_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentMacro is { } macro) _ = RunMacroAsync(macro, TestCountdownSeconds);
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => _runner.Stop();

    private async Task RunMacroAsync(MacroDefinition macro, int countdownSeconds = 0)
    {
        if (_runner.IsRunning) return;

        try
        {
            await _runner.RunAsync(macro, countdownSeconds, remaining =>
                ShowStatus($"« {macro.Name} » démarre dans {remaining} s : cliquez dans l'application cible (arrêt : {StopShortcut})."));
            ShowStatus($"Macro « {macro.Name} » terminée.");
        }
        catch (OperationCanceledException)
        {
            ShowStatus("Macro arrêtée.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Échec : {ex.Message}");
        }
    }
}
