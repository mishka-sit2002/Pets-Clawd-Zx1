using Avalonia;
using Avalonia.Media;

namespace Clawd;

/// <summary>
/// New Year layer of Clawd's flat: a second floor ABOVE the flat (tree, presents, panoramic window with parallax, festive bed,
/// armchair, garland), a salad table in the flat (finite salads, he has to cook them), garland, and the trip up the stairwell.
/// The upper floor lives at negative local y (-UpperH..0); Draw() shifts everything down by TopH.
/// </summary>
sealed partial class GameRoom
{
    public const double UpperH = 256, UF = Floor - UpperH;   // UF = y of the upper floor
    bool ny;
    public double TopH => ny ? UpperH : 0;
    double BaseH => (Kind == HouseKind.Cinema || ny) ? ServerBottom : H;

    // ---- salads: finite, he cooks a new bowl when it is empty ----
    static readonly (string Name, IBrush Base, IBrush Dot1, IBrush Dot2)[] Salads =
    {
        (Loc.T("оливье"), B(245, 236, 205), B(90, 200, 100), B(240, 140, 50)),
        (Loc.T("селёдку под шубой"), B(150, 40, 90), B(250, 250, 250), B(230, 200, 60)),
        (Loc.T("мимозу"), B(250, 220, 90), B(250, 250, 250), B(120, 200, 110)),
        (Loc.T("винегрет"), B(170, 40, 60), B(240, 200, 60), B(90, 180, 90)),
    };
    const double SaladL = 156, SaladR = 200, SaladTop = 206, SaladStand = 132, SaladBowlX = 172;
    double salad = 1, saladT = 25, upT = 45, chopT, mixT, forkT;
    int saladKind;
    bool chopping, mixing;

    static double Hs(int i, int m) { double v = Math.Sin(i * 127.1 + m * 311.7) * 43758.5453; return v - Math.Floor(v); }

    static void Quad(DrawingContext c, IBrush b, double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3)
    {
        var g = new StreamGeometry();
        using (var cx = g.Open())
        {
            cx.BeginFigure(new Point(x0, y0), true);
            cx.LineTo(new Point(x1, y1)); cx.LineTo(new Point(x2, y2)); cx.LineTo(new Point(x3, y3));
            cx.EndFigure(true);
        }
        c.DrawGeometry(b, null, g);
    }

    // =====================================================================================
    //  Drawing
    // =====================================================================================

    static readonly Pen GarlandWire = new(B(30, 90, 50), 1.2);
    static readonly IBrush[] GarlandCols = { B(235, 70, 70), B(255, 215, 90), B(90, 210, 120), B(90, 160, 255) };

    void Garland(DrawingContext c, double x0, double x1, double y, double sag, int seed)
    {
        int idx = seed;
        for (double hx = x0; hx < x1 - 1; hx += 110)
        {
            double hx2 = Math.Min(hx + 110, x1);
            Point prev = new(hx, y);
            for (int s = 1; s <= 12; s++)
            {
                double u = s / 12.0, px = Lerp(hx, hx2, u), py = y + sag * Math.Sin(Math.PI * u);
                var cur = new Point(px, py);
                c.DrawLine(GarlandWire, prev, cur); prev = cur;
                if (s % 2 == 0 && s < 12)
                {
                    double br = 0.55 + 0.45 * Math.Sin(anim * 3 + idx * 1.3);
                    var col = GarlandCols[idx % GarlandCols.Length];
                    using (c.PushOpacity(0.22 * br)) c.DrawEllipse(col, null, new Point(px, py + 3.5), 5, 5);
                    using (c.PushOpacity(0.45 + 0.55 * br)) c.DrawEllipse(col, null, new Point(px, py + 3.5), 2.2, 2.8);
                    idx++;
                }
            }
        }
    }

