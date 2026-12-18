# Traduxo

Application Windows qui installe en un clic des traductions de jeux vidéo, sans modifier les fichiers du jeu.

## Pour les joueurs

1. **Trouver son jeu** : « Détecter mes jeux » liste les jeux installés par Steam (toutes les bibliothèques), Epic Games, EA app, Battle.net, GOG, Ubisoft Connect, Rockstar, Riot, Amazon Games, Xbox et itch.io, ou bien on indique le dossier à la main. Les jeux pour lesquels une traduction existe sont marqués « Traduction disponible ».
2. **Installer** : on choisit la langue, puis « Installer la traduction ». Traduxo télécharge la traduction depuis la branche [`traductions`](https://github.com/SomnyFR/Traduxo/tree/traductions), reconstruit le patch à partir du jeu du joueur, le vérifie et l'ajoute au jeu.
3. **Désinstaller** remet le jeu comme avant (un fichier de traduction déjà présent est mis de côté à l'installation, puis rendu).

Traductions disponibles : *Lost and Found Co.* en français. Les traductions sont faites à la demande, jeu par jeu, et publiées sur la branche `traductions` (format décrit dans son README).

## Mode traducteur

Activable dans les Paramètres, il affiche les outils qui servent à préparer une traduction :

1. **Extraire** : tous les textes du jeu partent dans un fichier de travail (tableur, toutes langues), avec la liste de ce qui manque dans la langue cible (`a_traduire_<code>.csv`).
2. **Traduire** : à la main dans Excel/LibreOffice, ou automatiquement avec l'API Claude (facultatif, clé dans la variable `ANTHROPIC_API_KEY`).
3. **Contrôler** : chaque traduction doit garder les mêmes balises que le texte source (l'anglais s'il existe) (`<waitfor=0.3>`, `@perso:`, `{0}`…).
4. **Créer le patch** : le fichier produit est relu comme le jeu le lira et comparé cellule par cellule avant d'être écrit.

Prise en charge complète aujourd'hui : jeux Unity (Mono) avec I2 Localization (`StreamingAssets\strings.loc`). Seules les langues que le jeu déclare déjà sont proposées ; une langue désactivée par le jeu peut être traduite, mais le jeu risque de ne pas la proposer.

Les mises à jour arrivent par les releases GitHub : Traduxo propose de les télécharger, puis de les installer ; rien ne se fait sans votre accord.

## Développement

- .NET 10, WPF ; Velopack 1.2.0 pour les mises à jour ; AssetsTools.NET pour lire les fichiers Unity.
- Tests : `dotnet test`.
- Version : `Packaging\Build-Release.ps1 -Version X.Y.Z` (crée `Releases\X.Y.Z`, ne publie rien).
