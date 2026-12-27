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
                SpringStreet.Paint(dc, width, main, dark, SpringArt.Header(dark));
            dc.DrawRoundedRectangle(null, P(dark ? "#997350" : "#DCAB70", .9),
                new Rect(4, 4, width - 8, height - 8), 13, 13);
            if (scene == SeasonalSceneKind.Picker)
                dc.DrawImage(SpringArt.Fu(dark), new Rect(width - 40, 11, 26, 26));
        }

        // Symmetrical paper cuts are drawn once per tone. Resizing only places the finished images.
        private static class SpringArt
        {
            private static readonly DrawingImage[] Seals = { MakeFu(false), MakeFu(true) };
            private static readonly DrawingImage[] Logos = { SpringStreet.Lion(false), SpringStreet.Lion(true) };
            private static readonly BitmapSource[] Icons = new BitmapSource[2];
            private static readonly DrawingImage[] Headers = { SpringStreet.Market(false), SpringStreet.Market(true) };
            private static readonly DrawingImage[] CompactHeaders = new DrawingImage[2];
            private static readonly DrawingImage[] Flaps = { MakeFlap(false), MakeFlap(true) };
            private static readonly DrawingImage[] Borders = { MakeBorder(false), MakeBorder(true) };

            internal static DrawingImage Logo(bool dark) => Logos[dark ? 1 : 0];
            internal static BitmapSource Icon(bool dark) => Icons[dark ? 1 : 0] ??= Rasterize(Logo(dark));
            internal static DrawingImage Fu(bool dark) => Seals[dark ? 1 : 0];
            internal static DrawingImage Header(bool dark) => Headers[dark ? 1 : 0];

            internal static DrawingImage CompactHeader(bool dark) =>
                CompactHeaders[dark ? 1 : 0] ??= SpringStreet.Market(dark, true);

            internal static void Apply(Application app, bool dark)
            {
                LinearGradientBrush Shade(string a, string b, string c, string d) =>
                    Gradient(dark ? c : a, dark ? d : b, true);
                app.Resources["WindowCanvasBrush"] = Shade("#FFE6C9", "#FFF6E6", "#371930", "#171629");
                app.Resources["CardBackgroundBrush"] = Shade("#FFFEF6", "#FFF6E8", "#302538", "#241E32");
                app.Resources["RaisedCardBackgroundBrush"] = Shade("#FFF9EF", "#FFEFDC", "#3C2A40", "#2C2139");
                app.Resources["PrimaryFillBrush"] = Shade("#CA2A22", "#AB101D", "#F5C17C", "#E9A259");
                app.Resources["HeaderTitleBrush"] = B(dark ? "#FFE4B4" : "#FFF3CC");
                app.Resources["HeaderCaptionBrush"] = B(dark ? "#F6CFAD" : "#FFE5B4");
                app.Resources["SpringDivider"] = SpringStreet.Divider(dark);
                app.Resources["SpringClouds"] = SpringStreet.Clouds(dark);

                // The red packet has its own foreground palette, including edit and save states.
                app.Resources["CountSurfaceBrush"] = Shade("#BE2022", "#930B1F", "#8F202A", "#560F20");
                app.Resources["CountTitleBrush"] = B(dark ? "#FFE4BB" : "#FFF6DC");
                app.Resources["CountSubtitleBrush"] = B(dark ? "#F3C2AD" : "#FFE4CE");
                app.Resources["CountCaretBrush"] = B("#FFD98E");
                app.Resources["CountStatusBrush"] = B(dark ? "#FAD09F" : "#FFEAC7");
                app.Resources["CountRetryFill"] = app.Resources["SurfaceBrush"];
                app.Resources["CountStepFill"] = B(dark ? "#512036" : "#FFEDD5");
                app.Resources["CountStepRim"] = B(dark ? "#B2655A" : "#F8BD73");
                app.Resources["EnvelopePattern"] = ScalePattern;
                app.Resources["EnvelopeFlap"] = Flaps[dark ? 1 : 0];
                app.Resources["EnvelopeSeal"] = Fu(dark);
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

            private static DrawingImage MakeFlap(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 252, 49));
                dc.DrawGeometry(Gradient(dark ? "#BA3434" : "#F44429", dark ? "#9A2027" : "#CE1C20", true),
                    null, G("M1,16 Q1,0 18,0 H234 Q251,0 251,16 Q126,56 1,16Z"));
                dc.DrawGeometry(null, P(dark ? "#D79657" : "#FFC872", 1.2),
                    G("M1,16 Q126,56 251,16 M11,15 Q126,49 241,15"));
            });

            private static DrawingImage MakeBorder(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 226, 40));
                var red = Gradient(dark ? "#FFD58B" : "#FFF0A8", dark ? "#DE8445" : "#F9A744", true);
                var paper = dark ? "#73102A" : "#AC1523";
                var coral = dark ? "#F8BB72" : "#FFE188";
                var cut = P(paper, 1.5);
                var koi = G("M12,50 C27,48 27,7 82,18 Q95,21 101,30 L97,32 101,35 " +
                    "C89,59 54,54 39,50 Q19,48 12,54Z");
                var scale = G("M0,0 Q-8,3 0,7");
                for (var side = 0; side < 2; side++)
                {
                    dc.PushTransform(new MatrixTransform(side == 0 ? 1 : -1, 0, 0, 1, side * 226, 0));
                    dc.DrawGeometry(null, P(coral, .8), G("M0,30 Q10,10 30,27 C65,48 85,26 108,36 " +
                        "M4,32 Q15,19 30,31 Q51,42 75,36 M7,35 C25,26 23,39 37,38"));
                    Star(dc, new Point(16, 11), 4, B(coral));
                    dc.DrawEllipse(null, P(coral, 1), new Point(90, 10), 2, 2);
                    dc.PushTransform(new MatrixTransform(.62, -.085, .085, .62, 25, -2));
                    // Flowing split tail, dorsal fin and a fan of cut-out scales.
                    dc.DrawGeometry(red, null, G("M19,45 C4,31 -9,45 -17,36 Q-13,52 8,52 " +
                        "Q-7,53 -10,65 Q3,57 12,58 Q21,58 23,46Z " +
                        "M35,32 Q29,23 19,24 Q30,11 53,16 Q64,16 72,19Z"));
                    dc.DrawGeometry(null, cut, G("M-11,42 Q0,45 13,49 M-5,44 L1,49 M-4,60 Q7,53 15,54 " +
                        "M29,22 L39,25 M35,19 L45,23 M43,18 L50,21"));
                    dc.DrawGeometry(red, P(coral, .65), koi);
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
                    dc.Pop();
                }
                // Yuanbao at the centre of the paired gold paper cuts.
                dc.DrawEllipse(red, null, new Point(113, 19), 10, 8);
                dc.DrawGeometry(red, P(coral, 1), G("M93,13 Q113,26 133,13 L124,30 Q113,34 102,30Z"));
                dc.DrawGeometry(null, P(paper, 1.2), G("M98,17 Q113,27 128,17"));
                Star(dc, new Point(116, 5), 4, B(coral));
            });
        }
    }
}
