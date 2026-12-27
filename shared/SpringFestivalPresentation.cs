using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WechatDuokai.Presentation
{
    internal static partial class SeasonalPresentation
    {
        internal static void DrawSpringScene(DrawingContext dc, SeasonalSceneKind scene,
            double width, double height, bool dark)
        {
            var main = scene == SeasonalSceneKind.Main;
            if (main || scene == SeasonalSceneKind.Installer)
            {
                var left = main ? 196d : 229d;
                var right = width - (main ? 153 : 168);
                var w = Math.Min(432, right - left);
                if (w >= 150)
                {
                    var h = w * 84 / 480;
                    dc.DrawImage(SpringArt.Header(dark), new Rect((left + right - w) / 2,
                        (main ? 42 : 48) - h / 2, w, h));
                }
            }
            dc.DrawRoundedRectangle(null, P(dark ? "#79535B" : "#DEAD8B", .9),
                new Rect(4, 4, width - 8, height - 8), 13, 13);
            if (scene == SeasonalSceneKind.Picker)
                dc.DrawImage(SpringArt.Fu(dark), new Rect(width - 40, 11, 26, 26));
        }

        // Symmetrical paper cuts are drawn once per tone. Resizing only places the finished images.
        private static class SpringArt
        {
            private static readonly DrawingImage[] Seals = { MakeFu(false), MakeFu(true) };
            private static readonly DrawingImage[] Logos = { MakeLogo(false), MakeLogo(true) };
            private static readonly BitmapSource[] Icons = new BitmapSource[2];
            private static readonly DrawingImage[] Headers = { MakeHeader(false), MakeHeader(true) };
            private static readonly DrawingImage[] Coins = { MakeCoin(false), MakeCoin(true) };
            private static readonly DrawingImage[] Flaps = { MakeFlap(false), MakeFlap(true) };
            private static readonly DrawingImage[] Borders = { MakeBorder(false), MakeBorder(true) };

            internal static DrawingImage Logo(bool dark) => Logos[dark ? 1 : 0];
            internal static BitmapSource Icon(bool dark) => Icons[dark ? 1 : 0] ??= Rasterize(Logo(dark));
            internal static DrawingImage Fu(bool dark) => Seals[dark ? 1 : 0];
            internal static DrawingImage Header(bool dark) => Headers[dark ? 1 : 0];
            internal static DrawingImage Coin(bool dark) => Coins[dark ? 1 : 0];

            internal static void Apply(Application app, bool dark)
            {
                LinearGradientBrush Shade(string a, string b, string c, string d) =>
                    Gradient(dark ? c : a, dark ? d : b, true);
                app.Resources["WindowCanvasBrush"] = Shade("#FFE2D9", "#FFF6EC", "#20203E", "#141629");
                app.Resources["CardBackgroundBrush"] = Shade("#FFFEFB", "#FFF9F6", "#28283F", "#202136");
                app.Resources["RaisedCardBackgroundBrush"] = Shade("#FFFBF7", "#FFF1ED", "#323048", "#29283E");
                app.Resources["PrimaryFillBrush"] = Shade("#BF1E3F", "#A3102D", "#F4B288", "#E49678");

                // The red packet has its own foreground palette, including edit and save states.
                app.Resources["CountSurfaceBrush"] = Shade("#BF1C38", "#A70F2F", "#86243E", "#57182E");
                app.Resources["CountTitleBrush"] = B(dark ? "#FFE4BB" : "#FFF6DC");
                app.Resources["CountSubtitleBrush"] = B(dark ? "#F3C2AD" : "#FFE4CE");
                app.Resources["CountCaretBrush"] = B("#FFD98E");
                app.Resources["CountStatusBrush"] = B(dark ? "#FAD09F" : "#FFEAC7");
                app.Resources["CountRetryFill"] = app.Resources["SurfaceBrush"];
                app.Resources["CountStepFill"] = B(dark ? "#512036" : "#FFEDD5");
                app.Resources["CountStepRim"] = B(dark ? "#B2655A" : "#F8BD73");
                app.Resources["EnvelopePattern"] = ScalePattern;
                app.Resources["EnvelopeFlap"] = Flaps[dark ? 1 : 0];
                app.Resources["EnvelopeSeal"] = Coin(dark);
                app.Resources["CountArtwork"] = Borders[dark ? 1 : 0];

                var rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                rim.GradientStops.Add(new GradientStop(C(dark ? "#C28D63" : "#DB9465"), 0));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#644056" : "#EDBDAA"), .4));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#755056" : "#DBA59A"), .78));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#C49164" : "#CA8852"), 1));
                rim.Freeze();
                app.Resources["CardBorderBrush"] = rim;
                var braid = new DrawingGroup();
                using (var dc = braid.Open())
                {
                    dc.DrawRectangle(B(dark ? "#A96057" : "#C95645"), null, new Rect(0, 0, 14, 4));
                    dc.DrawGeometry(B("#F7C177"), null, G("M0,2 L4,0 7,2 10,0 14,2 10,4 7,2 4,4Z"));
                }
                braid.Freeze();
                var brush = new DrawingBrush(braid) { TileMode = TileMode.Tile,
                    ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 14, 4) };
                brush.Freeze();
                app.Resources["SeasonalTraceBrush"] = brush;
            }

            private static readonly DrawingBrush ScalePattern = MakeScalePattern();

            // Interlocking scales echo the koi. Each tile is clipped to its two staggered rows.
            private static DrawingBrush MakeScalePattern()
            {
                var tile = new DrawingGroup { ClipGeometry = new RectangleGeometry(new Rect(0, 0, 32, 16)) };
                using (var dc = tile.Open())
                {
                    dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 32, 16));
                    dc.DrawGeometry(null, P("#44FCCD89", .85), G("M0,8 Q16,-8 32,8 M4,10 Q16,-2 28,10 " +
                        "M9,12 Q16,6 23,12 M-16,16 Q0,0 16,16 Q32,0 48,16 " +
                        "M-12,18 Q0,6 12,18 M20,18 Q32,6 44,18 M-7,20 Q0,14 7,20 M25,20 Q32,14 39,20"));
                }
                var brush = new DrawingBrush(tile) { TileMode = TileMode.Tile,
                    ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 32, 16) };
                brush.Freeze();
                return brush;
            }

            internal static DrawingImage Knot(Color color) => Draw(dc =>
            {
                var ink = new SolidColorBrush(color);
                dc.DrawGeometry(ink, null, G("M8,0 L12,4 16,8 12,12 8,16 4,12 0,8 4,4Z " +
                    "M8,4 L12,8 8,12 4,8Z"));
            });

            private static DrawingImage MakeLogo(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 72, 72));
                var gold = dark ? "#EAB06E" : "#C58638";
                var red = dark ? "#F65163" : "#C31538";
                dc.DrawRoundedRectangle(null, P(red, 6.6), new Rect(6, 6, 40, 40), 12, 12);
                dc.DrawRoundedRectangle(B(dark ? "#9E2045" : "#B90E34"), P(gold, 2.6), new Rect(22, 22, 46, 46), 13, 13);
                var loop = G("M45,27 C55,28 53,38 45,44 C37,38 35,28 45,27Z M45,31 Q40,32 45,39 Q50,32 45,31Z");
                for (var i = 0; i < 4; i++)
                {
                    dc.PushTransform(new RotateTransform(i * 90, 45, 45));
                    dc.DrawGeometry(B("#FFE4A6"), null, loop);
                    dc.Pop();
                }
                dc.DrawEllipse(B("#FFCC70"), null, new Point(45, 45), 3, 3);
                Star(dc, new Point(16, 16), 5.5, B(gold));
            });

            private static DrawingImage MakeFu(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 80, 80));
                var gold = dark ? "#FFD991" : "#FFE59B";
                var paper = Gradient(dark ? "#DE3644" : "#ED2931", dark ? "#991435" : "#B50928", true);
                dc.DrawGeometry(paper, P(dark ? "#E59654" : "#AE0F2D", 1.3), G("M40,2 L78,40 40,78 2,40Z"));
                dc.DrawGeometry(null, P(gold, 1.2), G("M40,6 L74,40 40,74 6,40Z"));
                dc.DrawGeometry(null, P("#B8FFC980", .7), G("M40,9 L71,40 40,71 9,40Z"));
                foreach (var p in new[] { new Point(40, 13), new Point(40, 67), new Point(13, 40), new Point(67, 40) })
                    dc.DrawEllipse(B(gold), null, p, 1.5, 1.5);

                // Upright 福 with tapered brush strokes. The lettering is independent of installed fonts.
                var foil = Gradient("#FFF4BC", "#FFD16B", true);
                dc.DrawGeometry(foil, null, G("M28,22 Q39,24 33,29 L30,28Z " +
                    "M23,32 Q28,32 33,29 L37,32 Q30,43 19,46 Q27,40 31,33 L25,35Z"));
                dc.DrawGeometry(foil, null, G("M28,40 L32,38 32,55 30,58 27.5,54Z M32,39 Q40,41 35,46Z"));
                dc.DrawGeometry(foil, null, G("M37,25 Q47,25 55,22 L58,25 Q56,26 39,28Z " +
                    "M39,30 L54,28 56,30 54,38 51,37 40,39Z M43,32 L43,36 51,35 52,31Z"));
                dc.DrawGeometry(foil, null, G("M36,41 L56,38 59,40 57,55 54,57 53,54 41,56 38,58Z " +
                    "M41,43 L41,47 45,46 45,42.5Z M49,42 L49,46 54,45 54,41.5Z " +
                    "M41,49 L41,53 45,52 45,48.5Z M49,48 L49,52 53.5,51.5 54,47.5Z"));
            });

            private static DrawingImage MakeHeader(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 480, 84));
                var gold = dark ? "#F8BD6D" : "#C58133";
                var coral = dark ? "#F97974" : "#D12A40";
                var paper = dark ? "#FEB97F" : "#FFF0CF";
                var red = Gradient(dark ? "#FE6665" : "#ED3643", dark ? "#BE2446" : "#BB0E2E", true);
                var cut = P(paper, 1.25);
                var glint = B(gold);
                var koi = G("M12,50 C27,48 27,7 82,18 Q95,21 101,30 L97,32 101,35 " +
                    "C89,59 54,54 39,50 Q19,48 12,54Z");
                var scale = G("M0,0 Q-8,3 0,7");
                var halo = new RadialGradientBrush(C(dark ? "#70F43F47" : "#4AF4AA46"), C("#00F43F47"));
                dc.DrawEllipse(halo, null, new Point(240, 42), 92, 41);
                var silk = G("M5,62 C55,75 67,42 123,62 Q176,82 211,54 " +
                    "C155,97 93,47 55,64 Q24,72 5,62Z");
                for (var side = 0; side < 2; side++)
                {
                    dc.PushTransform(new MatrixTransform(side == 0 ? 1 : -1, 0, 0, 1, 240 * side * 2, 0));
                    Firework(dc, 43, 38, 32, side == 0 ? coral : gold, dark);
                    Firework(dc, 85, 22, 16, side == 0 ? gold : coral, dark);
                    dc.DrawGeometry(B(dark ? "#AFAA4247" : "#CBE86154"), null, silk);
                    dc.DrawGeometry(null, P(gold, .95), G("M18,69 C91,65 62,41 136,62 Q175,73 211,54 " +
                        "M47,74 C92,62 110,77 131,75 M146,74 Q189,80 218,57"));
                    dc.PushTransform(new TranslateTransform(96, 4));
                    // Flowing split tail, dorsal fin and a fan of cut-out scales.
                    dc.DrawGeometry(red, null, G("M19,45 C4,31 -9,45 -17,36 Q-13,52 8,52 " +
                        "Q-7,53 -10,65 Q3,57 12,58 Q21,58 23,46Z " +
                        "M35,32 Q29,23 19,24 Q30,11 53,16 Q64,16 72,19Z"));
                    dc.DrawGeometry(null, cut, G("M-11,42 Q0,45 13,49 M-5,44 L1,49 M-4,60 Q7,53 15,54 " +
                        "M29,22 L39,25 M35,19 L45,23 M43,18 L50,21"));
                    dc.DrawGeometry(red, P(dark ? "#FAAC67" : "#C51630", .65), koi);
                    dc.DrawGeometry(null, cut, G("M78,19 Q62,31 77,49 M73,19 Q57,33 72,50 " +
                        "M84,39 Q94,40 99,34 M87,23 Q94,23 96,28"));
                    dc.DrawEllipse(B(paper), null, new Point(85, 29), 4.6, 4.6);
                    dc.DrawEllipse(B(dark ? "#581426" : "#98132A"), null, new Point(86, 29), 2.5, 2.5);
                    dc.DrawEllipse(B("#FFEFC2"), null, new Point(87, 28), .95, .95);
                    foreach (var (x, y, rows) in new[] { (64, 21, 3), (56, 24, 3), (48, 28, 3), (40, 32, 2), (32, 37, 1) })
                    {
                        for (var i = 0; i < rows; i++)
                        {
                            dc.PushTransform(new TranslateTransform(x, y + 7 * i));
                            dc.DrawGeometry(null, cut, scale);
                            dc.Pop();
                        }
                    }
                    dc.DrawGeometry(red, cut, G("M71,40 Q63,61 39,56 Q48,45 71,40Z"));
                    dc.DrawGeometry(null, P(paper, 1), G("M51,51 L63,45 M54,53 L61,49"));
                    dc.DrawGeometry(null, P(coral, 1.15), G("M96,34 C109,36 104,46 96,44 Q90,43 93,40"));
                    dc.Pop();
                    foreach (var p in new[] { new Point(10, 23), new Point(75, 48), new Point(118, 13),
                        new Point(198, 17), new Point(200, 65) })
                        Star(dc, p, 3.9, glint);
                    foreach (var p in new[] { new Point(104, 22), new Point(211, 27), new Point(183, 12) })
                        dc.DrawEllipse(null, P(gold, .9), p, 2, 2);
                    dc.Pop();
                }
                dc.DrawImage(Fu(dark), new Rect(200, 2, 80, 80));
            });

            private static void Firework(DrawingContext dc, double x, double y, double radius, string color, bool dark)
            {
                var center = new Point(x, y);
                if (dark)
                    dc.DrawEllipse(new RadialGradientBrush(C("#4DEE7555"), C("#00EE7555")), null, center, radius, radius);
                var tip = B(color);
                var shimmer = B(dark ? "#FFDC92" : "#D69B40");
                dc.PushTransform(new TranslateTransform(x, y));
                for (var i = 0; i < 24; i++)
                {
                    var r = radius * (i % 2 == 0 ? .96 : i % 3 == 0 ? .76 : .62);
                    var brush = i % 3 == 0 ? shimmer : tip;
                    dc.PushTransform(new RotateTransform(i * 15 + 7.5));
                    dc.DrawLine(new Pen(brush, radius / 27), new Point(0, -r * .28), new Point(0, -r * .81));
                    dc.DrawEllipse(brush, null, new Point(0, -r), radius / 24, radius / 19);
                    dc.Pop();
                }
                Star(dc, new Point(), radius * .22, shimmer);
                dc.Pop();
            }

            private static DrawingImage MakeCoin(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 32, 32));
                var gold = Gradient(dark ? "#FFDA91" : "#FFF2B9", dark ? "#C68540" : "#E8A242", true);
                var center = new Point(16, 16);
                dc.DrawEllipse(B("#7F690822"), null, new Point(16, 17), 15, 15);
                dc.DrawEllipse(gold, P("#FBD59A", .8), center, 14, 14);
                dc.DrawEllipse(null, P("#BE7338", .9), center, 11.5, 11.5);
                dc.DrawRectangle(B(dark ? "#81243A" : "#AF1934"), P("#EFA34C", 1.2), new Rect(12, 12, 8, 8));
                for (var i = 0; i < 4; i++)
                {
                    dc.PushTransform(new RotateTransform(i * 90, 16, 16));
                    dc.DrawGeometry(null, P("#AA5828", 1.15), G("M12,9 L16,6 20,9 M14,9.5 H18"));
                    dc.Pop();
                }
            });

            private static DrawingImage MakeFlap(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 252, 49));
                dc.DrawGeometry(Gradient(dark ? "#A83043" : "#EE4249", dark ? "#8E2138" : "#D8243A", true),
                    null, G("M1,16 Q1,0 18,0 H234 Q251,0 251,16 Q126,56 1,16Z"));
                dc.DrawGeometry(null, P(dark ? "#CC8256" : "#FABA61", 1.2),
                    G("M1,16 Q126,56 251,16 M11,15 Q126,49 241,15"));
            });

            private static DrawingImage MakeBorder(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 220, 40));
                var foil = Gradient(dark ? "#F2AD72" : "#FFDA8F", dark ? "#C2764E" : "#F8985D", true);
                var petal = G("M0,-3 Q-8,-10 -4,-14 Q0,-20 4,-14 Q8,-10 0,-3Z " +
                    "M0,-7 Q-3,-12 0,-14 Q3,-12 0,-7Z");
                var leaves = G("M4,25 Q11,14 27,25 Q19,31 4,25Z M9,24 L22,25 15,23Z " +
                    "M11,9 Q23,11 26,21 Q14,21 11,9Z M16,13 L23,19 20,15Z " +
                    "M59,24 Q63,12 79,14 Q74,26 59,24Z M63,22 L74,16 69,17Z " +
                    "M67,29 Q81,19 91,25 Q83,33 67,29Z M72,28 L85,25 80,25Z");
                for (var side = 0; side < 2; side++)
                {
                    dc.PushTransform(new MatrixTransform(side == 0 ? 1 : -1, 0, 0, 1, side * 220, 0));
                    dc.DrawGeometry(foil, null, leaves);
                    dc.PushTransform(new TranslateTransform(42, 20));
                    for (var i = 0; i < 8; i++)
                    {
                        dc.PushTransform(new RotateTransform(i * 45));
                        dc.DrawGeometry(foil, null, petal);
                        dc.Pop();
                    }
                    dc.DrawEllipse(foil, null, new Point(), 3.7, 3.7);
                    dc.Pop();
                    dc.DrawGeometry(null, P(dark ? "#DB9065" : "#FFC173", 1.15), G("M10,31 Q31,39 45,31 " +
                        "C73,16 83,40 110,28 M22,33 H10 V30 M79,19 Q99,13 100,26"));
                    Star(dc, new Point(91, 10), 3.8, foil);
                    dc.Pop();
                }
                dc.DrawImage(Knot(C(dark ? "#F5BB78" : "#FFE5A3")), new Rect(103, 17, 14, 14));
            });
        }
    }
}
