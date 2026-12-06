# Languages

Russian version: [LANGUAGES.ru.md](LANGUAGES.ru.md)

Clawd speaks Russian and English. Choose: Settings → Language (default "System default": a Russian system gets Russian, anything else English).

## How it works
- In the code the Russian text is the key: `Loc.T("Настройки")`, and for substitutions `Loc.F("Шаг {0} из {1}", a, b)`.
- English texts live in `src/Clawd/LocEn.cs` (`["russian key"] = "English text"`). No translation: Russian is shown.
- Translated: the interface, the Island, updates, mods, reports, scenes and the pet's lines.

## How to add a language
1. Copy `LocEn.cs` to `LocXx.cs` (`Xx` = language code) and translate the values on the right.
2. In `Loc.cs` add the language to `Lang` and to the language picker in `SettingsWindow.cs`.
3. Check that `{0}`, `\n` and spaces at the ends of the string match the key.

## Repository texts
All repository texts (README and documentation) come in two copies: `*.ru.md` (Russian) and `*.en.md` (English). When you change one file, change the other.
