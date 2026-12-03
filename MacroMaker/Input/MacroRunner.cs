using System.Threading; // retiré des using implicites par les projets WPF
using System.Threading.Tasks;

namespace MacroMaker;

/// <summary>Exécute une macro action par action ; peut être interrompue à tout moment.</summary>
public sealed class MacroRunner
{
    private CancellationTokenSource? _cts;

    public bool IsRunning => _cts is not null;

    /// <param name="macro">Macro à exécuter.</param>
    /// <param name="startDelaySeconds">Compte à rebours avant la première action (pour cliquer dans l'application cible).</param>
    /// <param name="onCountdown">Appelé chaque seconde avec le nombre de secondes restantes.</param>
    /// <exception cref="OperationCanceledException">La macro a été arrêtée par <see cref="Stop"/>.</exception>
    public async Task RunAsync(MacroDefinition macro, int startDelaySeconds = 0, Action<int>? onCountdown = null)
    {
        if (_cts is not null) return; // une seule macro à la fois

        using var cts = new CancellationTokenSource();
        _cts = cts;
        try
        {
            CancellationToken token = cts.Token;

            for (int remaining = startDelaySeconds; remaining > 0; remaining--)
            {
                onCountdown?.Invoke(remaining);
                await Task.Delay(1000, token);
            }

            await KeyboardSimulator.WaitForModifierReleaseAsync(TimeSpan.FromSeconds(2), token);

            foreach (MacroAction action in macro.Actions)
            {
                token.ThrowIfCancellationRequested();
                await ExecuteAsync(action, token);
            }
        }
        finally
        {
            _cts = null;
        }
    }

    /// <summary>Interrompt la macro en cours (sans effet si aucune ne tourne).</summary>
    public void Stop() => _cts?.Cancel();

    private static async Task ExecuteAsync(MacroAction action, CancellationToken token)
    {
        switch (action.Kind)
        {
            case ActionKind.Text:
                // Hors du thread d'interface : un long texte ne gèle pas la fenêtre et reste interruptible.
                await Task.Run(() => KeyboardSimulator.TypeText(action.Value, token), token);
                break;

            case ActionKind.Key:
            case ActionKind.Mouse:
                if (!KeyChord.TryParse(action.Value, isTrigger: false, out KeyChord? chord, out string error))
                {
                    throw new InvalidOperationException($"Action « {action.Value} » : {error}");
                }

                if (action.Kind == ActionKind.Mouse && !chord.IsMouse)
                {
                    throw new InvalidOperationException($"Action « {action.Value} » : ce n'est pas un bouton de souris.");
                }

                KeyboardSimulator.Press(chord);
                break;

            case ActionKind.Pause:
                await Task.Delay(Math.Clamp(action.DelayMs, 0, MacroAction.MaxPauseMs), token);
                break;
        }
    }
}
