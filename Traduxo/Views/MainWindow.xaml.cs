using System.Diagnostics;
using System.IO;
using System.Windows;
using Traduxo.Engine;
using Traduxo.Services;

namespace Traduxo.Views;

public partial class MainWindow : Window
{
    private readonly AppSettings settings = AppSettings.Load();
    private UpdateService? updates;
    private string? game;
    private Detection? detection;
    private I2Source? source;       // lue une fois par jeu
    private string? lastPatch;
    private bool busy;

    private sealed record IssueView(string Key, string Summary, string Translation);

    /// <summary>Langue proposée comme cible : une des langues déjà déclarées par le jeu.</summary>
    private sealed record LanguageItem(string Code, string Name, bool Disabled)
    {
        public override string ToString() => $"{Name} [{Code}]" + (Disabled ? L.T(" (désactivée)") : "");
    }

    /// <summary>Ligne de la liste des jeux installés.</summary>
    private sealed record GameRow(string Name, string Folder, string Launcher, bool Available, string Status, Brush StatusBrush, System.Windows.Media.ImageSource? Cover)
    {
        public string Where => $"{Launcher} · {Folder}";
    }

    /// <summary>Jaquette réduite (fichier local ou adresse web) ; null si illisible : la carte garde sa manette grise.</summary>
    private static System.Windows.Media.ImageSource? LoadCover(string? image)
    {
        if (image == null) return null;
        try
        {
            var bitmap = new System.Windows.Media.Imaging.BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(image);
            bitmap.DecodePixelWidth = 280;
            bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            return bitmap;
        }
        catch (Exception) { return null; }
    }

    private List<GameRow> library = [];

    private string srcCode = "en";
    private LanguageItem? target;

    public MainWindow()
    {
        InitializeComponent();
        L.Apply(this);
        UiLanguageBox.SelectedIndex = settings.UiLanguage switch { "fr" => 1, "en" => 2, _ => 0 };
        ShowHome();
        RefreshSettings();
        ApplyTranslatorMode();
        Loaded += (_, _) => PageMotion.Enter(HomePage);
        // Vérification : « --capture image.png [dossier du jeu] [page] » enregistre la fenêtre en image puis quitte.
        var args = Environment.GetCommandLineArgs();
        var capture = Array.IndexOf(args, "--capture");
        if (capture > 0 && capture + 1 < args.Length)
            ContentRendered += async (_, _) =>
            {
                if (capture + 2 < args.Length && args[capture + 2] == "detection")
                {
                    Detect_Click(this, new RoutedEventArgs());
                    await Task.Delay(300);
                    while (!DetectButton.IsEnabled) await Task.Delay(200);
                    if (capture + 3 < args.Length) { LibrarySearch.Text = args[capture + 3]; await Task.Delay(100); }
                    LibraryCard.BringIntoView();
                }
                else if (capture + 2 < args.Length)
                {
                    OpenGame(args[capture + 2]);
                    while (InstallInfo.Text == SearchingText) await Task.Delay(100);
                    if (capture + 3 < args.Length && args[capture + 3] is "installer" or "desinstaller" or "maj")
                    {
                        while (busy) await Task.Delay(100);
                        if (args[capture + 3] == "maj") Update_Click(this, new RoutedEventArgs());
                        else if (args[capture + 3] == "installer") Install_Click(this, new RoutedEventArgs());
                        else Remove_Click(this, new RoutedEventArgs());
                        while (busy) await Task.Delay(100);
                    }
                }
                if (capture + 3 < args.Length && args[capture + 3] == "parametres") Settings_Click(this, new RoutedEventArgs());
                if (capture + 3 < args.Length && args[capture + 3] == "etapes")
                {
                    while (busy || target == null) await Task.Delay(100);
                    ExtractResult.Text = "";
                    Extract_Click(this, new RoutedEventArgs());
                    while (busy || ExtractResult.Text.Length == 0) await Task.Delay(100);
                    Check_Click(this, new RoutedEventArgs());
                    while (busy || CheckResult.Text.Length == 0) await Task.Delay(100);
                    if (capture + 4 < args.Length && args[capture + 4] == "bas")
                    {
                        Build_Click(this, new RoutedEventArgs());
                        while (busy || BuildResult.Text.Length == 0) await Task.Delay(100);
                        StepsScroll.ScrollToBottom();
                    }
                }
                await Task.Delay(900);   // fin des animations d'arrivée
                var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
                var root = (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetChild(this, 0);   // fond + marges
                var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(root.ActualWidth * dpi.DpiScaleX), (int)(root.ActualHeight * dpi.DpiScaleY),
                    dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
                bmp.Render(root);
                var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                using (var f = File.Create(args[capture + 1])) png.Save(f);
                Application.Current.Shutdown();
            };
        // Essais : « --ecran2 » ouvre la fenêtre sur le deuxième écran, sans prendre le premier plan.
        if (Environment.GetCommandLineArgs().Contains("--ecran2")
            && System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s => !s.Primary) is { } screen)
        {
            ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            var area = screen.WorkingArea;
            Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
            Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
        }
    }

