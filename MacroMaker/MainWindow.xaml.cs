using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MacroMaker;

/// <summary>Fenêtre principale : liste des macros, édition des actions, test et enregistrement.</summary>
public partial class MainWindow : Window
{
    private const string AppTitle = "MacroMaker";

    /// <summary>Arrêt d'urgence global : fonctionne même quand une autre application a le focus.</summary>
    private const string StopShortcut = "Ctrl+Alt+Esc";

    /// <summary>Délai avant un test, pour avoir le temps de cliquer dans l'application cible.</summary>
    private const int TestCountdownSeconds = 3;

    private static readonly Brush ActiveBrush = Frozen(Color.FromRgb(0xD1, 0xFA, 0xDF));
    private static readonly Brush PausedBrush = Frozen(Color.FromRgb(0xFE, 0xF0, 0xC7));

    private static readonly (string Label, string Value)[] MouseButtons =
    {
        ("Clic gauche", "MouseLeft"),
        ("Clic droit", "MouseRight"),
        ("Clic milieu (molette)", "MouseMiddle"),
        ("Bouton latéral 4 (précédent)", "Mouse4"),
        ("Bouton latéral 5 (suivant)", "Mouse5"),
    };

    private readonly MacroStore _store = new();
    private readonly ObservableCollection<MacroDefinition> _macros = new();
    private readonly MacroRunner _runner = new();
    private readonly TriggerEngine _engine = new(IsPhysicallyDown);
    private GlobalInputHook? _hook;
    private bool _masterEnabled = true;
    private bool _isLoadingSelection;
    private bool _isDirty;

