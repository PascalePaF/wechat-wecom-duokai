using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WechatDuokai.Presentation
{
    internal static partial class SeasonalPresentation
    {
        // Each card shows the same time of day as the active window.
        private static readonly DrawingImage[,] Previews = new DrawingImage[Enum.GetValues(typeof(ThemeFamily)).Length, 2];

        private static void ApplyPreviewResources(Application app, bool dark)
        {
            foreach (ThemeFamily family in Enum.GetValues(typeof(ThemeFamily)))
                app.Resources[family + "PreviewImage"] = Previews[(int)family, dark ? 1 : 0] ??= Preview(family, dark);
        }

        private static DrawingImage Preview(ThemeFamily family, bool dark) => Draw(dc =>
        {
            var spring = family == ThemeFamily.SpringFestival;
            var winter = family == ThemeFamily.Christmas;
            var autumn = family == ThemeFamily.Halloween;
            var newYear = family == ThemeFamily.NewYear;
            Brush Pick(string light, string night) => B(dark ? night : light);
            var (paper, panel, accent, line) = family switch
            {
                ThemeFamily.SpringFestival => (Pick("#FFE2D9", "#1F1F3B"), Pick("#FFFDFC", "#2B2B43"),
                    Pick("#B31336", "#F1AA83"), Pick("#D39A85", "#AB7F89")),
                ThemeFamily.NewYear => (Pick("#FAEBD9", "#301A22"), Pick("#FFFDF8", "#40292F"),
                    Pick("#A02F2B", "#E6B577"), Pick("#CDAB83", "#AF8070")),
                ThemeFamily.Christmas => (Pick("#E0EFEB", "#142F31"), Pick("#FFFDF5", "#254041"),
                    Pick("#17654E", "#87C6A7"), Pick("#90B9AD", "#72958A")),
                ThemeFamily.Halloween => (Pick("#FFF0D9", "#21172E"), Pick("#FFFCF4", "#35293E"),
                    Pick("#A95723", "#D39560"), Pick("#DEB891", "#9E81AF")),
                _ => (Pick("#EAF1F5", "#10191C"), Pick("#FFFFFF", "#202D31"),
                    Pick("#138858", "#387F61"), Pick("#A6C4C1", "#637C80"))
            };
            void Box(Brush brush, double x, double y, double w, double h, double r) =>
                dc.DrawRoundedRectangle(brush, null, new Rect(x, y, w, h), r, r);

            Box(paper, 0, 0, 208, 112, 9);
            if (spring) Box(Pick("#A51520", "#301A34"), 0, 0, 208, 39, 9);
            dc.DrawImage(LogoFor(family, dark), new Rect(8, 5, 22, 22));
            Box(spring ? B("#FFE3A8") : line, 34, 13, 35, 5, 2.5);
            if (spring) dc.DrawImage(SpringArt.Header(dark), new Rect(72, 1, 133, 30));
            else if (newYear) dc.DrawImage(NewYearArt.Landscape(dark), new Rect(72, 0, 133, 30));
            else if (winter) dc.DrawImage(ChristmasArt.Village(dark), new Rect(78, 0, 120, 30));
            else if (autumn)
            {
                Bat(dc, new Point(110, 16), 22, line);
                Bat(dc, new Point(139, 10), 12, line);
                dc.DrawEllipse(Pick("#DF9B43", "#E7BE7A"), null, new Point(182, 15), 9, 9);
                if (dark) dc.DrawEllipse(paper, null, new Point(186, 12), 8, 8);
            }
            else Box(panel, 167, 10, 30, 11, 5);
            Box(panel, 8, 31, 128, 73, 6);
            Box(spring ? Pick("#B8223A", "#73223A") : panel, 142, 31, 58, 73, 6);
            for (var i = 0; i < 3; i++)
            {
                var y = 40 + 23 * i;
                Box(i == 1 ? Pick("#78B992", "#69A487") : Pick("#82B1D4", "#668FAE"), 16, y, 11, 11, 4);
                Box(line, 32, y, i == 2 ? 30 : 18, 4, 2);
                Box(paper, 32, y + 7, 38, 3, 1.5);
                Box(accent, 93, y - 1, 34, 13, 5);
            }
            if (spring) line = Pick("#FDD18D", "#E9AF82");
            Box(line, 158, 43, 26, 4, 2);
            Box(line, 150, 66, 7, 2, 1);
            Box(line, 185, 66, 7, 2, 1);
            Box(line, 187.5, 63.5, 2, 7, 1);
            if (spring) dc.DrawImage(SpringArt.Fu(dark), new Rect(160, 56, 22, 22));
            else if (newYear) dc.DrawImage(NewYearArt.Lantern(dark), new Rect(160, 52, 22, 28));
            else if (winter) dc.DrawImage(ChristmasArt.Tree(dark), new Rect(160, 53, 22, 26));
            else if (autumn) dc.DrawImage((ImageSource)Application.Current.FindResource("HalloweenPumpkinImage"),
                new Rect(161, 56, 21, 21));
            else Box(accent, 166, 60, 10, 14, 3);
            Box(line, 158, 88, 26, 3, 1.5);
        });

        internal static void DrawChristmasScene(DrawingContext dc, SeasonalSceneKind scene,
            double width, double height, bool dark)
        {
            var main = scene == SeasonalSceneKind.Main;
            var full = main || scene == SeasonalSceneKind.Installer;
            if (full)
            {
                var left = main ? 232d : 244d;
                var right = width - (main ? 192 : 183);
                var w = Math.Min(320, right - left);
                if (w >= 146)
                {
                    var h = w / 4;
                    dc.DrawImage(ChristmasArt.Village(dark), new Rect((left + right - w) / 2,
                        (main ? 43 : 48) - h / 2, w, h));
                }
                var ribbon = P(dark ? "#967A50" : "#CBA675", 0.9);
                foreach (var x in new[] { 13d, width - 13 })
                {
                    var y = x < width / 2 ? 119d : 152d;
                    dc.DrawLine(ribbon, new Point(x, 5), new Point(x, y));
                    dc.DrawRoundedRectangle(B("#C8A15D"), null, new Rect(x - 3, y - 2, 6, 5), 1, 1);
                    dc.DrawEllipse(B(x < width / 2 ? "#B84254" : "#B38B51"), null, new Point(x, y + 9), 7, 7.5);
                    dc.DrawEllipse(B("#EDCCA1"), null, new Point(x - 2.4, y + 6), 1.5, 1.5);
                    Star(dc, new Point(x, height * 0.64), 5, B(dark ? "#C7AC79" : "#B79150"));
                }
            }
            dc.DrawRoundedRectangle(null, P(dark ? "#4C6356" : "#CADBCF", 0.85),
                new Rect(4, 4, width - 8, height - 8), 14, 14);
            if (scene == SeasonalSceneKind.Picker)
                dc.DrawImage(ChristmasArt.Tree(dark), new Rect(width - 35, 12, 22, 26));
        }

        private static class ChristmasArt
        {
            private static readonly DrawingImage[] Logos = { MakeLogo(false), MakeLogo(true) };
            private static readonly BitmapSource[] Icons = new BitmapSource[2];
            private static readonly DrawingImage[] Trees = { MakeTree(false), MakeTree(true) };
            private static readonly DrawingImage[] Villages = { MakeVillage(false), MakeVillage(true) };
            private static readonly DrawingImage[] Gifts = { MakeGifts(false), MakeGifts(true) };

            internal static DrawingImage Logo(bool dark) => Logos[dark ? 1 : 0];
            internal static BitmapSource Icon(bool dark) => Icons[dark ? 1 : 0] ??= Rasterize(Logo(dark));
            internal static DrawingImage Tree(bool dark) => Trees[dark ? 1 : 0];
            internal static DrawingImage Village(bool dark) => Villages[dark ? 1 : 0];

            internal static void Apply(Application app, bool dark)
            {
                LinearGradientBrush Shade(string dayStart, string dayEnd, string nightStart, string nightEnd) =>
                    Gradient(dark ? nightStart : dayStart, dark ? nightEnd : dayEnd, true);
                app.Resources["WindowCanvasBrush"] = Shade("#DFEDE9", "#F8F8F0", "#132F30", "#101E21");
                app.Resources["CardBackgroundBrush"] = Shade("#FFFFFC", "#FCFAF3", "#1B3334", "#192B2C");
                app.Resources["RaisedCardBackgroundBrush"] = Shade("#FBFCF8", "#F0F6F1", "#234041", "#1D3335");
                app.Resources["CountSurfaceBrush"] = Shade("#E0F0E6", "#FBFCF4", "#22473E", "#182D2B");
                app.Resources["PrimaryFillBrush"] = Shade("#197257", "#115640", "#94CEB3", "#75B699");
                app.Resources["CountArtwork"] = Gifts[dark ? 1 : 0];
                var rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                rim.GradientStops.Add(new GradientStop(C(dark ? "#99805D" : "#C2A770"), 0));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#365955" : "#BDD9CE"), 0.32));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#4F6B60" : "#D2E1D9"), 0.77));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#AB845B" : "#BA945A"), 1));
                rim.Freeze();
                app.Resources["CardBorderBrush"] = rim;
                var ribbon = new DrawingGroup();
                using (var dc = ribbon.Open())
                {
                    dc.DrawRectangle(B(dark ? "#B79E6A" : "#D5B574"), null, new Rect(0, 0, 10, 4));
                    dc.DrawGeometry(B(dark ? "#9D5861" : "#AE384B"), null, G("M 0,4 L 4,0 H 9 L 5,4 Z"));
                }
                ribbon.Freeze();
                var brush = new DrawingBrush(ribbon) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute,
                    Viewport = new Rect(0, 0, 10, 4) };
                brush.Freeze();
                app.Resources["SeasonalTraceBrush"] = brush;
            }

            private static DrawingImage MakeLogo(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 72, 72));
                var cream = B(dark ? "#E9E7D7" : "#FFFDF4");
                var gold = B("#DBB266");
                dc.DrawRoundedRectangle(B(dark ? "#173D33" : "#FAFFF9"), P(dark ? "#77C69D" : "#187453", 5),
                    new Rect(7, 21, 37, 35), 10, 10);
                dc.DrawRoundedRectangle(B(dark ? "#612F3B" : "#BD3749"), P(dark ? "#DB7D78" : "#A72B42", 3),
                    new Rect(29, 37, 35, 29), 8, 8);
                dc.DrawRectangle(gold, null, new Rect(44, 37, 5, 29));
                dc.DrawRectangle(gold, null, new Rect(29, 46, 35, 5));
                dc.DrawGeometry(null, P("#E6BF75", 3), G("M46,37 C25,37 32,18 46,37 C57,19 69,36 46,37"));
                dc.PushTransform(new RotateTransform(-12, 22, 21));
                dc.DrawGeometry(B("#C73C50"), null, G("M3,22 Q13,-8 36,6 Q44,10 48,21 L36,16 L39,23 Z"));
                dc.DrawGeometry(B("#9C2D47"), null, G("M27,11 Q35,10 39,23 L32,22 Z"));
                var edge = P(dark ? "#D5CAB4" : "#B3C6BB", 1);
                dc.DrawRoundedRectangle(cream, edge, new Rect(1, 18, 40, 8), 4, 4);
                dc.DrawEllipse(cream, edge, new Point(48, 20), 5, 5);
                dc.Pop();
                Star(dc, new Point(61, 19), 6, gold);
                Star(dc, new Point(18, 39), 5, gold);
            });

            internal static DrawingImage Spruce(Color color) => Draw(dc =>
                dc.DrawGeometry(new SolidColorBrush(color), null, G(
                    "M9,0 L15,7 H12 L17,12 H14 L18,16 H10.5 V19 H7.5 V16 H0 L4,12 H1 L6,7 H3 Z")));

            private static DrawingImage MakeTree(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 60, 74));
                dc.DrawRoundedRectangle(B("#946236"), null, new Rect(26, 58, 8, 15), 2, 2);
                dc.DrawGeometry(B(dark ? "#3A846B" : "#14604B"), null, G("M30,19 L59,62 Q30,72 1,62 Z"));
                dc.DrawGeometry(B(dark ? "#4C9E7D" : "#20795A"), null, G("M30,12 L53,46 Q30,54 7,46 Z"));
                dc.DrawGeometry(B(dark ? "#74B897" : "#348C69"), null, G("M30,7 L47,32 Q30,38 13,32 Z"));
                dc.DrawGeometry(null, P("#EAC580", 1.6), G("M18,32 Q34,33 40,24 M12,46 Q30,50 46,37 M8,60 Q28,63 51,51"));
                var red = B(dark ? "#F58D7C" : "#CC3946");
                foreach (var p in new[] { new Point(22,27), new Point(38,38), new Point(19,47),
                                           new Point(42,56), new Point(13,59) })
                    dc.DrawEllipse(red, null, p, 3.2, 3.2);
                foreach (var p in new[] { new Point(32,22), new Point(26,39), new Point(32,54), new Point(49,59) })
                    dc.DrawEllipse(B("#FFF1B9"), null, p, 2.3, 2.3);
                dc.DrawGeometry(B("#EDB24A"), null, G("M30,0 L33,6 L40,7 L35,12 L36,19 L30,15 L24,19 L25,12 L20,7 L27,6 Z"));
            });

            private static void Pine(DrawingContext dc, double x, double y, double scale, bool dark)
            {
                dc.PushTransform(new TranslateTransform(x, y));
                dc.PushTransform(new ScaleTransform(scale, scale));
                dc.DrawGeometry(B(dark ? "#4C8074" : "#457B70"), null,
                    G("M0,-43 L10,-21 H6 L15,-9 H10 L18,0 H-18 L-10,-9 H-15 L-6,-21 H-10 Z"));
                dc.DrawGeometry(B(dark ? "#94BDB6" : "#F9FFFE"), null,
                    G("M0,-43 L6,-29 L1,-31 L-4,-28 Z M-6,-21 L0,-18 L7,-21 L4,-17 L-3,-15 L-8,-17 Z"));
                dc.Pop();
                dc.Pop();
            }

            private static DrawingImage MakeVillage(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 320, 80));
                var snow = B(dark ? "#A6CCCA" : "#FFFFFF");
                var gold = B(dark ? "#EAC78A" : "#DFAD57");
                var sun = new Point(224, 23);
                var glow = new RadialGradientBrush(C(dark ? "#65E5BB65" : "#65F5CD85"), Colors.Transparent);
                dc.DrawEllipse(glow, null, sun, 27, 23);
                dc.DrawEllipse(gold, null, sun, 10, 10);
                if (dark) dc.DrawEllipse(B("#163032"), null, new Point(228, 20), 8, 8);
                dc.DrawGeometry(B(dark ? "#285153" : "#BFD8D4"), null,
                    G("M30,67 Q55,59 82,37 L99,48 L133,22 L172,50 L199,33 L220,49 L245,39 Q269,59 291,67 Z"));
                dc.DrawGeometry(snow, null, G("M109,41 L133,22 L153,36 L140,33 L137,37 L129,32 Z M67,49 L82,37 L94,45 L83,43 L79,46 Z"));
                dc.DrawGeometry(B(dark ? "#3D6865" : "#93BFBA"), null,
                    G("M30,67 Q85,44 130,58 Q180,65 220,48 Q247,41 291,68 Z"));
                foreach (var pine in new[] { (51, 66, .54), (78, 65, .88), (95, 66, .55), (145, 64, .74),
                                            (204, 65, .66), (238, 65, .84), (264, 66, .56) })
                    Pine(dc, pine.Item1, pine.Item2, pine.Item3, dark);
                dc.DrawGeometry(B(dark ? "#709896" : "#D6EAE7"), null,
                    G("M9,71 Q60,60 127,67 Q180,54 206,62 Q266,68 310,70 Q170,75 9,71 Z"));
                dc.DrawRectangle(B("#935048"), null, new Rect(126, 35, 6, 14));
                dc.DrawGeometry(B(dark ? "#A86651" : "#CC8060"), null, G("M95,66 V49 L107,38 L120,51 V66 Z"));
                dc.DrawRectangle(B(dark ? "#804535" : "#AD5949"), null, new Rect(119, 50, 22, 16));
                dc.DrawGeometry(B("#AD314A"), null, G("M90,52 L106,35 H132 L146,51 H120 L106,41 L95,52 Z"));
                dc.DrawGeometry(snow, null, G("M89,52 L105,34 H133 L146,49 L138,47 L135,49 L120,47 L106,39 L93,52 Z"));
                var warm = B("#FFDB86");
                dc.DrawRectangle(warm, null, new Rect(102, 51, 8, 8));
                dc.DrawRectangle(warm, null, new Rect(125, 53, 9, 6));
                dc.DrawLine(P("#955342", 1), new Point(106, 51), new Point(106, 59));
                dc.DrawLine(P("#955342", 1), new Point(102, 55), new Point(110, 55));
                dc.DrawImage(Tree(dark), new Rect(145, 5, 57, 68));
                dc.DrawGeometry(snow, null, G("M12,72 Q62,61 153,69 Q208,64 305,71 Q198,80 12,72 Z"));
                foreach (var p in new[] { new Point(38, 30), new Point(95, 18), new Point(194, 15),
                                           new Point(260, 23), new Point(290, 43) })
                    Star(dc, p, 4.4, gold);
                for (int i = 0; i < 24; i++)
                {
                    var point = new Point(15 + i * 71 % 293, 8 + i * 37 % 48);
                    if ((point - sun).LengthSquared > 150) dc.DrawEllipse(snow, null, point, 1.3, 1.3);
                }
            });

            private static DrawingImage MakeGifts(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 218, 44));
                Pine(dc, 31, 38, .62, dark);
                Pine(dc, 50, 39, .88, dark);
                Pine(dc, 177, 39, .48, dark);
                Pine(dc, 194, 39, .81, dark);
                dc.DrawGeometry(B(dark ? "#416C61" : "#D2E9DF"), null,
                    G("M4,40 Q38,30 84,39 Q139,30 213,40 Q102,46 4,40 Z"));
                void Present(double x, double y, double s, string paper, string ribbon)
                {
                    dc.PushTransform(new TranslateTransform(x, y));
                    dc.PushTransform(new ScaleTransform(s, s));
                    dc.DrawRoundedRectangle(B(paper), null, new Rect(-12, 0, 24, 21), 2, 2);
                    dc.DrawRectangle(B(ribbon), null, new Rect(-2, 0, 4, 21));
                    dc.DrawRectangle(B(ribbon), null, new Rect(-12, 6, 24, 3));
                    dc.DrawGeometry(null, P(ribbon, 1.9), G("M0,0 C-18,-1 -9,-14 0,0 C9,-14 18,-1 0,0"));
                    dc.Pop();
                    dc.Pop();
                }
                Present(97, 15, 1.18, "#B83850", "#F7CF83");
                Present(121, 22, .9, "#C48F47", "#FBEAD1");
                Present(75, 27, .62, "#4E9683", "#FFE9B0");
                Star(dc, new Point(142, 16), 4, B("#DBAC63"));
            });
        }
    }
}