    public void AttachUpdates(UpdateService service)
    {
        updates = service;
        service.Changed += (_, _) => Dispatcher.BeginInvoke(RefreshUpdates);
        RefreshUpdates();
    }

    // ---------------------------------------------------------------------------
    // PAGES
    // ---------------------------------------------------------------------------

    private void Show(FrameworkElement page)
    {
        foreach (FrameworkElement p in new FrameworkElement[] { HomePage, GamePage, SettingsPage })
            p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
        BackButton.Visibility = page == HomePage ? Visibility.Collapsed : Visibility.Visible;
        SettingsButton.Visibility = page == SettingsPage ? Visibility.Collapsed : Visibility.Visible;
        PageMotion.Enter(page);
    }

    private void RemoveRecent_Click(object sender, RoutedEventArgs e)
    {
        settings.RecentGames.Remove((string)((Button)sender).Tag);
        settings.Save();
        RefreshRecents();
    }

    private void ShowHome()
    {
        RefreshRecents();
        Show(HomePage);
    }

    private void RefreshRecents()
    {
        RecentList.ItemsSource = settings.RecentGames.Where(Directory.Exists).ToList();
        RecentTitle.Visibility = RecentList.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (SettingsPage.IsVisible && game != null) Show(GamePage);
        else ShowHome();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        RefreshSettings();
        Show(SettingsPage);
    }

    // ---------------------------------------------------------------------------
    // CHOIX DU JEU
    // ---------------------------------------------------------------------------

