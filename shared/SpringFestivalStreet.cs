using System;
using System.Windows;
using System.Windows.Media;

namespace WechatDuokai.Presentation
{
    internal static partial class SeasonalPresentation
    {
        // Two skyline compositions keep the lanterns and central arch clear of the live controls.
        private static class SpringStreet
        {
            private static readonly DrawingImage[] Silk = { Backdrop(false), Backdrop(true) };
            private static readonly DrawingImage[] Lanterns = { MakeLantern(false), MakeLantern(true) };
            private static readonly DrawingImage[] CloudBands = { MakeClouds(false), MakeClouds(true) };
            private static readonly DrawingImage[] Dividers = { MakeDivider(false), MakeDivider(true) };
            internal static DrawingImage Clouds(bool dark) => CloudBands[dark ? 1 : 0];
            internal static DrawingImage Divider(bool dark) => Dividers[dark ? 1 : 0];

            internal static Rect StreetBounds(double width, bool main)
            {
                var left = main ? 196 : 240;
                var right = width - (main ? 149 : 177);
                var w = Math.Max(0, Math.Min(main ? 540 : 605, right - left));
                return new Rect((left + right - w) / 2, 0, w, main ? 84 : 96);
            }

            internal static void Paint(DrawingContext dc, double width, bool main, bool dark, ImageSource market)
            {
                var slot = StreetBounds(width, main);
                var h = slot.Height;
                dc.DrawImage(Silk[dark ? 1 : 0], new Rect(0, 0, width, h + 51));
                if (slot.Width < 150) return;

                var center = slot.X + slot.Width / 2;
                if (slot.Width < h * 4.9)
                {
                    market = SpringArt.CompactHeader(dark);
                    var pictureHeight = Math.Min(h, slot.Width * 88 / 320);
                    dc.DrawImage(market, new Rect(slot.Left, h - pictureHeight, slot.Width, pictureHeight));
                }
                else dc.DrawImage(market, slot);
                var extra = slot.Left - (main ? 196 : 240);
                if (extra > 76)
                {
                    var stringWidth = extra - 20;
                    for (var side = -1; side <= 1; side += 2)
                    {
                        var count = Math.Min(12, (int)(stringWidth / 28));
                        var wire = P("#C89B67", .85);
                        var origin = center + side * slot.Width / 2;
                        var last = new Point(origin, 5);
                        for (var i = 1; i <= count + 1; i++)
                        {
                            var t = i / (count + 1d);
                            var p = new Point(origin + side * stringWidth * t, 5 + 100 * t * (1 - t));
                            dc.DrawLine(wire, last, p);
                            if (i <= count)
                            {
                                var r = i % 2 == 0 ? 8 : 11;
                                dc.DrawImage(Lanterns[dark ? 1 : 0], new Rect(p.X - r, p.Y, r * 2, r * 2.8));
                            }
                            last = p;
                        }
                    }
                }

                // Two weighted silk lanterns frame the festival at every supported width.
                var size = Math.Min(43, slot.Width * .11);
                for (var side = -1; side <= 1; side += 2)
                {
                    var x = center + side * (slot.Width / 2 - size * .69);
                    var top = side < 0 ? 12 : 17;
                    dc.DrawLine(P("#F1BC69", 1.2), new Point(x, 4), new Point(x, top + 4));
                    dc.DrawImage(Lanterns[dark ? 1 : 0], new Rect(x - size / 2, top, size, size * 1.38));
                }
            }

            private static RadialGradientBrush Glow(string light)
            {
                var color = C(light);
                var edge = color;
                edge.A = 0;
                return new RadialGradientBrush(color, edge);
            }

            private static DrawingImage Backdrop(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 900, 135));
                var sky = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                sky.GradientStops.Add(new GradientStop(C(dark ? "#14152D" : "#940F1C"), 0));
                sky.GradientStops.Add(new GradientStop(C(dark ? "#4F1C34" : "#BE191A"), .61));
                sky.GradientStops.Add(new GradientStop(C(dark ? "#661C29" : "#9D0C1A"), 1));
                dc.DrawGeometry(sky, null, G("M0,0 H900 V116 Q450,144 0,116Z"));
                dc.DrawEllipse(Glow(dark ? "#94412464" : "#C4EC5234"), null, new Point(468, 47), 272, 46);

