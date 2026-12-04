# PC Organizer

Application Windows 10/11 pour organiser son PC, en style Fluent (Windows 11).

**Règle d'or : rien ne bouge sans ton accord.** Chaque action passe par un aperçu, puis par ta validation. Elle est ensuite inscrite au Journal, d'où tu peux l'annuler.

## Fonctions

| Module | Ce qu'il fait |
|---|---|
| Accueil | Espace libre, fichiers à ranger, état des disques, dernières actions |
| Tri auto | Range Téléchargements et Bureau selon des règles par extension (`{Documents}\PDF`, `{Images}\{Année}\{Mois}`…) et signale en temps réel les nouveaux fichiers |
| Doublons | Compare la taille, puis une empreinte rapide xxHash64, puis le SHA-256. Les fichiers renommés sont détectés, le plus ancien exemplaire est gardé |
| Espace disque | Carte (treemap) des dossiers les plus lourds, avec navigation par clic |
| Nettoyage | Fichiers temporaires, caches Chrome, Edge et Brave, rapports d'erreurs, vieux installeurs, Corbeille, mises à jour Windows (DISM, en admin) |
| Démarrage | Active ou désactive les programmes lancés au démarrage, avec les mêmes clés que le Gestionnaire des tâches |
| Journal | Historique complet, avec un bouton « Annuler » par action (y compris la restauration depuis la Corbeille) |
| Réglages | Dossiers surveillés, lancement avec Windows, rappel du dimanche à 20 h, thème |

## Installer

1. Ouvre l'onglet **Releases** du dépôt.
2. Télécharge `PcOrganizer-Setup-x.y.z.exe` et lance-le. Aucun droit administrateur n'est nécessaire.

Le build de chaque commit est aussi disponible dans **Actions**, puis le run concerné, puis **Artifacts**. Une version portable en `.zip` y est fournie.

## Technique

- C# / .NET 10, WinUI 3 (Windows App SDK), MVVM (CommunityToolkit.Mvvm)
- `src/PcOrganizer.Core` : toute la logique, testée
- `src/PcOrganizer.App` : l'interface
- `tests/` : tests xUnit
- Données : `%LOCALAPPDATA%\PcOrganizer` (`settings.json`, `rules.json`, `journal.json`)
- Build : GitHub Actions (`.github/workflows/build.yml`). Un tag `v1.2.3` publie une release

```powershell
dotnet test tests/PcOrganizer.Tests
dotnet publish src/PcOrganizer.App -c Release -r win-x64 -p:Platform=x64 -o publish
```
