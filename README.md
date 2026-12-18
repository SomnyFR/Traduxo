# Traduxo

Application Windows qui aide à traduire des jeux vidéo dans la langue de votre choix, sans jamais modifier leurs fichiers.

1. **Choisir un jeu et une langue** : « Détecter mes jeux » liste les jeux installés par Steam (toutes les bibliothèques), Epic Games, EA app, Battle.net, GOG, Ubisoft Connect, Rockstar, Riot, Amazon Games, Xbox et itch.io, ou bien on indique le dossier à la main. Traduxo reconnaît le moteur (Unity Mono/IL2CPP, Unreal, Godot, RPG Maker, Ren'Py, fichiers texte), dit si la traduction est possible et propose les langues déclarées par le jeu ; le choix est retenu pour chaque jeu.
2. **Extraire** : tous les textes du jeu partent dans un fichier de travail (tableur, toutes langues), avec la liste de ce qui manque dans la langue cible (`a_traduire_<code>.csv`).
3. **Traduire** : à la main dans Excel/LibreOffice, ou automatiquement avec l'API Claude (facultatif, clé dans la variable `ANTHROPIC_API_KEY`).
4. **Contrôler** : chaque traduction doit garder les mêmes balises que le texte source (l'anglais s'il existe) (`<waitfor=0.3>`, `@perso:`, `{0}`…).
5. **Créer le patch** : le fichier produit est relu comme le jeu le lira et comparé cellule par cellule avant d'être écrit.

Prise en charge complète aujourd'hui : jeux Unity (Mono) avec I2 Localization, patch prêt à l'emploi pour *Lost and Found Co.* (`StreamingAssets\strings.loc`). Seules les langues que le jeu déclare déjà sont proposées ; une langue désactivée par le jeu peut être traduite, mais le jeu risque de ne pas la proposer.

Les mises à jour arrivent par les releases GitHub : Traduxo propose de les télécharger, puis de les installer ; rien ne se fait sans votre accord.

## Développement

- .NET 10, WPF ; Velopack 1.2.0 pour les mises à jour ; AssetsTools.NET pour lire les fichiers Unity.
- Tests : `dotnet test`.
- Version : `Packaging\Build-Release.ps1 -Version X.Y.Z` (crée `Releases\X.Y.Z`, ne publie rien).