    /// <summary>Everything New Year in the flat itself: garland, the salad table, props of cooking and eating.</summary>
    void DrawNyLower(DrawingContext c)
    {
        Garland(c, 70, W, 17, 7, 0);

        var (_, baseB, dot1, dot2) = Salads[saladKind];
        R(c, Wood, SaladL, SaladTop, SaladR - SaladL, Floor - SaladTop);
        R(c, WoodDark, SaladL - 1, SaladTop, SaladR - SaladL + 2, 3);
        R(c, Red, SaladL + 2, SaladTop + 3, SaladR - SaladL - 4, 10);                    // tablecloth
        for (int i = 0; i < 5; i++) R(c, Px.White, SaladL + 6 + i * 8, SaladTop + 6, 3, 3);

        double bx = SaladBowlX - 12;
        double h = 9 * Math.Clamp(salad, 0, 1);
        if (h > 0.5)
        {
            R(c, baseB, bx + 2, SaladTop - 8 - h, 20, h);
            for (int i = 0; i < 6; i++)
                R(c, i % 2 == 0 ? dot1 : dot2, bx + 4 + (i * 7) % 16, SaladTop - 8 - h + 1 + (i * 3) % Math.Max(1, (int)(h - 2)), 2, 2);
        }
        R(c, B(240, 240, 250), bx, SaladTop - 8, 24, 8);                                // bowl
        R(c, B(190, 190, 210), bx, SaladTop - 2, 24, 2);
        for (int i = 0; i < 3; i++) R(c, B(255, 140, 20), SaladR - 14 + (i % 2) * 5, SaladTop - 5 - (i / 2) * 5, 5, 5);   // tangerines
        R(c, B(200, 160, 110), 183, SaladTop - 2, 14, 2);                               // cutting board
        if (chopping)
        {
            double k = Math.Abs(Math.Sin(chopT * 12));
            R(c, B(210, 214, 224), 188 + Math.Sin(chopT * 6) * 2, SaladTop - 4 - 8 * k, 2, 8);
            R(c, WoodDark, 188 + Math.Sin(chopT * 6) * 2, SaladTop - 12 - 8 * k, 2, 4);
            for (int i = 0; i < 4; i++) R(c, i % 2 == 0 ? dot1 : dot2, 184 + i * 3, SaladTop - 4, 2, 2);
        }
        if (mixing)
        {
            double a = mixT * 7;
            R(c, B(210, 214, 224), bx + 12 + Math.Cos(a) * 6, SaladTop - 20 + Math.Sin(a) * 2, 2, 12);
        }
        if (forkT > 0 && forkT < 1)   // a forkful flies to his mouth
        {
            double fx = Lerp(SaladBowlX, ax + 8, forkT), fy = Lerp(SaladTop - 12, FeetY - 14, forkT) - Math.Sin(forkT * Math.PI) * 10;
            R(c, B(210, 214, 224), fx, fy, 2, 6);
            R(c, baseB, fx - 1, fy - 2, 4, 3);
        }
    }

