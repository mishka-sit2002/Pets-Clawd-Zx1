# Shooting mode (for trailers and videos)

Russian version: [SHOOTING.ru.md](SHOOTING.ru.md)

A tool for developers and modders: film trailers and videos about your own mods. Turn it on from the menu at the clock: right-click Clawd, "Shooting mode" ("Режим съёмки").
While filming, the real Clawd hides, and a transparent full-screen layer with his double appears. The layer does not block clicks, so you can open the Start menu and work as usual.

## Menu items
- **Draw a path.** The screen darkens slightly. Hold the left mouse button and draw a line: Clawd runs along it. Esc cancels. The line is saved to `last-path.json` (a ready scenario step you can paste into a trailer).
- **Play the trailer.** Plays the scenario `trailer-0.3.0.json`.
- **Stop filming.** Interrupts everything and brings the real Clawd back. (Filming also ends by itself.)
- **Filming folder.** Holds the scenario, the letter and the log `_log.txt` (if a step did not work, the reason is written there).

## Trailer 0.3.0 (the default scenario)
Clawd in a New Year outfit runs along the taskbar, jumps to its other edge, waits until you open the Start menu (up to 12 seconds, then goes on without it), and jumps on top of the Start menu. A tree and presents grow next to him, he waves, says "Happy New Year, friend!", offers a letter from the Technologies Zx1 team and opens it.

The letter is a plain file `letter.txt`: change the text as you like, the window will use the new one.

How to film: start screen recording, press "Play the trailer", and when Clawd reaches the middle, open the Start menu (the button or the Win key).

## Scenario steps
A scenario is JSON: `"size"` (Clawd's size, default 2) and a list `"steps"`. Lines with `//` can stay as notes.

| Step | What it does |
|---|---|
| `spawn` | puts Clawd at point `x`, `y` |
| `walk` | walks to a point, `speed` in pixels per second |
| `jump` | jumps in an arc to a point, `height` (arc height), `seconds` |
| `path` | runs along the list of points `points`, like in `last-path.json` |
| `waitStart` | waits until the Start menu opens (`timeout`, `settle`) |
| `outfit` | `hat`, `scarf`: a hat and a scarf |
| `pose` | `eyes` (Open, Happy, Wink, Love, Sad, Wide…), `wave` (waves a claw) |
| `prop` | places an item: `kind` is `tree` or `gifts` |
| `clearProps` | removes the items |
| `say` | a speech bubble, `text` and `seconds` |
| `letter` | opens the letter window |
| `wait` | a pause, `seconds` |

Coordinates: a number from 0 to 1 is a fraction of the screen (`"x": 0.5` is the middle). `"y": "ground"` means the top of the taskbar, `"x": "start"` and `"y": "start-top"` mean the center and the top edge of the Start menu. Pixel offset: `dx`, `dy`.

## Limitations
- The Start menu is only searched for on Windows. On Linux (and if it did not open) Clawd jumps to where it usually is.
- The layer works on the main monitor.
- First version, it needs an eye: Clawd's size, the tree and the speeds are easiest to tune with trial runs.
