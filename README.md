# MacroMaker

Application Windows de macros clavier en C# / WPF (.NET 10). Une macro est une suite d'actions prédéfinies — **touche**, **texte** ou **pause** — déclenchée par un raccourci global. Les macros sont stockées localement dans `%LOCALAPPDATA%\MacroMaker\macros.json`.

## Fonctionnalités

- Création, édition, duplication, suppression ; sauvegarde JSON locale (alerte si des modifications ne sont pas enregistrées).
- Actions : touche ou combinaison (`A`, `Enter`, `F5`, `Ctrl+C`…), texte (les retours à la ligne et tabulations sont gérés), pause (0 à 60 000 ms) ; réordonnancement.
- Raccourcis globaux `Ctrl` / `Alt` / `Shift` / `Win` + touche, actifs après **Enregistrer**.
- Détection des conflits internes (même combinaison, quel que soit l'ordre des modificateurs) et signalement d'un raccourci refusé par Windows, avec la raison.
- **Test** avec compte à rebours de 3 s : le temps de cliquer dans l'application cible.
- **Arrêt d'urgence** : bouton ou raccourci global `Ctrl+Alt+Esc`, utilisable depuis n'importe quelle application.

## Développement

Prérequis : SDK .NET 10. Dans PowerShell :

```powershell
dotnet run --project MacroMaker                     # lancer l'application
dotnet test MacroMaker.Tests                        # tests (aussi exécutables sous Linux)
dotnet publish MacroMaker -c Release -r win-x64 --self-contained true   # exécutable autonome
```

L'intégration continue (`.github/workflows/ci.yml`) compile et teste à chaque push sur Windows.

## Structure

```text
MacroMaker/
  Models/     ActionKind, MacroAction, MacroDefinition   (données de la macro)
  Storage/    MacroStore                                 (fichier JSON)
  Input/      KeyChord          lecture de « Ctrl+Alt+M » (sans dépendance Windows)
              KeyboardSimulator envoi des frappes (SendInput)
              HotkeyService     raccourcis globaux (RegisterHotKey)
              MacroRunner       exécution, compte à rebours, arrêt
              NativeMethods     déclarations user32.dll
  MainWindow  interface
MacroMaker.Tests/   tests xUnit des classes sans dépendance à WPF
```

## Sécurité et limites

- Aucune commande ni aucun script n'est lancé directement. Une macro peut toutefois envoyer des touches (par exemple `Win+R`, puis du texte, puis `Entrée`) : **n'exécutez que des macros de confiance**, y compris dans un fichier `macros.json` reçu d'ailleurs.
- Les textes sont enregistrés **en clair** : n'y mettez pas de mot de passe.
- La saisie peut échouer face à une application exécutée en administrateur.
- Une combinaison déjà utilisée par Windows ou une autre application peut être refusée.
- Les macros ne s'exécutent que tant que l'application est ouverte.

## Vérification

Le développement a eu lieu sous Linux : la compilation de l'application WPF, `SendInput` et `RegisterHotKey` doivent être vérifiés sur Windows (c'est ce que fait le workflow CI).
