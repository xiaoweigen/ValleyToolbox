# Localization / 本地化

Game language controls this SMAPI mod's UI. English is the fallback in
**ValleyToolbox/i18n/default.json**; Simplified Chinese is in **zh.json**.
No separate English copy or language switch in the Mod is required.

## Translators: no build needed

1. Copy the installed Mod's i18n/default.json to a language filename in the
   same directory, for example fr.json, ja.json, ko.json, or es.json. For a
   custom game language, use its exact LanguageCode.
2. Keep the keys and all placeholders such as {{value}} and {{n}} intact.
   Translate just the values and save in UTF-8 JSON. Missing keys can be
   omitted; the game will use the English fallback for them.
3. Select the corresponding language in Stardew Valley. Restart the game
   for a full check, or try reload_i18n in the SMAPI console for live edits.
   Test menus, item descriptions, long labels and notifications.

## Maintainers

Use Developer/i18n/ in the source copy for changes that should ship. The
packaging script checks and copies locale JSON from there into the Mod's
runtime i18n/ folder in the same ZIP. Do not put zip files, backups, personal
notes or config in i18n/. Run scripts/Check-I18n.ps1 before packaging. The
English baseline and the shipped Chinese translation should cover the same
keys; community translations may be partial.

[SMAPI translation API and locale filenames](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Translation)