    public MainWindow()
    {
        InitializeComponent();

        MacroList.ItemsSource = _macros;
        LoadMacros();
        if (_macros.Count == 0) CreateMacro();
        else MacroList.SelectedIndex = 0;

        SetMasterEnabled(true);
        SetDirty(false);

        // Pendant la saisie d'un raccourci, rien ne doit se déclencher (« Ctrl » tapé à moitié, par exemple).
        ShortcutBox.GotKeyboardFocus += (_, _) => _engine.IsSuspended = true;
        ShortcutBox.LostKeyboardFocus += (_, _) => _engine.IsSuspended = false;

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private MacroDefinition? CurrentMacro => MacroList.SelectedItem as MacroDefinition;

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>État réel d'une touche, pour oublier un relâchement que le hook n'aurait pas reçu.</summary>
    private static bool IsPhysicallyDown(ushort virtualKey) =>
        (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0
        || (virtualKey == KeyChord.VkWin && (NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) != 0);

    // ---------------------------------------------------------------- cycle de vie

    private void LoadMacros()
    {
        try
        {
            foreach (MacroDefinition macro in _store.Load()) AddMacro(macro);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Chargement", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _hook = new GlobalInputHook(_engine);
        }
        catch (Exception ex)
        {
            ShowStatus(ex.Message);
        }

        RebuildBindings();
        string problems = DescribeProblems();
        if (problems.Length > 0) ShowStatus(problems);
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
        _hook?.Dispose();
    }

    private void SetDirty(bool dirty)
    {
        _isDirty = dirty;
        Title = dirty ? $"{AppTitle} *" : AppTitle;
    }

    private void ShowStatus(string message) => StatusText.Text = message;

    // ---------------------------------------------------------------- activation générale

    private void Master_Click(object sender, RoutedEventArgs e)
    {
        SetMasterEnabled(!_masterEnabled);
        ShowStatus(_masterEnabled
            ? "Macros réactivées."
            : "Toutes les macros sont suspendues (l'arrêt d'urgence reste actif).");
    }

    /// <summary>Suspend ou réactive le déclenchement de toutes les macros, sans toucher à leur état « activée ».</summary>
    private void SetMasterEnabled(bool enabled)
    {
        _masterEnabled = enabled;
        if (!enabled) _runner.Stop();

        foreach (MacroDefinition macro in _macros) macro.IsPaused = !enabled;

        MasterButton.Content = enabled ? "●  Macros actives" : "○  Macros en pause";
        MasterButton.Background = enabled ? ActiveBrush : PausedBrush;
    }

    // ---------------------------------------------------------------- liste des macros

    private void AddMacro(MacroDefinition macro)
    {
        macro.IsPaused = !_masterEnabled;
        macro.PropertyChanged += OnMacroChanged;
        _macros.Add(macro);
    }

    private void CreateMacro()
    {
        var macro = new MacroDefinition();
        AddMacro(macro);
        MacroList.SelectedItem = macro;
    }

    /// <summary>L'activation et le blocage de la touche s'appliquent immédiatement (et se sauvent avec Enregistrer).</summary>
    private void OnMacroChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MacroDefinition.Enabled) or nameof(MacroDefinition.SwallowTrigger))
        {
            SetDirty(true);
            RebuildBindings();
        }
    }

    private void MacroList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _isLoadingSelection = true; // évite que le remplissage des champs ne soit pris pour une modification
        MacroDefinition? macro = CurrentMacro;
        NameBox.Text = macro?.Name ?? "";
        ShortcutBox.Text = macro?.Shortcut ?? "";
        ActionList.ItemsSource = macro?.Actions;
        DetailsPanel.DataContext = macro; // alimente l'interrupteur, la case « bloquer » et le voyant
        _isLoadingSelection = false;
    }

    private void Edit_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isLoadingSelection || CurrentMacro is not { } macro) return;

        macro.Name = NameBox.Text;
        macro.Shortcut = ShortcutBox.Text;
        SetDirty(true);

        if (ReferenceEquals(sender, ShortcutBox)) RebuildBindings();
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
        AddMacro(copy);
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
        macro.PropertyChanged -= OnMacroChanged;
        _macros.Remove(macro);
        if (_macros.Count == 0) CreateMacro();
        MacroList.SelectedIndex = Math.Min(index, _macros.Count - 1);
        SetDirty(true);
        RebuildBindings(); // son raccourci est libéré
    }

    // ---------------------------------------------------------------- actions d'une macro

    private void AddKey_Click(object sender, RoutedEventArgs e) =>
        AddValueAction(ActionKind.Key, "Touche ou combinaison (ex. A, Enter, F1, Ctrl+C, ou un modificateur seul comme Shift) :");

    private void AddText_Click(object sender, RoutedEventArgs e) =>
        AddValueAction(ActionKind.Text, "Texte à saisir :");

    private void AddMouse_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentMacro is not { } macro) return;

        var menu = new ContextMenu { PlacementTarget = (UIElement)sender };
        foreach ((string label, string value) in MouseButtons)
        {
            var item = new MenuItem { Header = label };
            item.Click += (_, _) =>
            {
                macro.Actions.Add(new MacroAction { Kind = ActionKind.Mouse, Value = value });
                SetDirty(true);
            };
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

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
            string prompt = action.Kind switch
            {
                ActionKind.Key => "Touche ou combinaison :",
                ActionKind.Mouse => "Bouton (MouseLeft, MouseRight, MouseMiddle, Mouse4, Mouse5), avec ou sans modificateurs (Ctrl+MouseLeft) :",
                _ => "Texte :",
            };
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
        if (kind is not (ActionKind.Key or ActionKind.Mouse)) return true;

        if (!KeyChord.TryParse(value, isTrigger: false, out KeyChord? chord, out string error))
        {
            MessageBox.Show(error, "Touche invalide", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (kind == ActionKind.Mouse && !chord.IsMouse)
        {
            MessageBox.Show("Ce n'est pas un bouton de souris (MouseLeft, MouseRight, MouseMiddle, Mouse4, Mouse5).",
                "Bouton invalide", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        return true;
    }

    private static string Ask(string prompt, string title, string defaultValue = "") =>
        Microsoft.VisualBasic.Interaction.InputBox(prompt, title, defaultValue);

    // ---------------------------------------------------------------- enregistrement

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
        string problems = DescribeProblems();
        ShowStatus(problems.Length == 0 ? "Macros enregistrées localement." : "Macros enregistrées.\n" + problems);
        return true;
    }

    // ---------------------------------------------------------------- déclencheurs

    /// <summary>
    /// Recalcule tous les déclencheurs d'après les macros actives. Appelé à chaque changement :
    /// le moteur est purement logiciel, donc aucun risque de « refus » par Windows.
    /// </summary>
    private void RebuildBindings()
    {
        _engine.ClearBindings();
        var used = new HashSet<KeyChord>(); // comparés par combinaison : « Ctrl+Alt+M » = « alt+ctrl+m »

        // Arrêt d'urgence : toujours actif, même quand tout est en pause.
        if (KeyChord.TryParse(StopShortcut, isTrigger: true, out KeyChord? stop, out _))
        {
            used.Add(stop);
            _engine.Add(stop, swallow: true, isEnabled: () => true, triggered: () => Dispatch(stop, swallow: true, _runner.Stop));
        }

        foreach (MacroDefinition macro in _macros)
        {
            macro.Problem = null;

            // Une macro désactivée ne réserve pas son raccourci : une autre peut l'utiliser.
            if (!macro.Enabled || string.IsNullOrWhiteSpace(macro.Shortcut)) continue;

            if (!KeyChord.TryParse(macro.Shortcut, isTrigger: true, out KeyChord? chord, out string error))
            {
                macro.Problem = error;
                continue;
            }

            if (!used.Add(chord))
            {
                macro.Problem = $"« {macro.Shortcut.Trim()} » est déjà utilisé par une autre macro active (ou réservé à l'arrêt d'urgence).";
                continue;
            }

            MacroDefinition target = macro;
            bool swallow = macro.SwallowTrigger;
            _engine.Add(chord, swallow, isEnabled: () => _masterEnabled && target.Enabled,
                triggered: () => Dispatch(chord, swallow, () => _ = RunMacroAsync(target)));
        }
    }

    /// <summary>Un résumé des macros dont le raccourci ne fonctionne pas (vide s'il n'y en a aucune).</summary>
    private string DescribeProblems() => string.Join("\n",
        _macros.Where(m => m.Problem is not null).Select(m => $"« {m.Name} » : {m.Problem}"));

    /// <summary>
    /// Appelé depuis le hook : Windows retire un hook qui met plus de ~300 ms à répondre, donc on
    /// rend la main tout de suite et le vrai travail est fait juste après, sur le thread d'interface.
    /// </summary>
    private void Dispatch(KeyChord chord, bool swallow, Action action)
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            // Touche bloquée + Alt/Win tenu : sans masque, leur relâchement ouvrirait un menu.
            if (swallow && (chord.Modifiers & (KeyModifiers.Alt | KeyModifiers.Win)) != KeyModifiers.None)
            {
                try
                {
                    KeyboardSimulator.MaskMenuKey();
                }
                catch (InvalidOperationException)
                {
                    // Le masque est un confort : s'il échoue, on lance quand même la macro.
                }
            }

            action();
        });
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

        macro.IsRunning = true; // le voyant clignote en orange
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
        finally
        {
            macro.IsRunning = false;
        }
    }
}
