# Mods for Clawd (v0.2.5 Open Labs)

Russian version: [MODS.ru.md](MODS.ru.md)

A mod is a plain folder with one file, `mod.json`. No programming is needed, and a mod cannot break Clawd: if something is wrong, that part is simply skipped.

## The easiest way
1. Open `tools/mod-maker.html` in a browser, draw a mascot and press "Download mod.json".
2. Right-click the Clawd icon at the clock, "Mods folder".
3. Create a folder with any name in it (for example, `MyCactus`) and put `mod.json` there.
4. Restart Clawd. The new mascot appears in the boxes in the panel corner.

If a mod does not work, open `_log.txt` in the mods folder: it says what exactly is wrong.

Mods folder: Windows `%LOCALAPPDATA%\Clawd\mods`, Linux `~/.local/share/Clawd/mods`. Folders whose names start with `_` are not read by Clawd. A ready example is in `_example`.

## What a mod can do now
- **New mascots** (up to 12 per mod)
- **A different color for Clawd**

We will add later: phrases, sounds, your own scenes.

**Full mods with code** (`scripts/` and `code/`, see below) will work in a patch coming December 9. Until then you can send them for review, but Clawd does not run them yet.

## mod.json format
```json
{
  "name": "Mod name",
  "author": "You",
  "mascots": [
    {
      "name": "Cactus",
      "palette": "G=3FA34D D=2B7A35 P=FF6FA3",
      "rows": ["....PPPP....", ".....GG.....", "GG..GKGK..GG"],
      "amp": 90, "speed": 0.5, "hop": 3, "effect": "Wave",
      "month": 12, "day": 20
    }
  ],
  "clawd": { "body": "#4C6EF5", "dark": "#3B5BDB" }
}
```

| Field | Meaning |
|---|---|
| `rows` | the picture: lines of equal length, 3-16 lines, up to 16 characters. `.` is empty, `K` is black, `W` is white, other letters take their color from `palette` |
| `palette` | colors separated by spaces: `L=RRGGBB` (a letter, an equals sign, 6 color characters without a hash) |
| `amp` | how far it walks (10-300) |
| `speed` | speed (0.1-3) |
| `hop`, `hopHz` | height and frequency of hops |
| `tilt`, `bob`, `lift` | swaying, floating, lifting |
| `effect` | `None`, `Claw`, `Spout`, `Bubbles`, `Sparks`, `Cluck`, `Hue`, `Wink`, `Wave`, `Tail`, `Roll`, `Snake`, `Fly`, `Yawn`, `Notes`, `Look`, `Quack` |
| `month`, `day` | when the box opens. Without them it is available at once. February 29 is not allowed |
| `clawd.body` / `dark` | the color of Clawd's body and dark parts (`dark` is optional) |

All fields except `rows` can be omitted: the usual values are used.

## Service fields of a mod
- `"format": 1`: the version of the `mod.json` format. If Clawd is older than the mod, it loads what it can and says so in `_log.txt`.
- `"id"`: a short unique mod name in Latin letters (`my-cactus`). It will be needed for the mod list and updates.
- `"version"`, `"author"`: the mod's version and author.
- Only one mod can recolor Clawd: the first one by folder name wins, the others get a warning in `_log.txt`.
- The mod maker (`tools/mod-maker.html`) already adds these fields itself.

## Three mod folders (levels)
The mods folder now has three subfolders. The more a mod can do, the stricter the check.

| Folder | What is inside | What Clawd does |
|---|---|---|
| `pictures/` | pictures and `mod.json`, no code | loads it (folders placed directly in `mods/` stay working too) |
| `scripts/` | safe scenarios (future) | does **not run** them yet, only writes to `_log.txt` |
| `code/` | full C# mods (future) | **never runs** them in this version. Later only from a signed list of approved mods (by SHA-256) and only with explicit consent |

### How Clawd protects itself from mods
- A mod is data, not a program: only `mod.json` is read (up to 64 KB), names are cut to 40 characters, control characters are removed.
- Links (symlinks) inside mods are not read. At most 50 mods, 12 mascots in each.
- **Crash protection:** when mods load, a file `_loading.lock` is created and removed after 30 seconds of work (or on a normal exit). If Clawd crashed and the file stayed, the next launch has mods **turned off**, and `_log.txt` says so. Remove the suspicious mod and start again.
- Turn off all mods by hand: set `"ModsEnabled": false` in `settings.json`.

### How we accept mods (Zx1 Discord)
1. Pictures: a request in a private message to the moderators. We check the content and format, mark it "approved" and publish: name, author, link, category.
2. Scripts: the same, plus reading the scenario.
3. C#: we accept **source code only**, read it for malice, build it ourselves, run it in a sandbox with decoys, and the approved list gets the hash of exactly our build. Every update of a mod is checked again.

Zx1 does not check mods from third-party sites and is not responsible for them: use only approved ones.

## Where to share mods

Project Discord: https://discord.gg/qPnP3kMSh.

Mods come in three levels (see "Three mod folders"): pictures and `mod.json`, scripts and C# code. Every mod is checked. Clawd 0.2.5 runs only the first level: it does not run scripts and C# yet.

How to send a mod:

1. Stay in the channel for 3 days.
2. Mention a moderator, who will give you the modder role.
3. Message the developers privately or mention them in the developer channels.
4. After the check the mod is posted on the forum, and anyone can download it.

Ideas for mods can be shared freely, without the role.
