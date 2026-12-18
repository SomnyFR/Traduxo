# Traductions Traduxo

Cette branche contient les traductions que Traduxo propose aux joueurs. L'application lit `index.json`, puis télécharge le fichier de la langue choisie et l'installe dans le jeu.

- `index.json` : la liste des jeux et de leurs langues.
  - `dataFolder` : le dossier de données qui permet de reconnaître le jeu (ex. `Lost and Found Co_Data`).
  - `languages` : le code de langue du jeu, le nom affiché et le chemin du fichier.
- `<jeu>/<code>.csv` : en-tête `Key,<code>`, puis une ligne par texte traduit (clé I2 Localization du jeu, traduction).

Ces fichiers ne contiennent que nos traductions, jamais les fichiers ni les textes du jeu : Traduxo reconstruit le patch chez chaque joueur à partir de son propre jeu, le vérifie, et garde de côté tout fichier qu'il remplace pour le rendre à la désinstallation.

| Jeu | Langues |
|---|---|
| Lost and Found Co. | Français (229 textes manquants dans le jeu) |
