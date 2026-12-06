using Avalonia;
using Avalonia.Media;

namespace Clawd;

/// <summary>
/// Coming home / leaving in the New Year season: entrance door at the bottom of the stairwell, the whole climb up the stairs,
/// the coat rack in the flat where he takes off / puts on his hat and scarf. For the first 10 times it goes badly and he asks
/// the user for help (Loc.T("папа, помоги раздеться!")): a click in the room helps him and he says thanks.
/// </summary>
sealed partial class GameRoom
{
    const double CoatX = 22;
    bool hatOn = true, scarfOn = true, wantsHelp, helped, showing;
    double entryDoor;

    /// <summary>True while the arrival / departure is playing: the viewer window opens by itself so you can see it.</summary>
    public bool Showing => showing;
    public bool WantsHelp => wantsHelp;
    public void Help() { if (wantsHelp) helped = true; }

    /// <summary>Entrance of the building: the street door at the very bottom of the stairwell (+ a small lobby in the Window flat).</summary>
    void DrawEntrance(DrawingContext c, byte a)
    {
        if (Kind == HouseKind.Window)
        {
            R(c, B(34, 38, 56, a), 0, H, 96, ServerBottom - H);
            R(c, B(70, 50, 36, a), 0, ServerFloor, 96, ServerBottom - ServerFloor);
        }
        Sprites.DoorBack(c, -54, ServerFloor);
        Sprites.DoorFront(c, -54, ServerFloor, entryDoor, 0);
        R(c, B(90, 200, 120), -66, ServerFloor - 58, 24, 9);
        Overlays.Add(new Ov(-54, ServerFloor - 58, Loc.T("ВХОД"), false));
    }

    /// <summary>Takes the hat and scarf off (off = true) or puts them on. The first 10 times he cannot do it alone.</summary>
    void Clothes(bool off)
    {
        bool hard = NY.NextDress() < 10 && Settings.D.AskForHelp;
        Add(0.1, null, () => dir = -1, null);   // faces the coat rack
        if (!hard)
        {
            Add(1.2, p => { eyes = Eyes.Happy; hop = Math.Abs(Math.Sin(p * 10)) * 3; },
                () => { say = off ? Loc.T("Раздеваюсь!") : Loc.T("Одеваюсь!"); hatOn = scarfOn = !off; }, () => say = null);
            return;
        }
        Add(1.6, p => { eyes = Eyes.Sad; squash = 1 + 0.05 * Math.Sin(p * 45); wave = anim; },
            () => say = off ? Loc.T("Не снимается...") : Loc.T("Не надевается..."), () => say = null);
        Add(13, p =>
        {
            eyes = Eyes.Sad; squash = 1 + 0.04 * Math.Sin(anim * 18); wave = anim;
            if (helped && cur != null) curT = cur.Dur;   // you helped: this step ends right now
        },
        () => { helped = false; wantsHelp = true; say = off ? NY.W(Loc.T("Помогите раздеться!"), Loc.T("{W}, помоги раздеться!")) : NY.W(Loc.T("Помогите одеться!"), Loc.T("{W}, помоги одеться!")); },
        () => wantsHelp = false);
        Add(1.8, p => { eyes = Eyes.Happy; hop = Math.Abs(Math.Sin(p * 12)) * 3; wave = anim; },
            () => { hatOn = scarfOn = !off; say = helped ? NY.W(Loc.T("Спасибо!"), Loc.T("Спасибо, {w}!")) : Loc.T("Сам справился!"); },
            () => { say = null; helped = false; });
    }

    /// <summary>Street door -> stairs up -> flat door -> coat rack (undress) -> his chair.</summary>
    void ArriveNy()
    {
        ax = -54; ay = ServerFloor - Floor; sit = 0; seated = false; size = 0; planX = ax;
        popcorn = 1; sodaOnTable = false; hatOn = scarfOn = true; showing = true; helped = false;
        saladT = 25 + rnd.NextDouble() * 20; upT = 60 + rnd.NextDouble() * 60;
        Add(0.5, p => entryDoor = Ease(p));
        Add(0.7, p => { size = Math.Max(0.05, Ease(p)); eyes = Eyes.Wide; }, null, () => size = 1);
        Add(0.5, p => entryDoor = 1 - Ease(p));
        Walk(-12);
        Stairs(false);
        Add(0.6, p => stairDoor = Ease(p));
        Walk(50);
        Add(0.6, p => stairDoor = 1 - Ease(p));
        Clothes(true);
        Add(0.8, p => eyes = Eyes.Happy, () => say = Loc.T("Я дома!"), () => say = null);
        Walk(ChairX);
        Sit(() => { Mode = GameModeState.WatchingPopcorn; eatT = 4; sodaT = 70 + rnd.NextDouble() * 60; showing = false; Activity.Add(Loc.T("Пришёл домой")); });
    }

    /// <summary>Coat rack (dresses up) -> waves -> flat door -> stairs down -> street door.</summary>
    void LeaveNy(bool wasSeated)
    {
        showing = true; helped = false; planX = ax;
        if (wasSeated) Stand(); else { sit = 0; seated = false; }
        if (!hatOn || !scarfOn) { Walk(50); Clothes(false); }
        Add(1.6, p => { wave = anim; eyes = Eyes.Happy; }, () => say = Loc.T("Пока!"), () => say = null);
        Walk(8);
        Add(0.6, p => stairDoor = Ease(p));
        Walk(-12);
        Stairs(true);
        Add(0.6, p => stairDoor = 1 - Ease(p));
        Walk(-54);
        Add(0.5, p => entryDoor = Ease(p));
        Add(0.7, p => size = Math.Max(0.05, 1 - Ease(p)), null, () => size = 0);
        Add(0.5, p => entryDoor = 1 - Ease(p), null, () => { showing = false; LeaveDone = true; });
    }
}
