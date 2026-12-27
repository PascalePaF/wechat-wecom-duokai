using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WechatDuokai.Presentation
{
    internal static partial class SeasonalPresentation
    {
        internal static void DrawNewYearScene(DrawingContext dc, SeasonalSceneKind scene,
            double width, double height, bool dark)
        {
            var main = scene == SeasonalSceneKind.Main;
            if (main || scene == SeasonalSceneKind.Installer)
            {
                // Reserve the title and actions first. Keep the sun round on narrow installers.
                var left = main ? 201d : 238d;
                var right = width - (main ? 159 : 175);
                var w = Math.Min(480, right - left);
                if (w >= 150)
                {
                    var h = w * 84 / 480;
                    dc.DrawImage(NewYearArt.Landscape(dark), new Rect((left + right - w) / 2,
                        (main ? 42 : 48) - h / 2, w, h));
                }
            }
            dc.DrawRoundedRectangle(null, P(dark ? "#70503C" : "#DFC3A0", 0.8),
                new Rect(4, 4, width - 8, height - 8), 13, 13);
            if (scene == SeasonalSceneKind.Picker)
                dc.DrawImage(NewYearArt.Lantern(dark), new Rect(width - 35, 10, 21, 29));
        }

        private static class NewYearArt
        {
            private static readonly DrawingImage[] Logos = { MakeLogo(false), MakeLogo(true) };
            private static readonly BitmapSource[] Icons = new BitmapSource[2];
            private static readonly DrawingImage[] Lanterns = { MakeLantern(false), MakeLantern(true) };
            private static readonly DrawingImage[] Landscapes = { MakeLandscape(false), MakeLandscape(true) };
            private static readonly DrawingImage[] Branches = { MakeBranch(false), MakeBranch(true) };
            private static readonly DrawingImage[] Waves = { MakeWaves(false), MakeWaves(true) };

            internal static DrawingImage Logo(bool dark) => Logos[dark ? 1 : 0];
            internal static BitmapSource Icon(bool dark) => Icons[dark ? 1 : 0] ??= Rasterize(Logo(dark));
            internal static DrawingImage Lantern(bool dark) => Lanterns[dark ? 1 : 0];
            internal static DrawingImage Landscape(bool dark) => Landscapes[dark ? 1 : 0];

            internal static void Apply(Application app, bool dark)
            {
                LinearGradientBrush Shade(string a, string b, string c, string d) =>
                    Gradient(dark ? c : a, dark ? d : b, true);
                app.Resources["WindowCanvasBrush"] = Shade("#FAEDDB", "#FBF5EB", "#341D24", "#1F151A");
                app.Resources["CardBackgroundBrush"] = Shade("#FFFEFA", "#FFFCF6", "#342329", "#2C1D22");
                app.Resources["RaisedCardBackgroundBrush"] = Shade("#FFFDF7", "#FCF3E7", "#422D32", "#37252C");
                app.Resources["CountSurfaceBrush"] = Shade("#FFF6E8", "#FAE7D2", "#44252A", "#331F25");
                app.Resources["PrimaryFillBrush"] = Shade("#AD352C", "#922622", "#EDC18A", "#DCA369");
                app.Resources["PlumSprigImage"] = Branches[dark ? 1 : 0];
                app.Resources["CountArtwork"] = Waves[dark ? 1 : 0];
                var rim = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
                rim.GradientStops.Add(new GradientStop(C(dark ? "#B78654" : "#C9975E"), 0));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#644043" : "#EBD5BA"), 0.38));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#6E4040" : "#E4BFA0"), 0.8));
                rim.GradientStops.Add(new GradientStop(C(dark ? "#977045" : "#BA814D"), 1));
                rim.Freeze();
                app.Resources["CardBorderBrush"] = rim;
                var silk = new DrawingGroup();
                using (var dc = silk.Open())
                {
                    dc.DrawRectangle(B(dark ? "#9B4840" : "#BE4835"), null, new Rect(0, 0, 20, 4));
                    dc.DrawGeometry(B("#F0C887"), null, G("M0,2 L7,1 10,0 13,1 20,2 13,3 10,4 7,3 Z"));
                }
                silk.Freeze();
                var border = new DrawingBrush(silk) { TileMode = TileMode.Tile,
                    ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 20, 4) };
                border.Freeze();
                app.Resources["SeasonalTraceBrush"] = border;
            }

            private static void Flower(DrawingContext dc, Brush petal, Brush center, double x, double y, double radius)
            {
                for (var i = 0; i < 5; i++)
                {
                    var a = i * Math.PI * 0.4;
                    dc.DrawEllipse(petal, null, new Point(x + radius * 0.58 * Math.Sin(a),
                        y - radius * 0.58 * Math.Cos(a)), radius * .42, radius * .42);
                }
                if (center != null) dc.DrawEllipse(center, null, new Point(x, y), radius * .23, radius * .23);
            }

            internal static DrawingImage Blossom(Color color) => Draw(dc =>
                Flower(dc, new SolidColorBrush(color), null, 8, 8, 8));

            private static DrawingImage MakeLogo(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 72, 72));
                var gold = dark ? "#F0BC72" : "#C18738";
                var red = dark ? "#E65A48" : "#B52E27";
                dc.DrawRoundedRectangle(null, P(gold, 7), new Rect(7, 7, 39, 39), 10, 10);
                dc.DrawRoundedRectangle(Gradient(dark ? "#E7604C" : "#CE4030", dark ? "#AE2831" : "#992021", true),
                    null, new Rect(24, 22, 44, 44), 12, 12);
                dc.DrawRoundedRectangle(null, P("#E9AD6A", 1.4), new Rect(27.5, 25.5, 37, 37), 9, 9);
                Flower(dc, B("#FFE3A2"), B(red), 46, 44, 14);
                Star(dc, new Point(17, 17), 5, B(dark ? gold : red));
            });

            private static DrawingImage MakeLantern(bool dark) => Draw(dc =>
            {
                var gold = dark ? "#F6C67D" : "#CA8F43";
                var red = dark ? "#D24639" : "#B12520";
                var glow = new RadialGradientBrush(C(dark ? "#FFAD55" : "#F36A3F"), C(red));
                dc.DrawEllipse(glow, P(dark ? "#EC7853" : "#A52824", .8), new Point(20, 19), 19, 15);
                dc.DrawEllipse(null, P("#9FD88348", 1), new Point(20, 19), 12.5, 15);
                dc.DrawEllipse(null, P("#99FFC276", .9), new Point(20, 19), 5, 15);
                foreach (var y in new[] { 1d, 32d })
                {
                    dc.DrawRoundedRectangle(B(gold), null, new Rect(12, y, 16, 5), 1.2, 1.2);
                    dc.DrawLine(P(red, 1.1), new Point(12, y + 2.5), new Point(28, y + 2.5));
                }
                dc.DrawGeometry(B(red), null, G("M19,37 H21 L23,56 L20,54 17,56 Z"));
                dc.DrawEllipse(B(gold), null, new Point(20, 41), 2.6, 2.6);
                dc.DrawLine(P("#F2AF62", .9), new Point(20, 44), new Point(20, 54));
            });

            // A strip of silk, 480 x 84. The opacity falloff leaves the title and controls on bare paper.
            private static DrawingImage MakeLandscape(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 480, 84));
                var edge = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
                edge.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
                edge.GradientStops.Add(new GradientStop(Colors.Black, .235));
                edge.GradientStops.Add(new GradientStop(Colors.Black, .765));
                edge.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
                var gold = dark ? "#E9B56F" : "#C99550";
                var ink = dark ? "#1E1B28" : "#854036";
                dc.PushOpacityMask(edge);
                var light = new RadialGradientBrush(C(dark ? "#80E56532" : "#50FFA442"), C("#00F87848"));
                dc.DrawEllipse(light, null, new Point(218, 42), 113, 41);
                if (dark)
                {
                    foreach (var point in new[] { new Point(116, 28), new Point(178, 15), new Point(266, 11),
                        new Point(355, 14), new Point(413, 26) })
                        Star(dc, point, 2.8, B(gold));
                }
                var sunrise = Gradient(dark ? "#FFDE9F" : "#E64029", dark ? "#E57C42" : "#FE9F5E", true);
                dc.DrawEllipse(sunrise, null, new Point(218, 40), 22, 22);
                dc.DrawEllipse(null, P(dark ? "#55FFD88D" : "#61DF8537", .7), new Point(218, 40), 25.5, 25.5);

                void Ridge(string path, string baseLine, string day, string night, bool lit = false)
                {
                    dc.DrawGeometry(B(dark ? night : day), null, G(path + baseLine));
                    if (lit) dc.DrawGeometry(null, P(gold, .9), G(path));
                }
                Ridge("M0,50 Q25,44 42,50 C74,57 92,20 119,38 Q129,43 140,42 Q159,27 180,43 " +
                    "C205,40 212,58 241,44 Q262,28 278,37 Q294,27 315,41 C354,28 352,19 380,35 " +
                    "Q392,24 409,37 Q433,50 480,34", " V60 H0Z", "#EED2AE", "#70383B");
                Ridge("M0,52 Q33,34 55,45 Q86,56 111,49 Q139,38 174,51 C196,51 202,59 233,56 " +
                    "Q246,46 267,47 C298,29 318,47 338,44 Q357,36 394,49 Q423,35 445,42 L480,54", " V62 H0Z",
                    "#D99D79", "#964939", true);
                dc.DrawRectangle(Gradient(dark ? "#AC6A47" : "#E6BA86", dark ? "#00341D24" : "#00FAEDDB", true),
                    null, new Rect(0, 62, 480, 18));
                dc.DrawGeometry(B(dark ? "#F8C077" : "#FFF4CB"), null,
                    G("M181,62 H251 L219,64 Z M199,66 H238 L222,67 Z M204,69 H230 L213,70 Z M210,73 H224 L218,74 Z"));
                Ridge("M0,47 Q36,40 56,50 Q86,56 101,46 Q116,35 136,49 Q157,49 171,57 Q199,59 206,63 " +
                    "L184,63 Q177,65 158,65 Q153,68 126,67 L138,70 72,67 90,64 0,60", " Z", "#AD513B", "#592731", true);
                Ridge("M241,64 Q263,60 275,54 Q287,50 307,52 Q329,45 350,50 Q361,52 373,49 " +
                    "Q399,33 422,49 C445,52 458,47 480,43 ", "V62 L391,66 428,67 355,68 367,66 324,68 337,65Z",
                    "#984C3C", "#42232C", true);

                dc.DrawGeometry(null, P(dark ? "#A4E7AD6C" : "#AFFFF2CA", .8),
                    G("M58,57 H97 Q107,57 103,54 H91 M81,61 H157 M120,58 H138 M316,61 H411 M374,57 H421 " +
                      "M148,69 H186 M266,69 H317 M286,72 H306 M201,76 H231"));
                // Warm windows between two upturned tiled roofs.
                dc.DrawGeometry(B(dark ? "#FBC476" : "#FFDB8C"), P(ink, 1.6), G("M300,37 H327 V53 H300Z"));
                dc.DrawGeometry(null, P(ink, 1.5), G("M304,40 V53 M310,40 V53 M317,40 V53 M323,40 V53"));
                var eaves = G("M313,15 L315,21 Q330,32 335,26 Q332,34 323,33 L324,37 Q333,41 341,36 " +
                    "Q335,44 324,43 H302 Q292,43 286,36 Q293,41 302,37 L303,33 Q294,33 291,26 Q298,32 311,21Z");
                dc.DrawGeometry(B(ink), P(gold, .8), eaves);
                dc.DrawGeometry(null, P(gold, .65), G("M299,33 H327 M303,37 H323 M313,20 V12"));
                dc.DrawEllipse(B(gold), null, new Point(313, 15), 1.5, 1.5);
                foreach (var x in new[] { 295d, 332d })
                {
                    dc.DrawEllipse(B(dark ? "#FF8F4B" : "#CD3926"), null, new Point(x, 45), 2, 2.4);
                    dc.DrawLine(P(gold, .7), new Point(x, 47), new Point(x, 50));
                }
                dc.DrawGeometry(B(ink), null, G("M285,56 Q312,47 342,51 L363,58 270,59Z"));
                // Pine boughs and birds are silhouettes by day, caught in lantern light by night.
                var pine = G("M4,25 L7,14 Q-8,18 -3,13 Q-1,10 7,11 L9,7 Q3,10 1,6 Q3,3 7,3 Q10,-4 16,1 " +
                    "Q28,3 20,6 L11,7 10,13 Q17,7 21,12 Q34,12 28,16 Q16,18 10,15 L8,26 Z");
                foreach (var (x, y, scale) in new[] { (344, 27, 1d), (356, 38, .7), (129, 41, .65), (115, 34, .9) })
                {
                    dc.PushTransform(new TranslateTransform(x, y));
                    dc.PushTransform(new ScaleTransform(scale, scale));
                    dc.DrawGeometry(B(ink), null, pine);
                    dc.Pop();
                    dc.Pop();
                }
                dc.DrawGeometry(B(dark ? "#FAD09B" : "#874637"), null,
                    G("M247,23 Q252,20 255,24 Q258,18 266,19 Q259,20 255,27 Q252,23 247,23 " +
                      "M266,29 Q270,27 273,30 Q275,26 280,26 Q276,27 273,32Z"));
                dc.DrawGeometry(null, P(gold, .95), G("M89,29 H130 C149,29 145,22 139,23 C136,14 122,19 125,24 H115 " +
                    "M143,34 H171 Q181,34 180,30 Q179,27 174,29 M356,22 H387 C397,22 397,16 391,16 " +
                    "C390,9 376,10 377,17 H363 M403,28 H429"));
                dc.Pop();
                void Hang(double x, double y, double w)
                {
                    dc.DrawLine(P(gold, 1), new Point(x, 4), new Point(x, y + 1));
                    if (dark) dc.DrawEllipse(new RadialGradientBrush(C("#65EF7134"), C("#00EF7134")),
                        null, new Point(x, y + w / 2), w, w);
                    dc.DrawImage(Lantern(dark), new Rect(x - w / 2, y, w, w * 1.4));
                }
                Hang(36, 14, 30);
                Hang(70, 9, 20);
                Hang(441, 12, 25);
            });

            private static DrawingImage MakeBranch(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 104, 56));
                var wood = dark ? "#B17A59" : "#824437";
                dc.DrawGeometry(B(wood), null, G("M101,14 Q83,16 73,23 L52,22 35,28 21,30 36,29 " +
                    "54,24 74,26 Q90,19 103,20Z M85,20 L72,9 61,5 73,12 81,22Z " +
                    "M75,24 L59,32 51,44 60,34 80,23Z M48,24 L35,19 17,18 36,20 45,25Z"));
                dc.DrawGeometry(null, P(wood, .85), G("M60,33 L48,35 42,38 M36,29 L28,37 15,41 M26,18 L20,13 " +
                    "M62,7 L54,9 M76,26 L81,32 96,40 M87,35 L90,31"));
                var red = B(dark ? "#EB6954" : "#C83329");
                var pink = B(dark ? "#F8AE80" : "#F58062");
                var gold = B("#FCD68A");
                Flower(dc, red, gold, 75, 23, 9.3);
                Flower(dc, pink, gold, 62, 11, 5.5);
                Flower(dc, red, gold, 49, 26, 6.5);
                Flower(dc, red, gold, 27, 17, 4.3);
                Flower(dc, pink, gold, 31, 35, 4.5);
                Flower(dc, red, gold, 87, 36, 6.4);
                foreach (var p in new[] { new Point(13, 41), new Point(17, 18), new Point(51, 44),
                    new Point(42, 38), new Point(94, 40), new Point(75, 10) })
                    dc.DrawEllipse(red, null, p, 2.1, 1.7);
                dc.DrawGeometry(pink, null, G("M4,25 Q9,21 10,25 Q10,28 4,25 M67,49 Q68,42 71,45 Q74,47 67,49"));
            });

            private static DrawingImage MakeWaves(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 216, 40));
                var gold = dark ? "#CF9E66" : "#CB924E";
                dc.DrawGeometry(B(dark ? "#672D31" : "#EBC6A0"), null, G("M0,15 Q25,3 68,24 T154,20 Q190,0 216,17 " +
                    "V28 Q214,40 201,40 H15 Q2,40 0,28Z"));
                dc.DrawGeometry(B(dark ? "#873436" : "#D78A63"), null, G("M0,16 C60,4 98,57 166,25 Q197,10 216,24 " +
                    "V28 Q214,40 201,40 H15 Q2,40 0,28Z"));
                dc.DrawGeometry(B(dark ? "#4E262D" : "#B94E38"), null, G("M1,30 C45,45 123,5 175,32 Q201,43 216,27 " +
                    "Q214,40 201,40 H15 Q2,40 0,30Z"));
                dc.DrawGeometry(null, P(gold, 1), G("M1,11 C73,0 75,58 161,17 Q191,2 215,12 " +
                    "M1,27 C50,46 114,2 177,30 Q199,39 215,25"));
                dc.DrawGeometry(null, P(dark ? "#D2A26C" : "#FCE2AB", .95),
                    G("M3,18 H26 C42,18 37,10 32,12 C33,4 19,4 20,12 H11 " +
                      "M163,26 H199 Q207,26 206,21 Q205,18 202,19 C199,10 187,13 188,20 H179"));
                Star(dc, new Point(49, 10), 3, B(gold));
                Star(dc, new Point(164, 8), 2.6, B(gold));
            });
        }
    }
}