    void DrawTree(DrawingContext c, double tx)
    {
        var dark = B(22, 100, 56); var mid = B(34, 140, 74); var light = B(70, 180, 100);
        R(c, B(100, 66, 40), tx - 5, UF - 14, 10, 14);
        for (int k = 0; k < 5; k++)
        {
            double w = 84 - k * 15, yb = UF - 12 - k * 28;
            for (int j = 0; j < 8; j++)
            {
                double rw = w * (1 - 0.85 * j / 8.0), ry = yb - (j + 1) * 4;
                R(c, j % 3 == 0 ? mid : dark, tx - rw / 2, ry, rw, 4.2);
                R(c, light, tx - rw / 2, ry, 3, 4.2);
            }
        }
        Color[] cols = { Color.FromRgb(230, 60, 60), Color.FromRgb(255, 200, 70), Color.FromRgb(90, 150, 255) };
        double[] offs = { -0.3, 0.02, 0.3 };
        for (int k = 0; k < 5; k++)
        {
            double w = 84 - k * 15, yb = UF - 12 - k * 28;
            for (int j = 0; j < 3; j++)
            {
                double y = yb - 7 - j * 7, rw = w * (1 - 0.85 * (yb - y) / 32.0), px = tx + offs[(j + k) % 3] * rw;
                var col = cols[(j + k) % 3];
                if (j % 2 == 0) c.DrawEllipse(new SolidColorBrush(col), null, new Point(px, y), 2.6, 2.6);          // ornament
                else
                {
                    double br = 0.4 + 0.6 * Math.Max(0, Math.Sin(anim * 3 + k * 2 + j));                              // blinking light
                    c.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 235, 150), 0.25 * br), null, new Point(px, y), 5, 5);
                    c.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 235, 150), 0.4 + 0.6 * br), null, new Point(px, y), 1.8, 1.8);
                }
            }
        }
        double sy = UF - 12 - 4 * 28 - 32 - 4, tw = 0.7 + 0.3 * Math.Sin(anim * 4);
        var gold = new SolidColorBrush(Color.FromRgb(255, 214, 90), tw);
        R(c, gold, tx - 2, sy - 7, 4, 14); R(c, gold, tx - 7, sy - 2, 14, 4); R(c, gold, tx - 4, sy - 4, 8, 8);
    }

    void Gift(DrawingContext c, double x, double w, double h, IBrush body, IBrush ribbon)
    {
        R(c, body, x, UF - h, w, h);
        R(c, ribbon, x + w / 2 - 1.5, UF - h, 3, h);
        R(c, ribbon, x, UF - h / 2 - 1.5, w, 3);
        R(c, ribbon, x + w / 2 - 5, UF - h - 4, 4, 4); R(c, ribbon, x + w / 2 + 1, UF - h - 4, 4, 4);
    }

    void DrawPanorama(DrawingContext c)
    {
        const double ox0 = 112, ox1 = 300, oy0 = -240, oy1 = UF - 2, k = 0.84;
        double cxw = (ox0 + ox1) / 2, cyw = (oy0 + oy1) / 2;
        double ix0 = cxw + (ox0 - cxw) * k, ix1 = cxw + (ox1 - cxw) * k, iy0 = cyw + (oy0 - cyw) * k, iy1 = cyw + (oy1 - cyw) * k;
        double iw = ix1 - ix0, ih = iy1 - iy0;

        // the niche in the wall: four trapezoids give the 3D illusion
        Quad(c, B(26, 30, 50), ox0, oy0, ox1, oy0, ix1, iy0, ix0, iy0);
        Quad(c, B(96, 74, 58), ox0, oy1, ox1, oy1, ix1, iy1, ix0, iy1);
        Quad(c, B(44, 48, 74), ox0, oy0, ix0, iy0, ix0, iy1, ox0, oy1);
        Quad(c, B(56, 60, 90), ox1, oy0, ix1, iy0, ix1, iy1, ox1, oy1);

        double par = Math.Clamp((ax - 220) / 220.0, -1, 1), sFar = -par * 3, sMid = -par * 7;
        using (c.PushClip(new Rect(ix0, iy0, iw, ih)))
        {
            for (int i = 0; i < 8; i++)   // night sky
            {
                double f = i / 7.0;
                R(c, B((byte)Lerp(8, 70, f * f), (byte)Lerp(12, 66, f * f), (byte)Lerp(38, 128, f)), ix0, iy0 + i * ih / 8, iw, ih / 8 + 1);
            }
            for (int i = 0; i < 28; i++)
            {
                byte a = (byte)(120 + 110 * Math.Sin(anim * 2 + i));
                R(c, B(255, 255, 255, a), ix0 + Hs(i, 1) * iw + sFar * 0.5, iy0 + Hs(i, 2) * ih * 0.55, 1.5, 1.5);
            }
            c.DrawEllipse(B(240, 236, 200), null, new Point(ix1 - 38 + sFar, iy0 + 36), 9, 9);                          // moon
            c.DrawEllipse(B(14, 20, 52), null, new Point(ix1 - 35 + sFar, iy0 + 34), 8, 8);
            for (double xx = ix0 - 20; xx < ix1 + 20; xx += 6)   // far hills
            {
                double hg = 24 + 14 * Math.Sin(xx * 0.045) + 8 * Math.Sin(xx * 0.11 + 1);
                R(c, B(24, 30, 66), xx + sFar, iy1 - hg - 6, 6.5, hg + 6);
            }
            double bxx = ix0 - 24;
            for (int i = 0; i < 14; i++)   // town with lit windows
            {
                double bw = 12 + Hs(i, 3) * 14, bh = 26 + Hs(i, 4) * 46;
                double bx0 = bxx + sMid;
                R(c, B(14, 18, 42), bx0, iy1 - bh - 8, bw, bh + 8);
                for (int r = 0; r < (int)(bh / 7); r++)
                    for (int cc = 0; cc < (int)(bw / 6); cc++)
                        if (Hs(i * 31 + r * 7 + cc, 5) > 0.55) R(c, B(255, 210, 110, 220), bx0 + 2 + cc * 6, iy1 - bh - 4 + r * 7, 3, 3);
                bxx += bw + 2;
            }
            R(c, B(205, 214, 236), ix0, iy1 - 8, iw, 8);                                                                // snowy roof
            for (double xx = ix0; xx < ix1; xx += 10) R(c, B(205, 214, 236), xx, iy1 - 8 - 3 * Hs((int)xx, 6), 8, 3);
            for (int i = 0; i < 50; i++)   // snowfall
            {
                double sx = ix0 + (Hs(i, 7) * iw + Math.Sin(anim + i) * 4 + iw) % iw;
                double sy = iy0 + (Hs(i, 8) * ih + anim * (16 + (i % 4) * 8)) % ih;
                R(c, B(255, 255, 255, 215), sx, sy, i % 3 == 0 ? 2 : 1.4, i % 3 == 0 ? 2 : 1.4);
            }
            Px.Line(c, B(255, 255, 255, 26), ix0 + 14, iy1 - 24, ix0 + 70, iy0 + 40, 7);                              // glass glare
        }
        // frame and mullions
        var fr = B(30, 34, 50);
        R(c, fr, ix0 - 1, iy0 - 1, iw + 2, 2); R(c, fr, ix0 - 1, iy1 - 1, iw + 2, 2);
        R(c, fr, ix0 - 1, iy0, 2, ih); R(c, fr, ix1 - 1, iy0, 2, ih);
        for (int t = 1; t <= 2; t++) R(c, fr, ix0 + iw * t / 3 - 1.5, iy0, 3, ih);
        R(c, fr, ix0, iy0 + ih * 0.4, iw, 3);
        foreach (var (px, py, qx, qy) in new[] { (ox0, oy0, ix0, iy0), (ox1, oy0, ix1, iy0), (ox0, oy1, ix0, iy1), (ox1, oy1, ix1, iy1) })
            Px.Line(c, B(20, 22, 36), px, py, qx, qy, 1.5);
        R(c, Wood, ox0 - 6, oy1, ox1 - ox0 + 12, 6);                                                                  // sill with snow
        R(c, B(235, 240, 250), ox0 - 4, oy1 - 2, ox1 - ox0 + 8, 3);
        R(c, B(176, 66, 88), ox0 - 14, oy0 + 4, 14, oy1 - oy0 - 2);                                                   // curtains
        R(c, B(176, 66, 88), ox1, oy0 + 4, 14, oy1 - oy0 - 2);
    }

    void DrawUpper(DrawingContext c, byte a)
    {
        double top = -UpperH;
        // stairwell continues upwards: two more flights (the first two are drawn by DrawStairwell)
        R(c, B(52, 56, 74), -Ox, top, Ox, UpperH);
        R(c, B(38, 42, 58), -Ox, top, Ox, 12);
        var step = B(96, 104, 128); var riser = B(70, 76, 98); var rail = B(130, 136, 160);
        void Flight(double x0, double y0, double x1, double y1)
        {
            for (int i = 0; i <= 16; i++)
            {
                double f = i / 16.0, sx = Lerp(x0, x1, f), sy = Lerp(y0, y1, f);
                R(c, step, sx - 4, sy, 8, 3); R(c, riser, sx - 4, sy + 3, 8, 2);
            }
            Px.Line(c, rail, x0, y0 - 14, x1, y1 - 14, 1.5);
        }
        R(c, riser, -Ox, 52, Ox, 4);
        R(c, riser, -Ox, UF, Ox, 4);
        Flight(-12, 128, -52, 52); Flight(-52, 52, -12, UF);
        Sprites.DoorBack(c, -10, UF); Sprites.DoorFront(c, -10, UF, 1, 0);
        R(c, Px.Orange, -22, UF - 58, 24, 9); Overlays.Add(new Ov(-10, UF - 58, Loc.T("кв.1"), false));

        // the upper flat
        R(c, B(40, 44, 70, a), 0, top, W, UpperH);
        var stripe = B(46, 52, 76, a);
        for (double sx = 12; sx < W; sx += 24)
            if (sx + 9 < 100 || sx > 316) R(c, stripe, sx, top + 14, 9, UF - top - 20);
        R(c, B(78, 56, 40), 0, top, W, 12);
        R(c, B(52, 38, 28), 0, top + 12, W, 2);
        R(c, B(52, 38, 28), 0, -6, W, 6);

        DrawPanorama(c);
        DrawTree(c, 62);
        Gift(c, 8, 16, 12, Red, Px.Gold);
        Gift(c, 106, 22, 16, B(70, 110, 220), Px.White);
        Gift(c, 132, 14, 10, B(60, 170, 90), Red);
        Gift(c, 36, 20, 13, B(150, 80, 200), Px.White);
        Gift(c, 66, 16, 20, Px.White, Red);

        // armchair by the window
        R(c, ChairBack, 306 - 120 + 8, UF - 46, 36, 26);
        R(c, ChairArm, 306 - 120 + 2, UF - 28, 8, 28); R(c, ChairArm, 306 - 120 + 42, UF - 28, 8, 28);
        R(c, ChairSeat, 306 - 120 + 10, UF - 22, 32, 22); R(c, ChairTop, 306 - 120 + 10, UF - 22, 32, 4);

        // festive bed
        const double bedX = 362;
        Sprites.Bed(c, bedX, UF);
        for (int i = 0; i < 5; i++) R(c, i % 2 == 0 ? Red : Px.White, bedX - 28 + i * 14, UF - Sprites.BedTop - 9, 14, 9);
        Sprites.Nightstand(c, bedX + 62, UF, true);
        for (int i = 0; i < 4; i++) R(c, Px.Gold, bedX - 30 + i * 20, top + 20 + (i % 2) * 6, 5, 5);                   // paper stars over the bed

        // floor, rug, garlands
        R(c, B(70, 50, 36, (byte)Math.Min(255, a + 40)), 0, UF - 6, W, 6);
        R(c, B(112, 76, 48, (byte)Math.Min(255, a + 40)), 0, UF, W, H - Floor);
        for (double fx = 36; fx < W; fx += 52) R(c, B(80, 54, 34), fx, UF, 2, H - Floor);
        R(c, B(150, 40, 50), 12, UF + 5, 150, 8);
        for (int i = 0; i < 12; i++) R(c, Px.White, 20 + i * 12, UF + 8, 4, 2);
        Garland(c, 0, W, top + 18, 9, 3);
        Garland(c, 100, 320, top + 36, 14, 7);
    }

    // =====================================================================================
    //  Events
    // =====================================================================================

    // x and climb of the four flights in the stairwell (the first two are the existing ones)
    static readonly double[] UpX = { -12, -52, -12, -52, -12 };
    static readonly double[] UpD = { 52, 52, 76, 76 };

    static void UpPath(double u, out double x, out double a)
    {
        double target = Math.Clamp(u, 0, 1) * UpperH, done = 0;
        for (int i = 0; i < UpD.Length; i++)
        {
            if (target <= done + UpD[i] || i == UpD.Length - 1)
            {
                double f = Math.Clamp((target - done) / UpD[i], 0, 1);
                x = Lerp(UpX[i], UpX[i + 1], f); a = -(done + UpD[i] * f);
                return;
            }
            done += UpD[i];
        }
        x = -12; a = -UpperH;
    }

    void Climb(bool up) =>
        Add(5.0, p => { UpPath(up ? p : 1 - p, out double sx, out double sa); ax = sx; ay = sa; },
            () => { walking = true; dir = up ? -1 : 1; },
            () => { walking = false; dir = 1; ax = -12; ay = up ? -UpperH : 0; });

    /// <summary>He goes up the stairwell to look at the tree and the snow, then comes back.</summary>
    void BeginUpstairs()
    {
        Mode = GameModeState.RefillingPopcorn; planX = ax;
        Add(1.0, p => eyes = Eyes.Happy, () => say = Loc.T("Пойду посмотрю на ёлку!"), () => say = null);
        Stand();
        Walk(8);
        Add(0.6, p => stairDoor = Ease(p));
        Walk(-12);
        Climb(true);
        Walk(150);
        Add(2.6, p => { eyes = p < 0.5 ? Eyes.Wide : Eyes.Happy; hop = Math.Abs(Math.Sin(p * 9)) * 3; }, () => { say = Loc.T("Какая красивая ёлка!"); dir = -1; }, () => { say = null; dir = 1; });
        Walk(250);
        Add(3.2, p => { gaze = 0.7; eyes = Eyes.Happy; }, () => say = Loc.T("Снег пошёл..."), () => say = null);
        Walk(-12);
        Climb(false);
        Walk(8);
        Add(0.6, p => stairDoor = 1 - Ease(p));
        Walk(ChairX);
        Sit(() => { Mode = GameModeState.WatchingPopcorn; eatT = 4; });
    }

    /// <summary>The bowl is empty: fridge, chopping, mixing, a fresh salad.</summary>
    void BeginCook()
    {
        Mode = GameModeState.RefillingPopcorn; planX = ax;
        saladKind = (saladKind + 1) % Salads.Length;
        Add(1.2, p => eyes = Eyes.Sad, () => say = Loc.T("Салат закончился!"), () => say = null);
        Stand();
        Walk(FridgeStand);
        Add(0.8, p => fridgeOpen = Ease(p));
        Add(1.0, p => eyes = Eyes.Happy, () => say = Loc.T("Так, продукты..."), () => say = null);
        Add(0.7, p => fridgeOpen = 1 - Ease(p), null, () => fridgeOpen = 0);
        Walk(SaladStand);
        Add(3.4, p => { chopping = true; chopT = p * 3.4; squash = 1 + 0.02 * Math.Sin(p * 60); }, () => say = Loc.T("Режу, режу..."), () => { chopping = false; say = null; });
        Add(3.0, p => { mixing = true; mixT = p * 3; salad = Ease(p); eyes = p > 0.7 ? Eyes.Happy : Eyes.Open; },
            () => say = Loc.T("Готовлю ") + Salads[saladKind].Name + "!", () => { mixing = false; salad = 1; say = null; });
        Add(1.2, p => eyes = Eyes.Happy, () => say = Loc.T("Готово! С Новым годом!"), () => say = null);
        Walk(ChairX);
        Sit(() => { Mode = GameModeState.WatchingPopcorn; eatT = 4; saladT = 45 + rnd.NextDouble() * 45; });
    }

    void BeginSalad()
    {
        Mode = GameModeState.RefillingPopcorn; planX = ax;
        saladT = 45 + rnd.NextDouble() * 45;
        Add(0.9, p => eyes = Eyes.Wide, () => say = Loc.T("Хочу салатика!"), () => say = null);
        Stand();
        Walk(SaladStand);
        Add(2.8, p =>
        {
            forkT = Seg((p * 2) % 1, 0.1, 0.6);
            if ((p * 2) % 1 > 0.6) { eyes = Eyes.Happy; squash = 1 + 0.05 * Math.Sin(((p * 2) % 1 - 0.6) * 40); }
        }, null, () => { forkT = 0; salad = Math.Max(0, salad - 0.25); });
        Walk(ChairX);
        Sit(() => { Mode = GameModeState.WatchingPopcorn; eatT = 4; });
    }

    void NyIdle(double dt)
    {
        saladT -= dt; upT -= dt;
    }
}
