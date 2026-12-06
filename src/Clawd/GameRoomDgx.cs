using Avalonia;
using Avalonia.Media;

namespace Clawd;

/// <summary>
/// His food now: a small NVIDIA DGX Spark stands on a desk next to the fridge and pours tokens into his bowl;
/// he eats them with a spoon like breakfast cereal. (Replaces the old "humans build a data center" feeding.)
/// </summary>
sealed partial class GameRoom
{
    const double DeskR = 34, DeskTop = 206, EatStand = 62, BowlX = 27;
    double tokens, spoonT;      // how full the bowl is, spoon on its way to his mouth
    bool pouring;
    static readonly IBrush TokCyan = B(90, 200, 230), TokAmber = B(255, 170, 60);

    void DrawDgx(DrawingContext c)
    {
        // desk
        R(c, Wood, 0, DeskTop, DeskR, Floor - DeskTop);
        R(c, WoodDark, -1, DeskTop, DeskR + 2, 3);
        R(c, WoodDark, 3, DeskTop + 8, DeskR - 6, 1);

        // NVIDIA DGX Spark: a small champagne-gold metal box with a perforated front and the green NVIDIA mark
        const double sx = 3, sy = DeskTop - 14;
        R(c, B(206, 186, 140), sx, sy, 18, 14);
        R(c, B(232, 214, 168), sx, sy, 18, 2);
        R(c, B(160, 140, 100), sx, sy + 12, 18, 2);
        for (int ry = 0; ry < 3; ry++)
            for (int cx = 0; cx < 5; cx++)
                R(c, B(120, 104, 70), sx + 3.5 + cx * 2.6, sy + 5 + ry * 2.4, 1.2, 1.2);
        bool led = !pouring || ((int)(anim * 8) % 2 == 0);
        R(c, led ? B(118, 185, 0) : B(60, 90, 0), sx + 1.5, sy + 2.5, 4, 1.6);

        // his bowl
        double bx = BowlX - 6;
        double h = 6 * Math.Clamp(tokens, 0, 1);
        if (h > 0.4)
        {
            R(c, B(240, 196, 110), bx + 1, DeskTop - 7 - h, 10, h);
            for (int i = 0; i < 6; i++)
                R(c, i % 3 == 0 ? TokCyan : i % 3 == 1 ? TokAmber : Px.White, bx + 1.5 + (i * 3.7) % 8, DeskTop - 7 - h + 0.5 + (i * 2) % Math.Max(1, (int)h - 1), 2, 1.6);
        }
        R(c, B(235, 235, 245), bx, DeskTop - 7, 12, 7);
        R(c, B(190, 190, 210), bx, DeskTop - 2, 12, 2);

        if (pouring)   // tokens pour from the Spark into the bowl
            for (int i = 0; i < 7; i++)
            {
                double ph = (anim * 2.6 + i / 7.0) % 1;
                double x = Lerp(sx + 19, BowlX, ph), y = Lerp(sy + 8, DeskTop - 9, ph * ph);
                R(c, i % 3 == 0 ? TokCyan : i % 3 == 1 ? TokAmber : Px.White, x, y, 2, 1.6);
            }
        if (spoonT > 0 && spoonT < 1)   // a spoonful flies to his mouth (he faces left)
        {
            double fx = Lerp(BowlX, ax - 10, spoonT), fy = Lerp(DeskTop - 12, FeetY - 14, spoonT) - Math.Sin(spoonT * Math.PI) * 10;
            R(c, B(210, 214, 224), fx, fy, 2, 6);
            R(c, B(240, 196, 110), fx - 1, fy - 2, 4, 3);
        }
    }

    /// <summary>Hungry: the Spark pours tokens into the bowl, he eats them like cereal. GameMode.Fed tells the tray pet he is full.</summary>
    void BeginEat()
    {
        Mode = GameModeState.RefillingPopcorn; planX = ax; showing = true;
        Add(1.1, p => eyes = Eyes.Sad, () => say = NY.W(Loc.T("Хочу токены!"), Loc.T("{W}, я хочу токены!")), () => say = null);
        Stand();
        Walk(EatStand);
        Add(0.3, null, () => dir = -1, null);   // faces the desk
        Add(3.2, p => { pouring = true; tokens = Ease(p); eyes = Eyes.Wide; }, () => say = Loc.T("Спарк, наливай!"), () => { pouring = false; tokens = 1; say = null; });
        Add(6.0, p =>
        {
            double b = (p * 6) % 1;
            spoonT = Seg(b, 0.1, 0.6); tokens = 1 - p;
            if (b > 0.6) { eyes = Eyes.Happy; squash = 1 + 0.05 * Math.Sin((b - 0.6) * 40); }
        }, null, () => { spoonT = 0; tokens = 0; });
        Add(1.3, p => eyes = Eyes.Happy, () => say = Loc.T("Вкусно! Спасибо, Спарк!"), () => { say = null; GameMode.Fed = true; GameMode.Hungry = false; Activity.Add(Loc.T("Поел токены из DGX Spark")); });
        Walk(ChairX);
        Sit(() => { Mode = GameModeState.WatchingPopcorn; eatT = 4; showing = false; });
    }

    /// <summary>The hooks for his hat and scarf: a rail on the wall above the Spark's desk.</summary>
    void DrawCoatRack(DrawingContext c)
    {
        R(c, WoodDark, 3, Floor - 78, 30, 3);
        R(c, WoodDark, 8, Floor - 75, 2, 5); R(c, WoodDark, 26, Floor - 75, 2, 5);
        if (!scarfOn)   // scarf on the left hook
            for (int i = 0; i < 6; i++) R(c, i % 2 == 0 ? Red : Px.White, 6, Floor - 70 + i * 3, 6, 3);
        if (!hatOn)     // hat on the right hook
        {
            R(c, Red, 24, Floor - 70, 8, 8); R(c, Px.White, 23, Floor - 63, 10, 3); R(c, Px.White, 22, Floor - 72, 4, 4);
        }
        if (wantsHelp) Overlays.Add(new Ov(ax, FeetY + 14, Loc.T("нажми на него!"), false));
    }
}
