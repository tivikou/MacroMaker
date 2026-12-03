# MacroMaker

Application Windows de macros clavier en C# / WPF (.NET 10). Une macro est une suite d'actions prédéfinies — **touche**, **texte**, **souris** ou **pause** — déclenchée par un raccourci global. Les macros sont stockées localement dans `%LOCALAPPDATA%\MacroMaker\macros.json`.

## Fonctionnalités

- Création, édition, duplication, suppression ; sauvegarde JSON locale (alerte si des modifications ne sont pas enregistrées).
- Actions : touche ou combinaison (`A`, `Enter`, `F5`, `Ctrl+C`…), texte (les retours à la ligne et tabulations sont gérés), clic de souris (gauche, droit, milieu, `Mouse4`, `Mouse5`), pause (0 à 60 000 ms) ; réordonnancement.
- Raccourcis globaux, appliqués **immédiatement** (pas besoin d'enregistrer) :
  - un **modificateur seul** : `Ctrl`, `Shift`, `Alt`, `Win` ou un groupe (`Ctrl+Alt`), déclenché à l'appui ;
  - une touche avec modificateurs : `Ctrl+Alt+M`, `Shift+F5`… (une touche sans modificateur est refusée) ;
  - un **bouton de souris** : `MouseMiddle`, `Mouse4`, `Mouse5` seuls, ou combinés : `Ctrl+MouseLeft`. Les clics gauche/droit seuls sont refusés (risque de blocage de la souris).
- **Activer / désactiver** : case à cocher par macro, bouton dans le détail, et interrupteur général en haut de la fenêtre.
- **Bloquer la touche du raccourci** (case à cocher par macro) : la touche ou le clic n'est pas transmis à l'application active.
- **Voyant d'état** : gris = désactivée, vert = prête (active), orange clignotant = en cours, jaune = en pause, rouge = problème (conflit, raccourci invalide), vide = sans raccourci.
- Détection des conflits internes (même combinaison, quel que soit l'ordre des modificateurs).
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
  Models/     ActionKind, MacroAction, MacroDefinition, MacroState   (données et état)
  Storage/    MacroStore                                 (fichier JSON)
  Input/      KeyChord          lecture de « Ctrl+Alt+M » (sans dépendance Windows)
              KeyboardSimulator envoi des frappes (SendInput)
              TriggerEngine     logique des déclencheurs (pure, testée)
              GlobalInputHook   hooks clavier/souris bas niveau
              MacroRunner       exécution, compte à rebours, arrêt
              NativeMethods     déclarations user32.dll
  MainWindow  interface
MacroMaker.Tests/   tests xUnit des classes sans dépendance à WPF
```

## Sécurité et limites

- Aucune commande ni aucun script n'est lancé directement. Une macro peut toutefois envoyer des touches (par exemple `Win+R`, puis du texte, puis `Entrée`) : **n'exécutez que des macros de confiance**, y compris dans un fichier `macros.json` reçu d'ailleurs.
- Les textes sont enregistrés **en clair** : n'y mettez pas de mot de passe.
- La saisie peut échouer face à une application exécutée en administrateur.
- Les raccourcis reposent sur des hooks globaux : un antivirus peut les signaler, et ils ne voient pas les touches tapées dans une application exécutée en administrateur.
- Pendant la saisie d'un raccourci dans le champ prévu, les déclencheurs sont suspendus.
- Les macros ne s'exécutent que tant que l'application est ouverte.

## Vérification

Le développement a eu lieu sous Linux : la compilation de l'application WPF, `SendInput` et les hooks globaux doivent être vérifiés sur Windows (c'est ce que fait le workflow CI).
