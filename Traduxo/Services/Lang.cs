using System.Windows;
using System.Windows.Controls;

namespace Traduxo;

/// <summary>
/// Langue de l'interface : le texte français sert de clé, l'anglais vient de ce dictionnaire.
/// shortcut: deux langues seulement ; passer à des fichiers .resx si une troisième arrive.
/// </summary>
public static class L
{
    public static bool English { get; private set; }

    /// <summary>« » = langue de Windows (anglais si Windows n'est pas en français), « fr » ou « en ».</summary>
    public static void Set(string choice) =>
        English = choice == "en" || (choice != "fr" && System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "fr");

    public static string T(string fr) => English && En.TryGetValue(fr, out var en) ? en : fr;
    public static string F(string fr, params object?[] args) => string.Format(T(fr), args);

    public static string RemoveRecent => T("Retirer des récents");

    private static readonly Dictionary<string, string> Fr = new();

    /// <summary>Traduit les textes fixes de la fenêtre (dans un sens ou dans l'autre, pour changer de langue sans redémarrer).</summary>
    public static void Apply(DependencyObject root)
    {
        if (Fr.Count == 0) foreach (var (fr, en) in En) Fr.TryAdd(en, fr);
        string Swap(string s) => English ? En.GetValueOrDefault(s, s) : Fr.GetValueOrDefault(s, s);
        switch (root)
        {
            case TextBlock t when t.Text.Length > 0 && t.GetBindingExpression(TextBlock.TextProperty) == null: t.Text = Swap(t.Text); break;
            case ContentControl c when c.Content is string s: c.Content = Swap(s); break;
        }
        if (root is FrameworkElement { ToolTip: string tip } fe) fe.ToolTip = Swap(tip);
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) Apply(child);
    }

    public static IReadOnlyDictionary<string, string> English_ => En;   // pour les tests

    private static readonly Dictionary<string, string> En = new()
    {
        // Fenêtre et accueil
        ["Paramètres"] = "Settings",
        ["Revenir en arrière"] = "Back",
        ["Traduisez vos jeux dans la langue de votre choix, sans toucher à leurs fichiers."] = "Translate your games into the language of your choice, without touching their files.",
        ["CHOISIR UN JEU"] = "CHOOSE A GAME",
        ["Traduxo retrouve vos jeux installés (Steam, Epic Games, EA app, Battle.net, GOG, Ubisoft Connect, Rockstar, Riot, Amazon, Xbox, itch.io), ou vous indiquez vous-même le dossier d'un jeu. S'il existe une traduction pour ce jeu, vous l'installez en un clic."] =
            "Traduxo finds your installed games (Steam, Epic Games, EA app, Battle.net, GOG, Ubisoft Connect, Rockstar, Riot, Amazon, Xbox, itch.io), or you can pick a game folder yourself. If a translation exists for that game, you install it in one click.",
        ["Détecter mes jeux"] = "Find my games",
        ["Choisir le dossier du jeu…"] = "Choose the game folder…",
        ["RÉCENTS"] = "RECENT",
        ["Retirer des récents"] = "Remove from recent",
        ["JEUX INSTALLÉS"] = "INSTALLED GAMES",
        ["Rechercher"] = "Search",
        ["Dossier d'installation du jeu"] = "Game install folder",
        ["Recherche des jeux installés…"] = "Looking for installed games…",
        ["✔ Traduction prête"] = "✔ Translation ready",
        ["Pas de traduction"] = "No translation",
        ["Aucun jeu trouvé. Indiquez le dossier du jeu avec « Choisir le dossier du jeu… »."] = "No game found. Pick the game folder with “Choose the game folder…”.",
        ["{0} jeux trouvés ({1}). "] = "{0} games found ({1}). ",
        ["Liste des traductions injoignable : vérifiez votre connexion internet."] = "Can't reach the translation list: check your internet connection.",
        ["Pas encore de traduction pour vos jeux."] = "No translation for your games yet.",
        ["Traduction disponible pour : {0}. Cliquez sur un jeu pour l'ouvrir."] = "Translation available for: {0}. Click a game to open it.",
        ["{0} jeux trouvés."] = "{0} games found.",
        ["Recherche impossible : "] = "Search failed: ",

        // Page du jeu : installation
        ["JEU"] = "GAME",
        ["Changer de jeu"] = "Change game",
        ["TRADUCTION"] = "TRANSLATION",
        ["Installer la traduction"] = "Install translation",
        ["Chercher une mise à jour"] = "Check for update",
        ["Supprimer la traduction"] = "Remove translation",
        ["Recherche d'une traduction pour ce jeu…"] = "Looking for a translation for this game…",
        ["Impossible de joindre la liste des traductions. Vérifiez votre connexion internet, puis rouvrez le jeu."] = "Can't reach the translation list. Check your internet connection, then reopen the game.",
        ["Pas encore de traduction pour ce jeu."] = "No translation for this game yet.",
        ["Traduxo ajoute la traduction au jeu sans modifier ses fichiers ; la supprimer remet le jeu comme avant."] = "Traduxo adds the translation to the game without changing its files; removing it puts the game back as it was.",
        ["✔ Traduction installée : {0}."] = "✔ Translation installed: {0}.",
        ["Préparation de la traduction…"] = "Preparing the translation…",
        ["Téléchargement de la traduction…"] = "Downloading the translation…",
        ["✔ {0} installé ({1:N0} textes traduits). Lancez le jeu et choisissez {0} dans ses options."] = "✔ {0} installed ({1:N0} translated texts). Start the game and pick {0} in its options.",
        ["\n{0:N0} textes ne correspondent plus au jeu (mis à jour ?) et ont été ignorés."] = "\n{0:N0} texts no longer match the game (updated?) and were skipped.",
        ["Traduction {0} installée."] = "{0} translation installed.",
        ["Recherche d'une mise à jour…"] = "Checking for an update…",
        ["✔ {0} est déjà à jour."] = "✔ {0} is already up to date.",
        ["Traduction à jour."] = "Translation up to date.",
        ["✔ Mise à jour installée ({0:N0} textes traduits) : "] = "✔ Update installed ({0:N0} translated texts): ",
        ["nouvelle traduction, adaptée à la nouvelle version du jeu."] = "new translation, adapted to the new game version.",
        ["nouvelle version de la traduction."] = "new version of the translation.",
        ["traduction adaptée à la nouvelle version du jeu."] = "translation adapted to the new game version.",
        ["Traduction mise à jour."] = "Translation updated.",
        ["Suppression de la traduction…"] = "Removing the translation…",
        ["Traduction supprimée : le fichier de traduction présent avant Traduxo a été remis."] = "Translation removed: the translation file that was there before Traduxo has been put back.",
        ["Traduction supprimée : le jeu est revenu à son état d'origine."] = "Translation removed: the game is back to its original state.",
        ["Traduction supprimée."] = "Translation removed.",
        ["Erreur : "] = "Error: ",
        ["Lecture de {0}…"] = "Reading {0}…",
        ["Introuvable : {0}"] = "Not found: {0}",
        ["Prêt."] = "Ready.",

        // Paramètres
        ["MISES À JOUR"] = "UPDATES",
        ["Vérifier"] = "Check",
        ["Télécharger"] = "Download",
        ["Installer et redémarrer"] = "Install and restart",
        ["LANGUE DE L'APPLICATION"] = "APP LANGUAGE",
        ["Langue de Windows"] = "Windows language",
        ["MODE TRADUCTEUR"] = "TRANSLATOR MODE",
        ["Outils pour préparer une traduction : extraction des textes, fichier de travail, contrôle et création du patch."] = "Tools to prepare a translation: text extraction, work file, tag check and patch creation.",
        ["DOSSIER DES TRADUCTIONS"] = "TRANSLATIONS FOLDER",
        ["Changer…"] = "Change…",
        ["Ouvrir"] = "Open",
        ["TRADUCTION AUTOMATIQUE"] = "MACHINE TRANSLATION",
        ["JEUX PRIS EN CHARGE"] = "SUPPORTED GAMES",
        ["Traduction complète : jeux Unity (Mono) qui utilisent I2 Localization — patch prêt à l'emploi pour Lost and Found Co. Détection seulement : Unity IL2CPP, Unreal Engine, Godot, RPG Maker, Ren'Py et jeux à fichiers texte."] =
            "Full translation: Unity (Mono) games using I2 Localization — ready-made patch for Lost and Found Co. Detection only: Unity IL2CPP, Unreal Engine, Godot, RPG Maker, Ren'Py and plain-text games.",
        ["Dossier où ranger les traductions"] = "Folder for translations",

        // Mises à jour de Traduxo
        ["Recherche des mises à jour au démarrage. Rien n'est téléchargé sans votre accord."] = "Checking for updates at startup. Nothing is downloaded without your consent.",
        ["Copie de développement : les mises à jour ne fonctionnent qu'avec la version installée."] = "Development copy: updates only work with the installed version.",
        ["Recherche d'une mise à jour…"] = "Checking for an update…",
        ["Le correctif {0} s'installera au prochain lancement."] = "Fix {0} will be installed at next launch.",
        ["La version {0} est téléchargée."] = "Version {0} is downloaded.",
        ["Traduxo est à jour."] = "Traduxo is up to date.",
        ["La version {0} de Traduxo est disponible."] = "Traduxo {0} is available.",
        ["Mise à jour indisponible pour le moment. Nouvelle vérification plus tard."] = "Update unavailable right now. Will check again later.",
        ["Téléchargement de la mise à jour…"] = "Downloading the update…",
        ["Téléchargement de la mise à jour : {0} %"] = "Downloading the update: {0}%",
        ["Le téléchargement a échoué. Réessayez depuis les paramètres."] = "The download failed. Try again from the settings.",
        ["La mise à jour n'a pas pu s'installer. Réessayez ou réinstallez Traduxo."] = "The update could not be installed. Try again or reinstall Traduxo.",
        ["La version {0} de Traduxo est disponible. Voulez-vous la télécharger ?"] = "Traduxo {0} is available. Do you want to download it?",
        ["Rien n'est téléchargé ni installé sans votre accord. Vous pourrez aussi le faire plus tard depuis les paramètres."] = "Nothing is downloaded or installed without your consent. You can also do it later from the settings.",
        ["Plus tard"] = "Later",
        ["La version {0} est téléchargée. Elle ne sera installée qu'à votre demande."] = "Version {0} is downloaded. It will only be installed when you ask.",
        ["La version {0} de Traduxo est téléchargée. Voulez-vous l'installer maintenant ?"] = "Traduxo {0} is downloaded. Do you want to install it now?",
        ["Traduxo va redémarrer. Votre fichier de travail est enregistré sur le disque et ne sera pas touché."] = "Traduxo will restart. Your work file is saved on disk and won't be touched.",
        ["Installer"] = "Install",
        ["Erreur au démarrage de Traduxo"] = "Traduxo failed to start",

        // Erreurs d'installation
        ["Paquet de traduction illisible (en-tête « Key,{0} » attendu)."] = "Unreadable translation package (header “Key,{0}” expected).",
        ["Traduction refusée, le jeu la lirait mal : "] = "Translation refused, the game would read it wrong: ",
        ["Windows refuse d'écrire dans le dossier du jeu ({0}). Relancez Traduxo en tant qu'administrateur."] = "Windows won't let Traduxo write to the game folder ({0}). Restart Traduxo as administrator.",

        // Mode traducteur
        ["LANGUE CIBLE"] = "TARGET LANGUAGE",
        ["DOSSIER DE TRAVAIL"] = "WORK FOLDER",
        ["Ouvrir le dossier de travail"] = "Open work folder",
        ["ÉTAPE 1 · EXTRAIRE"] = "STEP 1 · EXTRACT",
        ["Récupérer tous les textes du jeu"] = "Get all the game's texts",
        ["Traduxo lit la base de textes du jeu et crée un fichier de travail (tableur) avec toutes les langues, plus la liste de ce qui manque dans la langue cible. Une copie de l'ancien fichier de travail est gardée."] =
            "Traduxo reads the game's text database and creates a work file (spreadsheet) with every language, plus the list of what is missing in the target language. A copy of the previous work file is kept.",
        ["Extraire les textes"] = "Extract texts",
        ["Voir ce qui reste à traduire"] = "See what's left to translate",
        ["ÉTAPE 2 · TRADUIRE"] = "STEP 2 · TRANSLATE",
        ["Remplir la colonne de la langue cible"] = "Fill in the target language column",
        ["Choisissez d'abord la langue cible, à gauche."] = "First choose the target language, on the left.",
        ["Ouvrir le fichier de travail"] = "Open work file",
        ["TRADUCTION AUTOMATIQUE (FACULTATIVE)"] = "MACHINE TRANSLATION (OPTIONAL)",
        ["Traduire les textes manquants"] = "Translate missing texts",
        ["au plus"] = "at most",
        ["textes"] = "texts",
        ["ÉTAPE 3 · CONTRÔLER"] = "STEP 3 · CHECK",
        ["Vérifier les balises"] = "Check the tags",
        ["Chaque traduction doit garder exactement les mêmes balises que l'anglais, sinon le jeu peut mal afficher le texte (pauses, couleurs, nom de la personne qui parle…)."] =
            "Each translation must keep exactly the same tags as the English, or the game may display the text wrong (pauses, colours, speaker name…).",
        ["Lancer le contrôle"] = "Run the check",
        ["ÉTAPE 4 · CRÉER LE PATCH"] = "STEP 4 · CREATE THE PATCH",
        ["Produire le fichier à copier dans le jeu"] = "Produce the file to copy into the game",
        ["Traduxo fabrique le fichier de traduction, puis le relit exactement comme le jeu le fera et compare chaque cellule. S'il y a le moindre écart, rien n'est écrit. Les fichiers du jeu ne sont jamais modifiés."] =
            "Traduxo builds the translation file, then reads it back exactly as the game will and compares every cell. If anything differs, nothing is written. The game's files are never changed.",
        ["Créer le patch"] = "Create the patch",
        ["Ouvrir le dossier du patch"] = "Open patch folder",
        ["Copier l'emplacement d'installation"] = "Copy install location",
        [" (désactivée)"] = " (disabled)",
        ["✔ Traduction possible"] = "✔ Translation possible",
        ["Pas encore pris en charge"] = "Not supported yet",
        ["Lecture des langues du jeu…"] = "Reading the game's languages…",
        ["Traduction depuis : {0} [{1}]"] = "Translating from: {0} [{1}]",
        ["{0} langues disponibles."] = "{0} languages available.",
        ["Remplir la colonne « {0} »"] = "Fill in the “{0}” column",
        ["Ouvrez le fichier de travail dans Excel ou LibreOffice et complétez la colonne {0} [{1}]. Gardez les balises telles quelles (<waitfor=0.3>, @perso:, {{0}}…) et ne supprimez aucune ligne."] =
            "Open the work file in Excel or LibreOffice and fill in the {0} [{1}] column. Keep tags as they are (<waitfor=0.3>, @perso:, {{0}}…) and don't delete any row.",
        ["Cette langue existe dans le jeu mais elle y est désactivée : le jeu risque de ne pas la proposer, même traduite."] = "This language exists in the game but is disabled: the game may not offer it, even translated.",
        ["Un fichier de travail existe déjà ({0:dd/MM/yyyy HH:mm}). Il contient toutes les langues : vous pouvez reprendre à l'étape 2."] = "A work file already exists ({0:MM/dd/yyyy HH:mm}). It holds every language: you can resume at step 2.",
        ["Lecture des textes du jeu…"] = "Reading the game's texts…",
        ["{0:N0} textes en {1} langues (version du {2}). "] = "{0:N0} texts in {1} languages (version of {2}). ",
        ["En {0} : {1:N0} sans traduction, {2:N0} identiques au texte source."] = "In {0}: {1:N0} untranslated, {2:N0} identical to the source text.",
        ["Extraction terminée."] = "Extraction done.",
        ["Liste des textes à traduire…"] = "List of texts to translate…",
        ["Liste à traduire ouverte."] = "To-translate list opened.",
        ["Indiquez un nombre de textes supérieur à 0."] = "Enter a number of texts above 0.",
        ["Envoyer au plus {0} textes à l'API Claude ? L'appel est facturé sur votre compte Anthropic. Une copie du fichier de travail est faite avant."] =
            "Send at most {0} texts to the Claude API? The call is billed to your Anthropic account. A copy of the work file is made first.",
        ["Traduction automatique…"] = "Machine translation…",
        ["Rien à traduire : tous les textes ont une traduction."] = "Nothing to translate: every text has a translation.",
        ["{0} traductions ajoutées. {1} rejetées (balises modifiées ou lot refusé), laissées vides."] = "{0} translations added. {1} rejected (tags changed or batch refused), left empty.",
        ["Traduction automatique terminée."] = "Machine translation done.",
        ["Contrôle des balises…"] = "Checking tags…",
        ["✔ Toutes les traductions ({0:N0}) gardent leurs balises. {1:N0} textes encore sans traduction."] = "✔ All translations ({0:N0}) keep their tags. {1:N0} texts still untranslated.",
        ["{0} traductions n'ont pas les mêmes balises que le texte source (sur {1:N0}). {2:N0} textes encore sans traduction."] = "{0} translations don't have the same tags as the source text (out of {1:N0}). {2:N0} texts still untranslated.",
        ["Manquantes : "] = "Missing: ",
        ["En trop : "] = "Extra: ",
        ["Contrôle terminé."] = "Check done.",
        ["Création du patch…"] = "Creating the patch…",
        ["Création du patch et contrôle aller-retour…"] = "Creating the patch and round-trip check…",
        ["Patch non créé :\n"] = "Patch not created:\n",
        ["Patch non créé."] = "Patch not created.",
        ["✔ Patch créé et vérifié cellule par cellule : {0}\n"] = "✔ Patch created and checked cell by cell: {0}\n",
        ["Pour l'utiliser, copiez-le dans : {0}"] = "To use it, copy it to: {0}",
        ["\nÀ savoir : {0} cellules valent « - » ou ne contiennent que des guillemets ; le jeu les lira vides."] = "\nNote: {0} cells are “-” or only quotes; the game will read them as empty.",
        ["Patch créé."] = "Patch created.",
        ["Le patch n'a pas encore été créé."] = "The patch hasn't been created yet.",
        ["Emplacement copié : {0}"] = "Location copied: {0}",
        ["Clé API trouvée. Les textes manquants sont envoyés à Claude par lots ; toute traduction qui change les balises est rejetée."] = "API key found. Missing texts are sent to Claude in batches; any translation that changes the tags is rejected.",
        ["Facultatif : définissez la variable d'environnement ANTHROPIC_API_KEY (clé de la console Anthropic), puis relancez Traduxo."] = "Optional: set the ANTHROPIC_API_KEY environment variable (key from the Anthropic console), then restart Traduxo.",
        ["La traduction automatique utilise l'API Claude d'Anthropic (payante, à l'usage).\n\n1. Créez une clé sur console.anthropic.com.\n2. Enregistrez-la dans la variable d'environnement utilisateur ANTHROPIC_API_KEY.\n3. Relancez Traduxo.\n\nLa clé n'est jamais enregistrée par Traduxo."] =
            "Machine translation uses Anthropic's Claude API (paid, pay-as-you-go).\n\n1. Create a key at console.anthropic.com.\n2. Save it in the ANTHROPIC_API_KEY user environment variable.\n3. Restart Traduxo.\n\nTraduxo never stores the key.",
        ["Clé API trouvée (ANTHROPIC_API_KEY).\n\n"] = "API key found (ANTHROPIC_API_KEY).\n\n",
        ["Aucune clé API trouvée.\n\n"] = "No API key found.\n\n",
    };
}
