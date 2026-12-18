# Traduxo

Windows app that installs video game translations in one click, without changing the game's files.

## For players

1. **Find your game**: "Find my games" lists the games installed by Steam (all libraries), Epic Games, EA app, Battle.net, GOG, Ubisoft Connect, Rockstar, Riot, Amazon Games, Xbox and itch.io, or you can pick the game folder by hand. Games with an available translation are marked "Translation ready".
2. **Install**: choose the language, then "Install translation". Traduxo downloads the translation from the [`traductions`](https://github.com/SomnyFR/Traduxo/tree/traductions) branch, rebuilds the patch from the player's own copy of the game, checks it and adds it to the game.
3. **Already installed**: Traduxo recognises it and offers "Check for update" (reinstalls only if the translation or the game changed) and "Remove translation", which puts the game back as it was (a translation file that was already there is kept aside at install time, then restored).

Available translations: *Lost and Found Co.* in French. Translations are made on request, game by game, and published on the `traductions` branch (format described in its README).

The interface is available in English and French: it follows the Windows language, and can be changed in Settings.

## Translator mode

Turned on in Settings, it shows the tools used to prepare a translation:

1. **Extract**: all the game's texts go into a work file (spreadsheet, every language), with the list of what is missing in the target language (`a_traduire_<code>.csv`).
2. **Translate**: by hand in Excel/LibreOffice, or automatically with the Claude API (optional, key in the `ANTHROPIC_API_KEY` environment variable).
3. **Check**: each translation must keep the same tags as the source text (English if available) (`<waitfor=0.3>`, `@perso:`, `{0}`…).
4. **Create the patch**: the file is read back exactly as the game will read it and compared cell by cell before being written.

Fully supported today: Unity (Mono) games using I2 Localization (`StreamingAssets\strings.loc`). Only the languages the game already declares are offered; a language disabled by the game can be translated, but the game may not offer it.

Updates come from GitHub releases: Traduxo offers to download them, then to install them; nothing happens without your consent.

## Development

- .NET 10, WPF; Velopack 1.2.0 for updates; AssetsTools.NET to read Unity files.
- Tests: `dotnet test`.
- Release: `Packaging\Build-Release.ps1 -Version X.Y.Z` (creates `Releases\X.Y.Z`, publishes nothing).
