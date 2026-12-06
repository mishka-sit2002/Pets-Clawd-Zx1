# Island and the widget switcher

Russian version: [ISLAND.ru.md](ISLAND.ru.md)

The Material 3 style capsule stays at the top center. Hovering shows a short line of the active widget; a tap or a swipe down opens the card of **the active widget only**. A rounded surface, tonal fill, soft border and scrolling are the shared container, and the widget content is built by the module itself.

The widget switcher sits at the screen edge on the right. Tapping the top button expands the list of available widgets; choosing an icon switches the active widget at once and opens the capsule. The choice is saved in `settings.json`. The switcher is shown in `HandleStyle = "island"` mode; the classic line at the edge (`"line"`) stays a separate mode.

## Built-in widgets

- **Music** (`media`): the system media session on Windows or `playerctl` on Linux.
- **Window layouts** (`snap`): layouts for the active window on Windows and supported X11.
- **Limit timers** (`timer`): timers are kept between launches.

Turning them on and off is still in Settings → Handle and island.

## Adding application widgets

`IslandModule` is the common widget contract. A module provides a unique `Id`, a localizable `Title`, a short `Glyph` and `BuildPanel()`. Optionally it can implement `Available`, `Peek`, `Tick()` and `OnOpening()`. For a short message call the protected `Say("...")`.

Example of registration from the application code at startup, before `IslandWindow` is created:

```csharp
IslandModules.Register(new NotesWidget());

sealed class NotesWidget : IslandModule
{
    public override string Id => "notes";
    public override string Title => "Notes";
    public override string Glyph => "▤";
    public override Control BuildPanel()
    {
        return new TextBox { AcceptsReturn = true, MinHeight = 120 };
    }
}
```

`Register` rejects empty and duplicate IDs. A registered module appears in the switcher after it is turned on through `IslandModules.SetOn(id, true)`. Widgets are code integrations of the application; user mods of Clawd stay safe data and do not run arbitrary code.

## Look
The Island is always deep black, like the Dynamic Island, regardless of the app theme: no borders or grey plates, big rounded corners and a soft shadow. On hover it grows slightly, state changes are smooth. Buttons are round, icons are vector (`IslandStyle.cs`). Your own widget can set an `Icon` (24×24 path data); without it the switcher draws the `Glyph`.