    private static string? PickFolder(string title, string? start = null)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = title, UseDescriptionForTitle = true, SelectedPath = start ?? "" };
        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : null;
    }

    private void ChooseGame_Click(object sender, RoutedEventArgs e)
    {
        var steam = @"C:\Program Files (x86)\Steam\steamapps\common";
        var folder = PickFolder(L.T("Dossier d'installation du jeu"), game != null ? Path.GetDirectoryName(game) : Directory.Exists(steam) ? steam : null);
        if (folder != null) OpenGame(folder);
    }

    private void Recent_Click(object sender, RoutedEventArgs e) => OpenGame((string)((Button)sender).Tag);
    private void LibraryGame_Click(object sender, RoutedEventArgs e) => OpenGame((string)((Button)sender).Tag);

    // ---------------------------------------------------------------------------
    // DÉTECTION DES JEUX INSTALLÉS
    // ---------------------------------------------------------------------------

    private async void Detect_Click(object sender, RoutedEventArgs e)
    {
        DetectButton.IsEnabled = false;
        LibraryCard.Visibility = Visibility.Visible;
        LibraryInfo.Text = L.T("Recherche des jeux installés…");
        try
        {
            var games = await Task.Run(GameLibrary.Scan);
            var list = await GetCatalog();
            Brush ok = (Brush)FindResource("AppAccentBrush"), other = (Brush)FindResource("AppSecondaryTextBrush");
            library = games.Select(g => list != null && Catalog.Match(list, g.Folder) != null
                                       ? new GameRow(g.Name, g.Folder, g.Launcher, true, L.T("✔ Traduction prête"), ok, LoadCover(g.Image))
                                       : new GameRow(g.Name, g.Folder, g.Launcher, false, L.T("Pas de traduction"), other, LoadCover(g.Image)))
                           .OrderByDescending(r => r.Available).ToList();   // les jeux traduits en tête
            ApplyLibraryFilter();
            var perLauncher = string.Join(", ", library.GroupBy(r => r.Launcher).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"));
            var ready = library.Where(r => r.Available).Select(r => r.Name.TrimEnd('.')).ToList();
            LibraryInfo.Text = library.Count == 0 ? L.T("Aucun jeu trouvé. Indiquez le dossier du jeu avec « Choisir le dossier du jeu… ».")
                : L.F("{0} jeux trouvés ({1}). ", library.Count, perLauncher)
                  + (list == null ? L.T("Liste des traductions injoignable : vérifiez votre connexion internet.")
                     : ready.Count == 0 ? L.T("Pas encore de traduction pour vos jeux.")
                     : L.F("Traduction disponible pour : {0}. Cliquez sur un jeu pour l'ouvrir.", string.Join(", ", ready)));
            SetStatus(L.F("{0} jeux trouvés.", library.Count));
        }
        catch (Exception ex) { LibraryInfo.Text = L.T("Recherche impossible : ") + ex.Message; }
        finally { DetectButton.IsEnabled = true; }
    }

    private void LibrarySearch_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => ApplyLibraryFilter();

    private void ApplyLibraryFilter()
    {
        var q = LibrarySearch.Text.Trim();
        LibraryList.ItemsSource = q.Length == 0 ? library
            : library.Where(r => r.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) || r.Launcher.Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
    }

    private void OpenGame(string folder)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));   // même clé partout (réglages, récents), quelle que soit l'écriture du chemin
        try { detection = GameDetector.Detect(folder); }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Traduxo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        game = folder;
        source = null;
        lastPatch = null;
        settings.Remember(folder);

        GameName.Text = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        GameEngine.Text = detection.Engine;
        GameSupport.Text = L.T(detection.Supported ? "✔ Traduction possible" : "Pas encore pris en charge");
        GameSupport.Foreground = (Brush)FindResource(detection.Supported ? "AppAccentBrush" : "AppHighlightBrush");
        GameHints.Text = string.Join("\n", detection.TextHints.Select(h => "• " + h).Concat(detection.Notes));
        WorkDirText.Text = settings.WorkDir(folder);
        foreach (var t in new[] { ExtractResult, TranslateResult, CheckResult, BuildResult }) t.Text = "";
        IssuesBox.Visibility = Visibility.Collapsed;
        TranslatorSteps.IsEnabled = detection.Supported;
        TranslatorSteps.Opacity = detection.Supported ? 1 : 0.5;
        StepsScroll.ScrollToTop();
        target = null;
        TargetLanguage.ItemsSource = null;
        LanguagePanel.Visibility = detection.Supported ? Visibility.Visible : Visibility.Collapsed;
        RefreshButtons();
        Show(GamePage);
        SetStatus($"{GameName.Text} : {detection.Engine}.");
        if (detection.Supported && settings.TranslatorMode) _ = LoadLanguages();   // langues de travail : utiles aux seuls traducteurs
        _ = LoadInstallCard();
    }

    // ---------------------------------------------------------------------------
    // INSTALLATION D'UNE TRADUCTION PUBLIÉE
    // ---------------------------------------------------------------------------

    private static string SearchingText => L.T("Recherche d'une traduction pour ce jeu…");
    private List<CatalogGame>? catalog;

    /// <summary>Liste des traductions publiées ; null hors ligne (on réessaie à la prochaine ouverture).</summary>
    private async Task<List<CatalogGame>?> GetCatalog()
    {
        try { return catalog ??= await Catalog.LoadAsync(); }
        catch (Exception) { return null; }
    }

    private InstalledTranslation? installed;   // traduction de Traduxo présente dans le jeu ouvert

    /// <summary>Traduction de Traduxo réellement présente : le strings.loc du jeu est celui qu'on a écrit
    /// (sinon le jeu a été réinstallé ou un autre outil l'a remplacé, et on l'oublie).</summary>
    private InstalledTranslation? FindInstalled(string folder, string? dataDir)
    {
        var loc = dataDir == null ? null : Catalog.LocPath(dataDir);
        // Installée par une version précédente : on prend le fichier présent pour le nôtre ; la prochaine recherche de mise à jour le refera.
        if (settings.InstalledTranslations.Remove(folder, out var oldCode) && loc != null && File.Exists(loc))
        {
            settings.Translations[folder] = new InstalledTranslation(oldCode, "", "", Catalog.Hash(File.ReadAllBytes(loc)));
            settings.Save();
        }
        if (settings.Translations.GetValueOrDefault(folder) is not { } entry) return null;
        if (loc != null && File.Exists(loc) && Catalog.Hash(File.ReadAllBytes(loc)) == entry.LocHash) return entry;
        settings.Translations.Remove(folder);
        settings.Save();
        return null;
    }

    private async Task LoadInstallCard()
    {
        var folder = game!;
        InstallControls.Visibility = Visibility.Collapsed;
        InstallResult.Text = "";
        InstallInfo.Text = SearchingText;
        installed = FindInstalled(folder, detection?.DataDir);
        var list = await GetCatalog();
        if (folder != game) return;   // un autre jeu a été ouvert entre-temps
        var entry = list == null ? null : Catalog.Match(list, folder);
        InstallInfo.Text = L.T(list == null ? "Impossible de joindre la liste des traductions. Vérifiez votre connexion internet, puis rouvrez le jeu."
            : entry == null ? "Pas encore de traduction pour ce jeu."
            : "Traduxo ajoute la traduction au jeu sans modifier ses fichiers ; la supprimer remet le jeu comme avant.");
        if (entry == null) return;
        var ui = System.Globalization.CultureInfo.CurrentUICulture;
        InstallLanguage.ItemsSource = entry.Languages;
        InstallLanguage.SelectedItem = entry.Languages.FirstOrDefault(l => l.Code == installed?.Code)
                                       ?? entry.Languages.FirstOrDefault(l => l.Code == ui.Name || l.Code == ui.TwoLetterISOLanguageName)
                                       ?? entry.Languages[0];
        if (installed != null) InstallResult.Text = L.F("✔ Traduction installée : {0}.", ((CatalogPack)InstallLanguage.SelectedItem).Name);
        InstallControls.Visibility = Visibility.Visible;
        RefreshButtons();
    }

    /// <summary>Télécharge le paquet, refait le patch sur la base actuelle du jeu et l'écrit ; renvoie le nombre de textes appliqués et ignorés.</summary>
    private async Task<(int Applied, int Unknown)> InstallPack(CatalogPack pack, string csv, IProgress<string> progress)
    {
        var (folder, dataDir) = (game!, detection!.DataDir!);
        var s = await Source(progress);
        SetStatus(L.T("Préparation de la traduction…"));
        var (loc, applied, unknown) = await Task.Run(() => Catalog.Build(s, csv, pack.Code));
        var ours = installed != null;
        await Task.Run(() => Catalog.Install(dataDir, loc, ours));
        installed = new InstalledTranslation(pack.Code, Catalog.Hash(csv), s.Version, Catalog.Hash(loc));
        settings.Translations[folder] = installed;
        settings.Save();
        return (applied, unknown.Count);
    }

    private async void Install_Click(object sender, RoutedEventArgs e) => await Run(L.T("Téléchargement de la traduction…"), async progress =>
    {
        var pack = (CatalogPack)InstallLanguage.SelectedItem;
        var (applied, unknown) = await InstallPack(pack, await Catalog.DownloadAsync(pack), progress);
        InstallResult.Text = L.F("✔ {0} installé ({1:N0} textes traduits). Lancez le jeu et choisissez {0} dans ses options.", pack.Name, applied)
                             + (unknown > 0 ? L.F("\n{0:N0} textes ne correspondent plus au jeu (mis à jour ?) et ont été ignorés.", unknown) : "");
        SetStatus(L.F("Traduction {0} installée.", pack.Name));
    });

    /// <summary>Réinstalle seulement si la traduction publiée ou le jeu ont changé depuis l'installation.</summary>
    private async void Update_Click(object sender, RoutedEventArgs e) => await Run(L.T("Recherche d'une mise à jour…"), async progress =>
    {
        var pack = (CatalogPack)InstallLanguage.SelectedItem;
        catalog = null;   // relire la liste publiée, elle a pu changer depuis l'ouverture
        var csv = await Catalog.DownloadAsync(pack);
        var s = await Source(progress);
        var (newPack, newGame) = (Catalog.Hash(csv) != installed!.PackHash, s.Version != installed.GameVersion);
        if (!newPack && !newGame)
        {
            InstallResult.Text = L.F("✔ {0} est déjà à jour.", pack.Name);
            SetStatus(L.T("Traduction à jour."));
            return;
        }
        var (applied, _) = await InstallPack(pack, csv, progress);
        InstallResult.Text = L.F("✔ Mise à jour installée ({0:N0} textes traduits) : ", applied)
                             + L.T(newPack && newGame ? "nouvelle traduction, adaptée à la nouvelle version du jeu." : newPack ? "nouvelle version de la traduction." : "traduction adaptée à la nouvelle version du jeu.");
        SetStatus(L.T("Traduction mise à jour."));
    });

    private async void Remove_Click(object sender, RoutedEventArgs e) => await Run(L.T("Suppression de la traduction…"), async _ =>
    {
        var (folder, dataDir) = (game!, detection!.DataDir!);
        var restored = await Task.Run(() => Catalog.Uninstall(dataDir));
        installed = null;
        settings.Translations.Remove(folder);
        settings.Save();
        InstallResult.Text = L.T(restored ? "Traduction supprimée : le fichier de traduction présent avant Traduxo a été remis."
                                          : "Traduction supprimée : le jeu est revenu à son état d'origine.");
        SetStatus(L.T("Traduction supprimée."));
    });

    /// <summary>Lit les langues de la base du jeu et sélectionne la langue cible : celle déjà choisie pour ce jeu, sinon celle de Windows.</summary>
    private Task LoadLanguages() => Run(L.T("Lecture des langues du jeu…"), async progress =>
    {
        var headers = (await Source(progress)).Headers;
        srcCode = Workflow.SourceCode(headers);
        var items = headers.Where(h => WorkCsv.Code(h) != srcCode)
                           .Select(h => new LanguageItem(WorkCsv.Code(h), WorkCsv.Name(h), h.StartsWith('$'))).ToList();
        SourceLanguageText.Text = L.F("Traduction depuis : {0} [{1}]", WorkCsv.Name(headers.First(h => WorkCsv.Code(h) == srcCode)), srcCode);
        var ui = System.Globalization.CultureInfo.CurrentUICulture;
        var saved = settings.TargetLanguages.GetValueOrDefault(game!);
        TargetLanguage.ItemsSource = items;
        TargetLanguage.SelectedItem = items.FirstOrDefault(i => i.Code == saved)
                                      ?? items.FirstOrDefault(i => i.Code == ui.Name)
                                      ?? items.FirstOrDefault(i => i.Code == ui.TwoLetterISOLanguageName)
                                      ?? items.FirstOrDefault(i => i.Code.StartsWith(ui.TwoLetterISOLanguageName + "-"))
                                      ?? items.FirstOrDefault();
        SetStatus(L.F("{0} langues disponibles.", items.Count));
    });

    private void TargetLanguage_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        target = TargetLanguage.SelectedItem as LanguageItem;
        if (target == null || game == null) return;
        settings.TargetLanguages[game] = target.Code;
        settings.Save();
        TranslateTitle.Text = L.F("Remplir la colonne « {0} »", target.Name);
        TranslateHelp.Text = L.F("Ouvrez le fichier de travail dans Excel ou LibreOffice et complétez la colonne {0} [{1}]. Gardez les balises telles quelles (<waitfor=0.3>, @perso:, {{0}}…) et ne supprimez aucune ligne.", target.Name, target.Code);
        TargetNote.Text = target.Disabled
            ? L.T("Cette langue existe dans le jeu mais elle y est désactivée : le jeu risque de ne pas la proposer, même traduite.")
            : "";
        TargetNote.Visibility = target.Disabled ? Visibility.Visible : Visibility.Collapsed;
        // Les résultats affichés concernaient la langue précédente.
        foreach (var t in new[] { TranslateResult, CheckResult }) t.Text = "";
        IssuesBox.Visibility = Visibility.Collapsed;
        ExtractResult.Text = File.Exists(WorkFile)
            ? L.F("Un fichier de travail existe déjà ({0:dd/MM/yyyy HH:mm}). Il contient toutes les langues : vous pouvez reprendre à l'étape 2.", File.GetLastWriteTime(WorkFile))
            : "";
        RefreshButtons();
    }

    private string WorkDir => settings.WorkDir(game!);
    private string WorkFile => Path.Combine(WorkDir, Workflow.WorkFile);
    private string PatchFile => Path.Combine(WorkDir, "patch", Workflow.OutputFile);

    // ---------------------------------------------------------------------------
    // ÉTAPES
    // ---------------------------------------------------------------------------

    /// <summary>Lance un travail long hors de l'interface ; les boutons restent grisés pendant ce temps.</summary>
    private async Task Run(string status, Func<IProgress<string>, Task> work)
    {
        if (busy) return;
        busy = true;
        RefreshButtons();
        SetStatus(status);
        try { await work(new Progress<string>(SetStatus)); }
        catch (Exception ex)
        {
            SetStatus(L.T("Erreur : ") + ex.Message);
            MessageBox.Show(this, ex.Message, "Traduxo", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            busy = false;
            RefreshButtons();
        }
    }

    private async Task<I2Source> Source(IProgress<string> progress)
    {
        if (source != null) return source;
        var d = detection!;
        source = await Task.Run(() => Workflow.LoadSource(d, new Progress<string>(f => progress.Report(L.F("Lecture de {0}…", f)))));
        return source;
    }

    private async void Extract_Click(object sender, RoutedEventArgs e) => await Run(L.T("Lecture des textes du jeu…"), async progress =>
    {
        var s = await Source(progress);
        var dir = WorkDir;
        var (src, dst) = (srcCode, target!.Code);
        var r = await Task.Run(() => Workflow.Extract(s, dir, src, dst));
        ExtractResult.Text = L.F("{0:N0} textes en {1} langues (version du {2}). ", r.Terms, r.Languages, r.Version)
                             + L.F("En {0} : {1:N0} sans traduction, {2:N0} identiques au texte source.", target.Name, r.Missing, r.Identical);
        SetStatus(L.T("Extraction terminée."));
    });

    private void OpenWork_Click(object sender, RoutedEventArgs e) => OpenFile(WorkFile);
    // La liste est refaite à partir du fichier de travail : elle tient compte des traductions déjà saisies.
    private async void OpenTodo_Click(object sender, RoutedEventArgs e) => await Run(L.T("Liste des textes à traduire…"), async _ =>
    {
        var (file, src, dst) = (WorkFile, srcCode, target!.Code);
        OpenFile(await Task.Run(() => Workflow.Todo(file, src, dst)));
        SetStatus(L.T("Liste à traduire ouverte."));
    });
    private void OpenWorkDir_Click(object sender, RoutedEventArgs e) { Directory.CreateDirectory(WorkDir); OpenFile(WorkDir); }

    private async void Translate_Click(object sender, RoutedEventArgs e)
    {
        if (!ClaudeTranslator.HasKey)
        {
            MessageBox.Show(this, L.T(ClaudeHelp), "Traduxo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!int.TryParse(TranslateMax.Text, out var max) || max <= 0)
        {
            MessageBox.Show(this, L.T("Indiquez un nombre de textes supérieur à 0."), "Traduxo");
            return;
        }
        if (MessageBox.Show(this, L.F("Envoyer au plus {0} textes à l'API Claude ? L'appel est facturé sur votre compte Anthropic. Une copie du fichier de travail est faite avant.", max),
                "Traduxo", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        await Run(L.T("Traduction automatique…"), async progress =>
        {
            var file = WorkFile;
            var (headers, rows) = WorkCsv.Read(file);
            int s = WorkCsv.Column(headers, srcCode), d = WorkCsv.Column(headers, target!.Code);
            var todo = rows.Where(r => WorkCsv.Status(r, s, d) == "manquant").Take(max).ToList();
            if (todo.Count == 0) { TranslateResult.Text = L.T("Rien à traduire : tous les textes ont une traduction."); return; }
            File.Copy(file, file + ".bak", overwrite: true);
            var result = await ClaudeTranslator.TranslateAsync(todo, s, d, headers[s - 2], headers[d - 2], progress, CancellationToken.None);
            WorkCsv.Write(file, headers, rows);
            TranslateResult.Text = L.F("{0} traductions ajoutées. {1} rejetées (balises modifiées ou lot refusé), laissées vides.", result.Done, result.Rejected.Count)
                                   + (result.Rejected.Count > 0 ? "\n" + string.Join("\n", result.Rejected.Take(8)) : "");
            SetStatus(L.T("Traduction automatique terminée."));
        });
    }

    private async void Check_Click(object sender, RoutedEventArgs e) => await Run(L.T("Contrôle des balises…"), async _ =>
    {
        var (file, src, dst) = (WorkFile, srcCode, target!.Code);
        var r = await Task.Run(() => Workflow.Check(file, src, dst));
        CheckResult.Text = r.Issues.Count == 0
            ? L.F("✔ Toutes les traductions ({0:N0}) gardent leurs balises. {1:N0} textes encore sans traduction.", r.Translated, r.Missing)
            : L.F("{0} traductions n'ont pas les mêmes balises que le texte source (sur {1:N0}). {2:N0} textes encore sans traduction.", r.Issues.Count, r.Translated, r.Missing);
        IssuesList.ItemsSource = r.Issues.Take(300).Select(i => new IssueView(i.Key,
            string.Join("   ", new[] { i.Missing.Count > 0 ? L.T("Manquantes : ") + string.Join(" ", i.Missing) : "", i.Extra.Count > 0 ? L.T("En trop : ") + string.Join(" ", i.Extra) : "" }.Where(x => x.Length > 0)),
            i.Translation)).ToList();
        IssuesBox.Visibility = r.Issues.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        SetStatus(L.T("Contrôle terminé."));
    });

    private async void Build_Click(object sender, RoutedEventArgs e) => await Run(L.T("Création du patch…"), async progress =>
    {
        var s = await Source(progress);
        var (file, output, d) = (WorkFile, PatchFile, detection!);
        progress.Report(L.T("Création du patch et contrôle aller-retour…"));
        var r = await Task.Run(() => Workflow.Build(s, d, file, output));
        if (!r.Ok)
        {
            BuildResult.Text = L.T("Patch non créé :\n") + string.Join("\n", r.Errors.Take(12));
            SetStatus(L.T("Patch non créé."));
            return;
        }
        lastPatch = r.OutputFile;
        BuildResult.Text = L.F("✔ Patch créé et vérifié cellule par cellule : {0}\n", r.OutputFile)
                           + L.F("Pour l'utiliser, copiez-le dans : {0}", r.InstallPath)
                           + (r.Losses.Count > 0 ? L.F("\nÀ savoir : {0} cellules valent « - » ou ne contiennent que des guillemets ; le jeu les lira vides.", r.Losses.Count) : "");
        SetStatus(L.T("Patch créé."));
    });

    private void OpenPatch_Click(object sender, RoutedEventArgs e)
    {
        var path = lastPatch ?? PatchFile;
        if (File.Exists(path)) Process.Start("explorer.exe", $"/select,\"{path}\"");
        else MessageBox.Show(this, L.T("Le patch n'a pas encore été créé."), "Traduxo");
    }

    private void CopyInstall_Click(object sender, RoutedEventArgs e)
    {
        var target = Path.Combine(detection!.DataDir!, "StreamingAssets");
        System.Windows.Clipboard.SetText(target);
        SetStatus(L.F("Emplacement copié : {0}", target));
    }

    private void RefreshButtons()
    {
        var hasWork = game != null && File.Exists(WorkFile);
        var ready = !busy && target != null;   // les étapes dépendent de la langue cible
        TargetLanguage.IsEnabled = !busy && TargetLanguage.Items.Count > 0;
        ExtractButton.IsEnabled = ready;
        OpenTodoButton.IsEnabled = ready && hasWork;
        OpenWorkButton.IsEnabled = hasWork;
        TranslateButton.IsEnabled = ready && hasWork;
        CheckButton.IsEnabled = ready && hasWork;
        BuildButton.IsEnabled = !busy && hasWork;
        OpenPatchButton.IsEnabled = game != null && File.Exists(lastPatch ?? PatchFile);
        CopyInstallButton.IsEnabled = detection?.DataDir != null;
        // Déjà installée : on propose la mise à jour et la suppression, jamais une deuxième installation.
        InstallButton.Visibility = installed == null ? Visibility.Visible : Visibility.Collapsed;
        UpdateButton.Visibility = RemoveButton.Visibility = installed != null ? Visibility.Visible : Visibility.Collapsed;
        InstallLanguage.IsEnabled = !busy && installed == null;
        InstallButton.IsEnabled = UpdateButton.IsEnabled = !busy && InstallLanguage.SelectedItem != null && detection?.DataDir != null;
        RemoveButton.IsEnabled = !busy;
        ClaudeInfo.Text = L.T(ClaudeTranslator.HasKey
            ? "Clé API trouvée. Les textes manquants sont envoyés à Claude par lots ; toute traduction qui change les balises est rejetée."
            : "Facultatif : définissez la variable d'environnement ANTHROPIC_API_KEY (clé de la console Anthropic), puis relancez Traduxo.");
    }

    // ---------------------------------------------------------------------------
    // PARAMÈTRES
    // ---------------------------------------------------------------------------

    private const string ClaudeHelp =
        "La traduction automatique utilise l'API Claude d'Anthropic (payante, à l'usage).\n\n"
        + "1. Créez une clé sur console.anthropic.com.\n"
        + "2. Enregistrez-la dans la variable d'environnement utilisateur ANTHROPIC_API_KEY.\n"
        + "3. Relancez Traduxo.\n\n"
        + "La clé n'est jamais enregistrée par Traduxo.";

    /// <summary>Change la langue tout de suite : textes fixes traduits sur place, textes calculés refaits.</summary>
    private void UiLanguage_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        var choice = (string)((FrameworkElement)UiLanguageBox.SelectedItem).Tag;
        if (choice == settings.UiLanguage || !IsLoaded) return;
        settings.UiLanguage = choice;
        settings.Save();
        var wasEnglish = L.English;
        L.Set(choice);
        if (L.English != wasEnglish) L.Apply(this);
        RefreshSettings();
        RefreshRecents();
        if (game != null) _ = LoadInstallCard();
        SetStatus(L.T("Prêt."));
    }

    private void TranslatorMode_Click(object sender, RoutedEventArgs e)
    {
        settings.TranslatorMode = TranslatorModeSwitch.IsChecked == true;
        settings.Save();
        ApplyTranslatorMode();
        if (settings.TranslatorMode && detection?.Supported == true && TargetLanguage.ItemsSource == null) _ = LoadLanguages();
    }

    private void ApplyTranslatorMode()
    {
        TranslatorModeSwitch.IsChecked = settings.TranslatorMode;
        var v = settings.TranslatorMode ? Visibility.Visible : Visibility.Collapsed;
        foreach (var element in new UIElement[] { TranslatorInfo, TranslatorSteps, WorkRootCard, TranslatorSettings }) element.Visibility = v;
    }

    private void RefreshSettings()
    {
        WorkRootText.Text = settings.WorkRoot;
        ClaudeSettingsText.Text = L.T(ClaudeTranslator.HasKey ? "Clé API trouvée (ANTHROPIC_API_KEY).\n\n" : "Aucune clé API trouvée.\n\n") + L.T(ClaudeHelp);
    }

    private void RefreshUpdates()
    {
        if (updates == null) return;
        VersionText.Text = $"Traduxo {updates.CurrentVersion}";
        UpdateStatus.Text = updates.Status;
        CheckUpdateButton.IsEnabled = updates.CanCheck;
        DownloadUpdateButton.Visibility = updates.CanDownload ? Visibility.Visible : Visibility.Collapsed;
        InstallUpdateButton.Visibility = updates.CanInstall ? Visibility.Visible : Visibility.Collapsed;
        if (!busy) SetStatus(StatusText.Text.Length == 0 ? L.T("Prêt.") : null);
    }

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e) { if (updates != null) await updates.CheckAsync(); }
    private async void DownloadUpdate_Click(object sender, RoutedEventArgs e) { if (updates != null) await updates.DownloadAsync(); }
    private void InstallUpdate_Click(object sender, RoutedEventArgs e) => updates?.Install();

    private void ChangeWorkRoot_Click(object sender, RoutedEventArgs e)
    {
        var folder = PickFolder(L.T("Dossier où ranger les traductions"), settings.WorkRoot);
        if (folder == null) return;
        settings.WorkRoot = folder;
        settings.Save();
        RefreshSettings();
        if (game != null) WorkDirText.Text = WorkDir;
    }

    private void OpenWorkRoot_Click(object sender, RoutedEventArgs e) { Directory.CreateDirectory(settings.WorkRoot); OpenFile(settings.WorkRoot); }

    // ---------------------------------------------------------------------------
    // OUTILS
    // ---------------------------------------------------------------------------

    private void OpenFile(string path)
    {
        if (!Path.Exists(path)) { MessageBox.Show(this, L.F("Introuvable : {0}", path), "Traduxo"); return; }
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private string lastStatus = "";

    private void SetStatus(string? text)
    {
        if (text != null) lastStatus = text;
        var version = updates?.CurrentVersion ?? typeof(App).Assembly.GetName().Version?.ToString(3);
        StatusText.Text = $"Traduxo {version}  ·  {lastStatus}" + (updates != null && !busy ? $"  ·  {updates.Status}" : "");
    }
}