                // Side swags and gold piping frame the title and the theme button.
                for (var side = 0; side < 2; side++)
                {
                    dc.PushTransform(new MatrixTransform(side == 0 ? 1 : -1, 0, 0, 1, side * 900, 0));
                    dc.DrawGeometry(Gradient(dark ? "#8A2334" : "#ED3724", dark ? "#421426" : "#940814", false),
                        null, G("M0,0 H197 C147,1 61,9 0,59Z M0,71 Q56,96 198,71 Q90,106 0,94Z"));
                    dc.DrawGeometry(null, P(dark ? "#C28251" : "#FFCA76", .95),
                        G("M0,48 Q51,4 178,0 M0,40 Q43,8 121,1 M0,78 Q48,95 157,79"));
                    dc.DrawGeometry(null, P(dark ? "#64566A" : "#CF4C34", .85),
                        G("M110,70 Q150,62 173,66 Q186,67 184,60 C183,56 178,57 178,60 " +
                          "C164,54 156,59 159,63 H134 M124,13 H150 Q162,13 154,17 L167,17"));
                    dc.Pop();
                }
                dc.DrawGeometry(null, P(dark ? "#BC8453" : "#F0AF52", 1.4),
                    G("M0,115 Q450,143 900,115 M0,110 Q450,138 900,110"));
            });

            private static DrawingImage MakeLantern(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 46, 64));
                var gold = dark ? "#F5C577" : "#FFE083";
                var fringe = dark ? "#F85539" : "#FFAF40";
                var edge = dark ? "#A71C21" : "#B6090F";
                var lamp = new RadialGradientBrush(C(dark ? "#FFE275" : "#FFD355"), C(edge));
                lamp.GradientStops.Add(new GradientStop(C("#FF5621"), .64));
                dc.DrawEllipse(lamp, P(gold, 1), new Point(23, 21), 22, 17);
                foreach (var radius in new[] { 7d, 15.5, 20 })
                    dc.DrawEllipse(null, P("#BAFFCF75", .9), new Point(23, 21), radius, 17);
                dc.DrawGeometry(null, P("#B0BC3112", .9), G("M2,16 Q23,7 44,16 M2,27 Q23,36 44,27"));
                foreach (var y in new[] { 1d, 35d })
                {
                    dc.DrawRoundedRectangle(B("#902021"), P(gold, .9), new Rect(14, y, 18, 6), 2, 2);
                    dc.DrawLine(P(gold, 1.2), new Point(14, y + 3), new Point(32, y + 3));
                }
                dc.DrawGeometry(B(fringe), null, G("M21,43 H25 L27,63 L23,61 19,63Z"));
                dc.DrawEllipse(B(gold), null, new Point(23, 44), 3.5, 3.5);
                dc.DrawLine(P(gold, 1), new Point(23, 47), new Point(23, 61));
                dc.DrawEllipse(B("#79FFFBB6"), null, new Point(14, 15), 3, 2);
            });

            internal static DrawingImage ButtonLantern(Color color) => Draw(dc =>
            {
                var ink = new SolidColorBrush(color);
                dc.DrawGeometry(ink, null, G("M5,0 H11 V2 H5Z M5,12 H11 V14 H9 V17 H7 V14 H5Z " +
                    "M.5,7 C.5,.7 15.5,.7 15.5,7 C15.5,13.3 .5,13.3 .5,7Z " +
                    "M6.5,3 Q2,7 6.5,11 Q4.8,7 6.5,3Z M9.5,3 Q14,7 9.5,11 Q11.2,7 9.5,3Z"));
            });

            private static DrawingImage MakeDivider(bool dark) => Draw(dc =>
            {
                var gold = dark ? "#B88355" : "#C58B48";
                dc.DrawGeometry(B(gold), null, G("M0,6 H17 L20,4 23,6 20,8 17,6Z " +
                    "M72,6 H55 L52,4 49,6 52,8 55,6Z M24,6 L36,1 48,6 36,11Z M28,6 L36,3 44,6 36,9Z"));
                dc.DrawGeometry(B(dark ? "#DE8158" : "#C22D22"), null, G("M32,6 L36,3 40,6 36,9Z"));
            });

            private static DrawingImage MakeClouds(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 88, 33));
                var gold = dark ? "#C6814A" : "#C68539";
                dc.DrawGeometry(null, P(gold, 1.15), G("M1,19 H38 C50,19 50,13 44,13 C45,4 28,5 29,14 H15 " +
                    "M33,14 Q35,9 40,13 M23,23 H51 Q62,23 61,18 Q61,15 57,16 C55,10 48,11 48,13 " +
                    "M50,19 H72 M59,13 H66 M33,26 H46"));
                Star(dc, new Point(16, 8), 4, B(gold));
                dc.DrawGeometry(B(dark ? "#EE8250" : "#BD2922"), null, G("M73,18 L79,12 85,18 79,24Z M76,18 L79,15 82,18 79,21Z"));
            });

            internal static DrawingImage Market(bool dark, bool compact = false)
            {
                var bounds = compact ? new Rect(110, 0, 340, 88) : new Rect(0, 0, 560, 88);
                var scene = Draw(dc =>
                {
                    dc.PushClip(new RectangleGeometry(bounds));
                    DrawStreet(dc, dark, compact);
                    dc.Pop();
                });
                var edge = new LinearGradientBrush { StartPoint = new Point(), EndPoint = new Point(1, 0) };
                edge.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
                edge.GradientStops.Add(new GradientStop(Colors.Black, .12));
                edge.GradientStops.Add(new GradientStop(Colors.Black, .88));
                edge.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
                return Draw(dc =>
                {
                    dc.DrawRectangle(Brushes.Transparent, null, bounds);
                    dc.PushOpacityMask(edge);
                    dc.DrawImage(scene, bounds);
                    dc.Pop();
                });
            }

            private static void DrawStreet(DrawingContext dc, bool dark, bool compact)
            {
                var gold = dark ? "#FFCA76" : "#FFE38B";
                dc.DrawEllipse(Glow(dark ? "#BBE44F26" : "#F4FFAB39"), null, new Point(280, 74), 278, 71);
                if (compact)
                {
                    Firework(dc, 191, 30, 31, gold);
                    Firework(dc, 369, 29, 30, gold);
                }
                else
                {
                    Firework(dc, 147, 37, 42, gold);
                    Firework(dc, 396, 27, 28, dark ? "#FA8B68" : "#FFC178");
                    Firework(dc, 454, 40, 43, gold);
                    Firework(dc, 83, 26, 22, dark ? "#FA8B68" : "#FFC178");
                }
                foreach (var point in new[] { new Point(174, 12), new Point(201, 28), new Point(119, 16),
                    new Point(235, 13), new Point(325, 18), new Point(362, 34), new Point(505, 19) })
                    Star(dc, point, 3, B(gold));

                var lampGlow = Glow(dark ? "#BFEE5427" : "#94FFB932");
                var shop = Shop(dark);
                for (var side = 0; side < 2; side++)
                {
                    dc.PushTransform(new MatrixTransform(side == 0 ? 1 : -1, 0, 0, 1, side * 560, 0));
                    dc.DrawGeometry(B(dark ? "#663042" : "#B83820"), null, G("M6,62 H48 L71,51 76,54 84,51 96,59 " +
                        "L121,54 143,62 172,40 178,42 192,55 210,49 234,57 280,47 V88 H6Z"));
                    foreach (var (x, y, w) in new[] { (19, 60, 70), (65, 48, 84), (130, 58, 58),
                        (165, 44, 80), (208, 60, 58), (100, 65, 80) })
                        dc.DrawImage(shop, new Rect(x, y, w, w * .55));
                    dc.DrawGeometry(B(dark ? "#421528" : "#831424"), P("#DC7934", .85),
                        G("M0,79 C60,78 123,88 169,80 L209,77 245,79 280,71 V90 H0Z"));
                    // A strand of individual lamps sags between the street and the tower.
                    dc.DrawGeometry(null, P("#F8B761", .85), G("M0,8 Q123,90 252,32 M24,6 Q77,37 108,27"));
                    for (var i = 0; i < 14; i++)
                    {
                        var t = (i + .55) / 14;
                        var x = 246 * t + 6 * t * t;
                        var y = 8 + 164 * t - 140 * t * t;
                        var r = i % 3 == 1 ? 5.2 : 3.7;
                        dc.DrawEllipse(lampGlow, null, new Point(x, y + r), r * 3.3, r * 3.3);
                        dc.DrawImage(Lanterns[dark ? 1 : 0], new Rect(x - r, y, 2 * r, 2.85 * r));
                    }
                    for (var i = 0; i < 6; i++)
                    {
                        var t = (i + .5) / 6;
                        dc.DrawEllipse(B(gold), null, new Point(24 + 106 * t - 22 * t * t,
                            6 + 62 * t - 41 * t * t), 1.5, 2);
                    }
                    dc.Pop();
                }
                dc.PushTransform(new ScaleTransform(.94, .92, 280, 88));
                Gate(dc, dark);
                dc.Pop();
            }

            private static DrawingImage Shop(bool dark) => Draw(dc =>
            {
                var roof = dark ? "#1E182B" : "#601928";
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 80, 44));
                dc.DrawRectangle(B(roof), null, new Rect(10, 22, 60, 22));
                dc.DrawRectangle(Gradient("#FFE28C", "#F66524", true), null, new Rect(14, 25, 52, 14));
                dc.DrawGeometry(null, P("#842019", 1.1), G("M14,31 H66 M14,36 H66"));
                for (var i = 0; i < 13; i++)
                    dc.DrawRectangle(B(roof), null, new Rect(15 + i * 4, 24, i % 4 == 0 ? 2.6 : 1, 16));
                dc.DrawGeometry(B(roof), P("#F2A755", 1), G("M2,11 Q12,15 20,5 L19,1 Q40,8 61,1 L60,5 " +
                    "Q68,15 78,11 L73,15 Q74,19 79,18 Q70,26 40,23 Q9,26 1,18 Q6,19 7,15Z"));
                dc.DrawGeometry(null, P("#C66B37", 1.2), G("M7,15 Q40,19 73,15 M15,18 H66 M13,41 H67"));
                dc.DrawRectangle(B("#A32A25"), P("#E1974B", .7), new Rect(30, 18, 20, 6));
                dc.DrawImage(Lanterns[dark ? 1 : 0], new Rect(5, 23, 9, 13));
                dc.DrawImage(Lanterns[dark ? 1 : 0], new Rect(66, 23, 9, 13));
            });

            private static void Gate(DrawingContext dc, bool dark)
            {
                var gold = dark ? "#F6B763" : "#FFDA83";
                var wood = dark ? "#821425" : "#AE111C";
                var roof = Gradient(dark ? "#443343" : "#794037", dark ? "#100F21" : "#41132A", true);
                var lantern = Lanterns[dark ? 1 : 0];
                dc.DrawEllipse(Glow("#CDFF8C28"), null, new Point(280, 67), 93, 62);
                dc.DrawGeometry(Gradient("#FCC052", "#FA4B22", true), null,
                    G("M246,52 H314 V80 L331,88 H229 L246,80Z"));
                dc.DrawGeometry(B(wood), P(gold, .95), G("M235,50 H325 V83 H297 V70 C297,48 263,48 263,70 V83 H235Z"));
                dc.DrawRectangle(Gradient("#FFDB64", "#DE5324", true), null, new Rect(249, 26, 62, 19));
                for (var x = 250; x <= 310; x += 5)
                    dc.DrawRectangle(B(wood), null, new Rect(x, 27, x % 10 == 0 ? 2.5 : 1, 17));
                dc.DrawGeometry(null, P("#A02623", 1.4), G("M250,36 H310 M247,41 H313"));
                // Tiled eaves, gold ridge beams, finials and a lit central entrance.
                dc.DrawGeometry(roof, P(gold, 1.15), G("M231,14 Q241,26 259,15 Q279,11 280,5 Q281,11 301,15 " +
                    "Q319,26 329,14 Q325,22 319,24 L330,26 Q317,33 280,30 Q243,33 230,26 L241,24Z"));
                dc.DrawGeometry(roof, P(gold, 1.3), G("M215,34 Q224,47 249,39 H311 Q336,47 345,34 " +
                    "Q342,43 336,44 L349,48 Q321,58 280,54 Q239,58 211,48 L224,44Z"));
                dc.DrawGeometry(null, P("#E99D4E", .9), G("M240,25 Q280,29 320,25 M220,47 Q280,52 340,47 " +
                    "M245,43 H315 M280,4 V10 M257,60 H303 M242,79 H261 M299,79 H318"));
                for (var i = -6; i <= 6; i++)
                {
                    var x = 280 + i * 4.7;
                    dc.DrawLine(P("#BC7041", .85), new Point(x, 16 + Math.Abs(i) * 1.1), new Point(x + i, 24.5));
                    dc.DrawLine(P("#BC7041", .85), new Point(x, 40), new Point(x + i * 2, 46));
                }
                dc.DrawEllipse(B(gold), null, new Point(280, 6), 1.9, 2.6);
                foreach (var x in new[] { 238, 258, 298, 318 })
                    dc.DrawRectangle(B(wood), P("#FCAB4A", .8), new Rect(x, 55, 4, 27));
                foreach (var x in new[] { 226, 248, 312, 334 })
                {
                    dc.DrawEllipse(Glow("#D8FF7519"), null, new Point(x, 64), 14, 18);
                    dc.DrawImage(lantern, new Rect(x - 6.5, 53, 13, 19));
                }
                dc.DrawGeometry(B(dark ? "#1C1522" : "#741225"), P(gold, 1.1),
                    G("M230,82 H260 L253,88 H225Z M300,82 H330 L335,88 H307Z"));
                // Another row of lit shop fronts seen through the main arch.
                dc.DrawGeometry(B("#9C9D2721"), null, G("M264,68 L273,70 273,75 277,77 H264Z " +
                    "M296,68 L287,70 287,75 283,77 H296Z"));
                dc.DrawGeometry(null, P("#FFE595", 1.5), G("M266,71 V75 M270,72 V75 M294,71 V75 M290,72 V75"));
                dc.DrawGeometry(null, P("#FFDF8A", 1.4), G("M264,81 H296 M260,84 H300 M255,87 H305"));
                dc.DrawImage(SpringArt.Fu(dark), new Rect(267, 35, 26, 26));
            }

            private static void Firework(DrawingContext dc, double x, double y, double size, string color)
            {
                var spark = B(color);
                var trail = new Pen(spark, 1.05);
                dc.DrawEllipse(Glow("#8CFF9A44"), null, new Point(x, y), size, size);
                dc.PushTransform(new TranslateTransform(x, y));
                for (var i = 0; i < 32; i++)
                {
                    var length = size * (i % 2 == 0 ? .95 : .61) * (1 - (i * 7 % 5) * .034);
                    dc.PushTransform(new RotateTransform(i * 11.25 + 5));
                    dc.DrawLine(trail, new Point(0, -length * .21), new Point(0, -length * .75));
                    dc.DrawEllipse(spark, null, new Point(0, -length), 1.05, 1.35);
                    if (i % 4 == 2) dc.DrawEllipse(spark, null, new Point(0, -length - 5), .65, .65);
                    dc.Pop();
                }
                Star(dc, new Point(), 4, B("#FFEDAD"));
                dc.Pop();
            }

            internal static DrawingImage Lion(bool dark) => Draw(dc =>
            {
                dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 100, 100));
                var ink = B("#370D20");
                var gold = B(dark ? "#F7B85B" : "#FFCC56");
                var fur = Gradient(dark ? "#FFEED1" : "#FFFFF3", dark ? "#EFB679" : "#FFD386", true);
                var scarlet = Gradient("#FF5832", "#BE061D", true);
                var line = P("#7E0E19", 2);
                var jade = B("#118584");
                var light = B("#FFF7CD");
                dc.DrawGeometry(fur, line, G("M17,62 Q10,80 26,79 Q19,87 36,86 Q36,94 44,91 L50,99 " +
                    "L56,91 Q64,94 64,86 Q81,87 74,79 Q90,80 83,62Z"));
                dc.DrawGeometry(scarlet, line, G("M9,54 Q3,22 30,15 Q50,4 70,15 Q97,22 91,54 " +
                    "Q88,83 50,85 Q12,83 9,54Z"));
                dc.DrawGeometry(ink, null, G("M23,64 Q50,71 77,64 Q71,82 50,81 Q29,82 23,64Z"));
                dc.DrawGeometry(light, null, G("M28,64 H72 L68,71 59,73 58,70 57,73 H43 L42,70 41,73 32,71Z"));
                dc.DrawGeometry(B("#F03A39"), null, G("M39,80 Q50,73 61,80 Q50,84 39,80Z"));
                dc.DrawEllipse(gold, line, new Point(50, 13), 6, 11);
                dc.DrawEllipse(scarlet, null, new Point(50, 11), 3, 6);
                for (var side = 0; side < 2; side++)
                {
                    dc.PushTransform(new MatrixTransform(side == 0 ? 1 : -1, 0, 0, 1, side * 100, 0));
                    dc.DrawGeometry(scarlet, new Pen(gold, 2), G("M17,37 Q0,38 2,14 Q19,11 23,28Z"));
                    dc.DrawGeometry(jade, new Pen(fur, 2), G("M16,29 Q6,29 7,19 Q17,20 16,29Z"));
                    dc.DrawGeometry(fur, line, G("M17,42 Q3,36 5,51 L1,57 8,60 Q3,70 14,69 L14,76 28,69 27,59Z"));
                    dc.DrawEllipse(scarlet, line, new Point(28, 46), 21, 20);
                    dc.DrawEllipse(gold, null, new Point(28, 45), 18, 18);
                    dc.DrawEllipse(fur, null, new Point(28, 45), 16, 16);
                    dc.DrawEllipse(ink, null, new Point(30, 46), 12.8, 13.5);
                    dc.DrawEllipse(light, null, new Point(33, 41), 4.6, 4.7);
                    dc.DrawEllipse(gold, null, new Point(25, 51), 2, 2);
                    dc.DrawGeometry(fur, line, G("M6,35 Q3,27 11,25 Q9,16 19,18 Q23,6 32,15 " +
                        "Q40,9 44,19 L49,30 Q42,36 34,30 Q20,22 6,35Z"));
                    dc.DrawGeometry(null, P("#DE241A", 3.1), G("M12,27 Q23,16 39,26 Q44,28 43,23"));
                    dc.DrawGeometry(gold, line, G("M22,63 Q30,66 41,55 L50,55 50,66 Q42,71 34,66 Q17,75 18,63Z"));
                    dc.DrawEllipse(scarlet, null, new Point(15, 59), 4, 4);
                    dc.Pop();
                }
                dc.DrawEllipse(gold, line, new Point(50, 24), 11.5, 12);
                dc.DrawEllipse(jade, null, new Point(50, 24), 8, 8);
                dc.DrawGeometry(light, null, G("M50,17 L56,24 50,31 44,24Z"));
                dc.DrawEllipse(scarlet, line, new Point(50, 55), 13.5, 9);
                dc.DrawEllipse(ink, null, new Point(44, 57), 4, 2.6);
                dc.DrawEllipse(ink, null, new Point(56, 57), 4, 2.6);
                dc.DrawEllipse(gold, null, new Point(50, 51), 5, 2.4);
            });
        }
    }
}
