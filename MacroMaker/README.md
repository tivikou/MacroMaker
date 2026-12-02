# MacroMaker (V1)

Application Windows de macros clavier en C# / WPF. Les macros sont stockées dans %LOCALAPPDATA%\MacroMaker\macros.json. Aucun script ou commande système ne peut être exécuté.

## Développement / lancement (Windows)

Installer le SDK .NET 10, puis dans PowerShell :

    cd MacroMaker
    dotnet restore
    dotnet run

Pour publier un exécutable Windows autonome : dotnet publish -c Release -r win-x64 --self-contained true.

## Inclus

- Création, édition, duplication, suppression, sauvegarde JSON locale.
- Actions prédéfinies : touche, texte, pause; réorganisation.
- Test manuel et bouton d’arrêt; raccourcis globaux Ctrl/Alt/Shift/Win + touche.
- Détection des conflits internes et signalement d’un raccourci refusé par Windows.
- Aucun script arbitraire. La saisie peut échouer face à une application élevée en administrateur.

## Vérification

L’environnement de développement actuel est Linux : le lancement, l’enregistrement réel des hotkeys et SendInput doivent être vérifiés sur Windows.
