using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WechatDuokai.App;
using WechatDuokai.Core;
using WechatDuokai.Installer;

namespace WechatDuokai.Tests
{
    internal static class ThemeRegressionTests
    {
        private const BindingFlags StaticInternal = BindingFlags.Static | BindingFlags.NonPublic;

        internal static void SharedThemeRoundTrip()
        {
            var directory = Path.Combine(Path.GetTempPath(), "wechat-duokai-halloween-" + Guid.NewGuid().ToString("N"));
            try
            {
                foreach (var anchor in new[] { typeof(MainWindow), typeof(InstallWindow), Program.LoadCleanupWindowType() })
                {
                    var manager = anchor.Assembly.GetType("WechatDuokai.Presentation.ThemeManager", true);
                    var preference = anchor.Assembly.GetType("WechatDuokai.Presentation.AppThemePreference", true);
                    foreach (var name in new[] { "System", "Light", "Dark", "Halloween", "HalloweenLight",
                        "HalloweenSystem", "ChristmasSystem", "Christmas", "ChristmasLight", "NewYearSystem", "NewYear", "NewYearLight",
                        "SpringFestivalSystem", "SpringFestivalLight", "SpringFestival" })
                    {
                        manager.GetMethod("SavePreferenceToDirectory", StaticInternal).Invoke(null,
                            new[] { (object)directory, Enum.Parse(preference, name) });
                        var saved = manager.GetMethod("LoadPreferenceFromDirectory", StaticInternal).Invoke(null, new object[] { directory });
                        Assert(saved.ToString() == name, "Saved theme did not survive a fresh read: " + name);
                    }
                    Program.BootstrapWpf(anchor, "Halloween");
                    Assert(manager.GetProperty("Current", StaticInternal).GetValue(null).ToString() == "Halloween" &&
                           manager.GetProperty("Preference", StaticInternal).GetValue(null).ToString() == "Halloween" &&
                           (bool)manager.GetProperty("IsDark", StaticInternal).GetValue(null), "Seasonal theme state lost its identity.");
                    Assert((Visibility)Application.Current.Resources["SeasonalDecorationVisibility"] == Visibility.Visible,
                        "Halloween decoration was not enabled.");
                    var parse = manager.GetMethod("ParseForcedTheme", StaticInternal);
                    Assert(parse.Invoke(null, new object[] { new[] { "--theme=HaLlOwEeN" } }).ToString() == "Halloween",
                        "Installer theme argument was not recognized.");
                    foreach (var argument in new[] { "--theme=notreallydark", "--theme=3", "--theme=unknown" })
                        Assert(parse.Invoke(null, new object[] { new[] { argument } }) == null, "Invalid theme argument was accepted.");
                    var text = Program.GetLuminance(Program.GetThemeColor("TextBrush"));
                    var surface = Program.GetLuminance(Program.GetThemeColor("SurfaceRaisedBrush"));
                    var accent = Program.GetLuminance(Program.GetThemeColor("AccentBrush"));
                    var accentText = Program.GetLuminance(Program.GetThemeColor("AccentTextBrush"));
                    Assert((text + 0.05) / (surface + 0.05) >= 7 && (accent + 0.05) / (accentText + 0.05) >= 4.5,
                        "Halloween foregrounds do not meet the readable contrast target.");
                    Assert(Program.GetLuminance(Program.GetThemeColor("WeChatIconSurfaceBrush")) < 0.05 &&
                           Program.GetLuminance(Program.GetThemeColor("WeComIconSurfaceBrush")) < 0.05,
                        "Halloween icon surfaces are too bright.");
                    Program.BootstrapWpf(anchor, "Light");
                    Assert((Visibility)Application.Current.Resources["SeasonalDecorationVisibility"] == Visibility.Collapsed,
                        "Seasonal decorations leaked into another theme.");
                }
                Assert(ApplicationUpdateService.NormalizeThemeName("HALLOWEEN") == "halloween" &&
                       ApplicationUpdateService.NormalizeThemeName("dark --unexpected") == "light",
                    "Updater theme handoff did not preserve the allowlisted seasonal identity.");
            }
            finally
            {
                Program.DeleteTestDirectoryWithRetries(directory);
                Program.BootstrapWpf(typeof(MainWindow), "Light");
            }
        }

        internal static void HalloweenDayPalette()
        {
            try
            {
                foreach (var anchor in new[] { typeof(MainWindow), typeof(InstallWindow), Program.LoadCleanupWindowType() })
                {
                    Program.BootstrapWpf(anchor, "HalloweenLight");
                    var manager = anchor.Assembly.GetType("WechatDuokai.Presentation.ThemeManager", true);
                    Assert(!(bool)manager.GetProperty("IsDark", StaticInternal).GetValue(null) &&
                           (bool)manager.GetProperty("IsHalloween", StaticInternal).GetValue(null),
                        "Halloween day mode must retain its seasonal identity and use light window chrome.");
                    var surface = Program.GetLuminance(Program.GetThemeColor("SurfaceRaisedBrush"));
                    var text = Program.GetLuminance(Program.GetThemeColor("TextBrush"));
                    var accent = Program.GetLuminance(Program.GetThemeColor("AccentBrush"));
                    var accentText = Program.GetLuminance(Program.GetThemeColor("AccentTextBrush"));
                    Assert(surface >= 0.85 && (surface + 0.05) / (text + 0.05) >= 7 &&
                           (accentText + 0.05) / (accent + 0.05) >= 4.5,
                        "Halloween day palette is not light or its primary text lacks contrast.");
                    Assert((Visibility)Application.Current.Resources["SeasonalDecorationVisibility"] == Visibility.Visible,
                        "Halloween day decorations disappeared.");
                    var parsed = manager.GetMethod("ParseForcedTheme", StaticInternal).Invoke(null,
                        new object[] { new[] { "--theme=HALLOWEENLIGHT" } });
                    Assert(parsed.ToString() == "HalloweenLight", "Halloween day argument was lost.");
                    var toggle = manager.GetMethod("Toggle", StaticInternal);
                    Assert(toggle.Invoke(null, new object[] { false }).ToString() == "Halloween" &&
                           toggle.Invoke(null, new object[] { false }).ToString() == "HalloweenLight",
                        "Seasonal day/night toggling switched to an unrelated theme.");
                }
                Assert(ApplicationUpdateService.NormalizeThemeName("HALLOWEENLIGHT") == "halloweenlight" &&
                       ApplicationUpdateService.NormalizeThemeName("halloweenlight --unexpected") == "light",
                    "Updater does not preserve the exact allowlisted day identity.");
                Program.BootstrapWpf(typeof(MainWindow), "HalloweenLight");
                var window = new MainWindow();
                try
                {
                Assert(window.LightThemeRadio.IsChecked == true && window.HalloweenThemeRadio.IsChecked == true &&
                       window.ThemeLabel.Text == "万圣节",
                        "Halloween day selection or header identity is incorrect.");
                }
                finally { window.Close(); }
            }
            finally { Program.BootstrapWpf(typeof(MainWindow), "Light"); }
        }

        internal static void SeasonalArtworkRoundTrip()
        {
            try
            {
                foreach (var anchor in new[] { typeof(MainWindow), typeof(InstallWindow), Program.LoadCleanupWindowType() })
                {
                    Program.BootstrapWpf(anchor, "Light");
                    var classicLogo = Application.Current.Resources["ProductLogoImage"];
                    var classicIcon = Application.Current.Resources["ProductWindowIcon"];
                    var window = (Window)Activator.CreateInstance(anchor);
                    try
                    {
                        ShowOffscreen(window);
                        foreach (var theme in new[] { "Halloween", "HalloweenLight", "ChristmasLight", "Christmas",
                            "NewYear", "SpringFestival", "SpringFestivalLight", "NewYearLight", "SpringFestivalLight",
                            "HalloweenLight", "Dark", "Light", "ChristmasLight", "NewYearLight", "SpringFestivalLight", "Light" })
                        {
                            Program.BootstrapWpf(anchor, theme);
                            FlushLayout(window);
                            var winter = theme.StartsWith("Christmas", StringComparison.Ordinal);
                            var newYear = theme.StartsWith("NewYear", StringComparison.Ordinal);
                            var spring = theme.StartsWith("SpringFestival", StringComparison.Ordinal);
                            var holiday = spring || winter || newYear || theme.StartsWith("Halloween", StringComparison.Ordinal);
                            var resources = Application.Current.Resources;
                            var logo = (Image)window.FindName(window is MainWindow ? "BrandLogo" : "HeaderLogo");
                            var scene = (FrameworkElement)window.FindName("HolidayScene");
                            Assert(ReferenceEquals(logo.Source, resources["ProductLogoImage"]) &&
                                   ReferenceEquals(window.Icon, resources["ProductWindowIcon"]),
                                "Header and native window icon diverged from the active theme: " + anchor.Name + "/" + theme);
                            Assert(scene != null && !scene.IsHitTestVisible && !scene.Focusable &&
                                   Panel.GetZIndex(scene) == (spring ? -1 : 20) &&
                                   scene.Visibility == (holiday ? Visibility.Visible : Visibility.Collapsed),
                                "Seasonal scene intercepted input or leaked into another theme.");
                            var expectedFamily = spring ? "SpringFestival" : newYear ? "NewYear" :
                                winter ? "Christmas" : holiday ? "Halloween" : "Default";
                            var renderedFamily = scene.GetType().GetProperty("FamilyName", BindingFlags.Instance | BindingFlags.NonPublic);
                            Assert((string)renderedFamily.GetValue(scene) == expectedFamily,
                                "Seasonal scene was stale after switching to " + theme);
                            if (holiday)
                            {
                                Assert(logo.Source is DrawingImage && logo.Source.IsFrozen &&
                                       window.Icon is BitmapSource && window.Icon.IsFrozen,
                                    "Seasonal artwork must be embedded, immutable vector/bitmap resources.");
                                foreach (var key in new[] { "WindowCanvasBrush", "CardBackgroundBrush", "RaisedCardBackgroundBrush", "CardBorderBrush", "PrimaryFillBrush" })
                                    Assert(resources[key] is LinearGradientBrush brush && brush.IsFrozen,
                                        "Seasonal material is missing or mutable: " + key);
                                Assert(resources["SeasonalTraceBrush"] is DrawingBrush trace && trace.IsFrozen &&
                                       resources["HalloweenPreviewImage"] is DrawingImage &&
                                       resources["ChristmasPreviewImage"] is DrawingImage &&
                                       resources["NewYearPreviewImage"] is DrawingImage &&
                                       resources["SpringFestivalPreviewImage"] is DrawingImage &&
                                       !ReferenceEquals(resources["NewYearPreviewImage"], resources["SpringFestivalPreviewImage"]) &&
                                       resources["DefaultPreviewImage"] is DrawingImage,
                                    "Seasonal borders or preview cards are not using the embedded artwork.");
                                var foreground = Program.GetLuminance(Program.GetThemeColor("AccentTextBrush"));
                                foreach (var stop in ((LinearGradientBrush)resources["PrimaryFillBrush"]).GradientStops)
                                {
                                    var background = Program.GetLuminance(stop.Color);
                                    Assert((Math.Max(background, foreground) + 0.05) / (Math.Min(background, foreground) + 0.05) >= 4.5,
                                        "A seasonal primary gradient endpoint makes its label unreadable: " + theme);
                                }
                            }
                            else
                            {
                                Assert(ReferenceEquals(logo.Source, classicLogo) && ReferenceEquals(window.Icon, classicIcon) &&
                                       ReferenceEquals(resources["PrimaryFillBrush"], resources["AccentBrush"]) &&
                                       ReferenceEquals(resources["WindowCanvasBrush"], resources["WindowBackgroundBrush"]) &&
                                       ReferenceEquals(resources["CardBorderBrush"], resources["BorderBrush"]) &&
                                       ((Thickness)resources["SeasonalCardThickness"]).Left == 1 &&
                                       (double)resources["ProductLogoSize"] == 42,
                                    "Leaving a seasonal theme did not restore the original product identity and materials.");
                            }
                            CheckNativeIcon(window, holiday, winter, newYear || spring);
                            if (window is MainWindow main)
                            {
                                Assert(main.CountEnvelope.IsVisible == spring &&
                                    ReferenceEquals(main.TargetCountBox.Foreground, resources[spring ? "CountTitleBrush" : "TextBrush"]) &&
                                    ReferenceEquals(main.CountSaveHint.Foreground, resources[spring ? "CountStatusBrush" : "StatusAccentBrush"]),
                                    "Red packet decoration or text colors leaked across theme changes: " + theme);
                            }
                        }
                    }
                    finally { window.Close(); }
                }
            }
            finally { Program.BootstrapWpf(typeof(MainWindow), "Light"); }
        }

        internal static void SpringStreetAndGreeting()
        {
            try
            {
                foreach (var theme in new[] { "SpringFestivalLight", "SpringFestival" })
                {
                    Program.BootstrapWpf(typeof(MainWindow), theme);
                    var window = new MainWindow();
                    try
                    {
                        ShowOffscreen(window);
                        foreach (var size in new[] { new Size(901, 513), new Size(1280, 720), new Size(3440, 1392) })
                        {
                            window.Width = size.Width;
                            window.Height = size.Height;
                            window.FooterStatus.Text = string.Empty;
                            FlushLayout(window);
                            var greeting = window.SpringGreeting;
                            Assert(greeting.IsVisible && !greeting.IsHitTestVisible && greeting.ActualWidth >= 240 &&
                                greeting.ActualWidth <= ((FrameworkElement)greeting.Parent).ActualWidth &&
                                ReferenceEquals(window.BrandTitle.Foreground, Application.Current.Resources["HeaderTitleBrush"]),
                                "Spring greeting or street title is missing or clipped: " + theme + "/" + size);
                            window.FooterStatus.Text = "设置未保存";
                            FlushLayout(window);
                            Assert(!greeting.IsVisible && window.FooterStatus.IsVisible && window.FooterStatus.Text == "设置未保存",
                                "Spring greeting covered an application status.");
                        }
                        window.FooterStatus.Text = string.Empty;
                        Program.BootstrapWpf(typeof(MainWindow), "NewYearLight");
                        FlushLayout(window);
                        Assert(!window.SpringGreeting.IsVisible &&
                            ReferenceEquals(window.BrandTitle.Foreground, Application.Current.Resources["TextBrush"]),
                            "Spring greeting or header colors leaked into New Year.");
                    }
                    finally { window.Close(); }
                }
            }
            finally { Program.BootstrapWpf(typeof(MainWindow), "Light"); }
        }

        internal static void SeasonalLayoutMatrix()
        {
            try
            {
                foreach (var theme in new[] { "Halloween", "HalloweenLight", "Christmas", "ChristmasLight",
                    "NewYear", "NewYearLight", "SpringFestival", "SpringFestivalLight" })
                {
                    Program.BootstrapWpf(typeof(MainWindow), theme);
                    var window = new MainWindow();
                    try
                    {
                        ShowOffscreen(window);
                        foreach (var size in new[] { new Size(901, 513), new Size(1280, 720), new Size(1920, 1080), new Size(3440, 1392) })
                        {
                            window.Width = size.Width; window.Height = size.Height;
                            foreach (var section in new[] { -1, 0, 1, 2, 3 })
                            {
                                window.SetSettingsViewVisible(section >= 0);
                                if (section >= 0) window.SetSettingsSection((MainWindow.SettingsSection)section);
                                FlushLayout(window);
                                CheckRenderedButtonLabels(window);
                                CheckButtonBounds(window);
                                var scene = (FrameworkElement)window.FindName("HolidayScene");
                                var root = (FrameworkElement)window.FindName("ScaledRoot");
                                Assert(Math.Abs(scene.ActualWidth - root.ActualWidth) < 0.1 &&
                                       Math.Abs(scene.ActualHeight - root.ActualHeight) < 0.1 && !scene.IsHitTestVisible && !scene.Focusable,
                                    "Decoration does not follow the scaled surface or can steal input.");
                            }
                            window.SetSettingsViewVisible(false);
                            FlushLayout(window);
                            var newYear = theme.StartsWith("NewYear", StringComparison.Ordinal);
                            Assert(window.PlumSprig.IsVisible == newYear, "Plum branch visibility leaked between themes.");
                            if (newYear)
                            {
                                var branch = window.PlumSprig;
                                Assert(!branch.IsHitTestVisible && branch.Source is DrawingImage && branch.Source.IsFrozen &&
                                    branch.TranslatePoint(new Point(0, branch.ActualHeight), window.CountPanel).Y + 3 <=
                                    window.CountSectionHeader.TranslatePoint(new Point(), window.CountPanel).Y,
                                    "Plum branch crowds the target heading at " + size);
                            }
                            var spring = theme.StartsWith("SpringFestival", StringComparison.Ordinal);
                            if (spring)
                            {
                                var flap = window.CountEnvelope;
                                Assert(flap.IsVisible && !flap.IsHitTestVisible &&
                                    flap.TranslatePoint(new Point(0, flap.ActualHeight), window.CountPanel).Y + 3 <=
                                    window.CountSectionHeader.TranslatePoint(new Point(), window.CountPanel).Y,
                                    "Envelope seal crowds the target heading at " + size);
                            }
                            if (spring || newYear || theme.StartsWith("Christmas", StringComparison.Ordinal))
                            {
                                var image = window.SeasonalFooter;
                                var hint = window.CountSaveHint;
                                Assert(image.IsVisible && !image.IsHitTestVisible && image.Source != null &&
                                    image.TranslatePoint(new Point(), window.CountPanel).Y >=
                                    hint.TranslatePoint(new Point(0, hint.ActualHeight), window.CountPanel).Y,
                                    "Seasonal decoration overlaps the saved-count hint.");
                            }
                            foreach (var name in new[] { "QQButton", "WeChatButton", "WeComButton" })
                            {
                                var button = (Button)window.FindName(name);
                                var glyph = button.Template.FindName("SeasonalActionGlyph", button) as Image;
                                Assert(glyph != null && glyph.IsVisible && !glyph.IsHitTestVisible,
                                    "A seasonal launch action lost its passive seasonal glyph.");
                            }
                        }
                    }
                    finally { window.Close(); }
                }
            }
            finally { Program.BootstrapWpf(typeof(MainWindow), "Light"); }
        }

        private static void ShowOffscreen(Window window)
        {
            window.ShowInTaskbar = false;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -10000; window.Top = -10000;
            window.Show();
            FlushLayout(window);
        }

        private static void FlushLayout(Window window)
        {
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            window.UpdateLayout();
        }

        internal static void CheckButtonBounds(DependencyObject root)
        {
            if (root is Button button && button.IsVisible && button.Content is string content)
            {
                var label = FindLabel(button, content);
                Assert(label != null, "A visible action has no rendered label: " + content);
                var bounds = label.TransformToAncestor(button).TransformBounds(new Rect(label.RenderSize));
                var available = new Rect(button.RenderSize);
                available.Inflate(0.5, 0.5);
                Assert(available.Contains(bounds), "Button text escapes its control: " + content);
                var expectedText = new FormattedText(content, CultureInfo.CurrentCulture, label.FlowDirection,
                    new Typeface(label.FontFamily, label.FontStyle, label.FontWeight, label.FontStretch),
                    label.FontSize, label.Foreground, VisualTreeHelper.GetDpi(label).PixelsPerDip);
                Assert(label.ActualWidth + 1 >= expectedText.WidthIncludingTrailingWhitespace,
                    "Button label is clipped by its padding: " + content + "; rendered=" + label.ActualWidth +
                    "; required=" + expectedText.WidthIncludingTrailingWhitespace);
            }
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
                CheckButtonBounds(VisualTreeHelper.GetChild(root, index));
        }

        private static void CheckNativeIcon(Window window, bool holiday, bool winter, bool redAndGold)
        {
            // Read the actual HICON supplied to the native window, not just Window.Icon.
            var handle = SendMessage(new WindowInteropHelper(window).Handle, 0x007F, new IntPtr(1), IntPtr.Zero);
            Assert(handle != IntPtr.Zero, "The active native window has no large icon.");
            using (var borrowed = System.Drawing.Icon.FromHandle(handle))
            using (var icon = (System.Drawing.Icon)borrowed.Clone())
            using (var bitmap = icon.ToBitmap())
            {
                var first = 0; var second = 0;
                for (var y = 0; y < bitmap.Height; y++)
                    for (var x = 0; x < bitmap.Width; x++)
                    {
                        var pixel = bitmap.GetPixel(x, y);
                        if (pixel.A < 32) continue;
                        if (redAndGold)
                        {
                            if (pixel.R >= pixel.G + 38 && pixel.G < 125) first++;
                            if (pixel.R >= pixel.G + 14 && pixel.G >= pixel.B + 30 && pixel.G >= 125) second++;
                        }
                        else if (winter)
                        {
                            if (pixel.R >= pixel.G + 38 && pixel.R >= pixel.B + 36) first++;
                            if (pixel.G >= pixel.R + 20 && pixel.G >= pixel.B + 10) second++;
                        }
                        else if (holiday)
                        {
                            if (pixel.R >= pixel.G + 16 && pixel.G >= pixel.B + 10) first++;
                            if (pixel.B >= pixel.R + 8 && pixel.R >= pixel.G + 5) second++;
                        }
                        else
                        {
                            if (pixel.G >= pixel.R + 18 && pixel.G >= pixel.B + 10) first++;
                            if (pixel.B >= pixel.R + 18 && pixel.B >= pixel.G + 18) second++;
                        }
                    }
                Assert(first >= 8 && second >= 8, "The active native window icon retained colors from another theme.");
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        internal static void BoundedLocalState()
        {
            var directory = Path.Combine(Path.GetTempPath(), "wechat-duokai-bounded-state-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var marker = Path.Combine(directory, ApplicationStorage.DataMarkerName);
            var themeFile = Path.Combine(directory, "theme.ini");
            try
            {
                File.WriteAllText(marker, ApplicationStorage.DataMarkerValue);
                var settings = Path.Combine(directory, "settings.ini");
                File.WriteAllText(settings, new string('x', 65537));
                File.WriteAllText(settings + ".bak", "TargetInstanceCount=4");
                Assert(UserPreferences.LoadTargetCount(directory) == 2, "Oversized settings read from a stale backup.");
                File.WriteAllText(Path.Combine(directory, UpdateCheckSchedule.StateFileName), new string('x', 65537));
                Assert(UpdateCheckSchedule.Load(directory).ConsecutiveFailures == 0, "Oversized update state did not fail safely.");
                foreach (var anchor in new[] { typeof(MainWindow), typeof(InstallWindow), Program.LoadCleanupWindowType() })
                {
                    var manager = anchor.Assembly.GetType("WechatDuokai.Presentation.ThemeManager", true);
                    var preference = anchor.Assembly.GetType("WechatDuokai.Presentation.AppThemePreference", true);
                    File.WriteAllText(themeFile, new string('x', 65));
                    Assert(manager.GetMethod("LoadPreferenceFromDirectory", StaticInternal).Invoke(null, new object[] { directory }).ToString() == "System",
                        "Oversized theme preference did not fall back to the system.");
                    File.WriteAllText(themeFile, "Dark");
                    using (var locked = new FileStream(themeFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        var saved = (bool)manager.GetMethod("TrySavePreferenceToDirectory", StaticInternal).Invoke(null,
                            new[] { (object)directory, Enum.Parse(preference, "Halloween") });
                        Assert(!saved, "Theme write failure was reported as a successful save.");
                    }
                    Assert(File.ReadAllText(themeFile) == "Dark", "Failed theme save destroyed the previous preference.");
                }
                File.WriteAllText(marker, new string('x', 129));
                Assert(!ApplicationStorage.HasValidMarker(directory), "Oversized data marker was accepted.");
                var cleanupPlan = typeof(InstallerEngine).Assembly.GetType("WechatDuokai.Installer.CleanupPlan", true);
                try
                {
                    cleanupPlan.GetMethod("Read").Invoke(null, new object[] { settings });
                    throw new Exception("Oversized cleanup plan was accepted.");
                }
                catch (TargetInvocationException exception) when (exception.InnerException is InvalidDataException) { }
            }
            finally { Program.DeleteTestDirectoryWithRetries(directory); }
        }

        internal static void FamilyModes()
        {
            var manager = typeof(MainWindow).Assembly.GetType("WechatDuokai.Presentation.ThemeManager", true);
            var resolve = manager.GetMethod("ResolveForWindows", StaticInternal);
            var path = Path.Combine(UserPreferences.DataDirectory, "theme.ini");
            var backup = File.Exists(path) ? File.ReadAllBytes(path) : null;
            Program.BootstrapWpf(typeof(MainWindow), "Dark");
            var window = new MainWindow();
            try
            {
                ShowOffscreen(window);
                window.SetSettingsViewVisible(true, MainWindow.SettingsSection.Themes);
                var families = new[] { window.DefaultThemeRadio, window.HalloweenThemeRadio, window.ChristmasThemeRadio,
                    window.NewYearThemeRadio, window.SpringFestivalThemeRadio };
                var modes = new[] { window.SystemModeRadio, window.LightThemeRadio, window.DarkThemeRadio };
                string[,] keys = { { "System", "Light", "Dark" }, { "HalloweenSystem", "HalloweenLight", "Halloween" },
                    { "ChristmasSystem", "ChristmasLight", "Christmas" }, { "NewYearSystem", "NewYearLight", "NewYear" },
                    { "SpringFestivalSystem", "SpringFestivalLight", "SpringFestival" } };
                for (var mode = 0; mode < 3; mode++)
                {
                    modes[mode].IsChecked = true;
                var preview = window.SpringFestivalPreview.Source;
                    for (var family = 0; family < families.Length; family++)
                    {
                        families[family].IsChecked = true;
                        FlushLayout(window);
                        Assert(ReferenceEquals(window.SpringFestivalPreview.Source, preview),
                            "Selecting another family changed the common preview brightness.");
                        Assert(modes[mode].IsChecked == true && families[family].IsChecked == true &&
                            window.ThemeCards.Children.Count == families.Length, "Family and tone are not independent.");
                        var saved = manager.GetMethod("LoadPreferenceFromDirectory", StaticInternal)
                            .Invoke(null, new object[] { UserPreferences.DataDirectory });
                        Assert(saved.ToString() == keys[family, mode], "Wrong theme preference saved: " + saved);
                        foreach (var dark in new[] { false, true })
                        {
                            var resolved = resolve.Invoke(null, new object[] { saved, dark });
                            var expected = mode == 0 ? (dark ? 2 : 1) : mode;
                            Assert(resolved.ToString() == keys[family, expected], "System switch changed the theme family.");
                        }
                    }
                }
                window.LightThemeRadio.IsChecked = true;
                var dayPreview = window.SpringFestivalPreview.Source;
                Assert(window.SpringFestivalThemeRadio.IsChecked == true && window.ThemeLabel.Text == "春节",
                    "Tone change reset the family.");
                window.DarkThemeRadio.IsChecked = true;
                Assert(!ReferenceEquals(dayPreview, window.SpringFestivalPreview.Source), "Day/night preview is stale.");
                window.NewYearThemeRadio.IsChecked = true;
                Assert(window.ThemeLabel.Text == "元旦" && window.DarkThemeRadio.IsChecked == true,
                    "Switching from Spring Festival to New Year changed the tone.");
            }
            finally
            {
                window.Close();
                if (backup != null) File.WriteAllBytes(path, backup);
                else File.Delete(path);
                Program.BootstrapWpf(typeof(MainWindow), "Light");
            }
        }

        internal static void ChristmasPalette() => SeasonalPalette("Christmas");
        internal static void NewYearPalette() => SeasonalPalette("NewYear");
        internal static void SpringFestivalPalette() => SeasonalPalette("SpringFestival");

        private static void SeasonalPalette(string family)
        {
            try
            {
                foreach (var anchor in new[] { typeof(MainWindow), typeof(InstallWindow), Program.LoadCleanupWindowType() })
                {
                    var manager = anchor.Assembly.GetType("WechatDuokai.Presentation.ThemeManager", true);
                    foreach (var name in new[] { family, family + "Light" })
                    {
                        var dark = name == family;
                        Program.BootstrapWpf(anchor, name);
                        var normalized = ApplicationUpdateService.NormalizeThemeName(name.ToUpperInvariant());
                        var parsed = manager.GetMethod("ParseForcedTheme", StaticInternal)
                            .Invoke(null, new object[] { new[] { "--theme=" + normalized } });
                        Assert(parsed.ToString() == name && manager.GetProperty("Family", StaticInternal).GetValue(null).ToString() == family &&
                               (bool)manager.GetProperty("IsDark", StaticInternal).GetValue(null) == dark,
                            family + " identity was lost during handoff.");
                        Assert(ApplicationUpdateService.NormalizeThemeName(name + " --other") == "light",
                            "Only exact theme names are allowed.");
                        foreach (var pair in new[] { ("TextBrush", "SurfaceBrush", 7.0),
                            ("TextSecondaryBrush", "SurfaceRaisedBrush", 4.5), ("AccentTextBrush", "AccentBrush", 4.5) })
                        {
                            var a = Program.GetLuminance(Program.GetThemeColor(pair.Item1));
                            var b = Program.GetLuminance(Program.GetThemeColor(pair.Item2));
                            Assert((Math.Max(a,b)+.05)/(Math.Min(a,b)+.05) >= pair.Item3, "Unreadable " + pair.Item1);
                        }
                        if (family == "SpringFestival")
                        {
                            var resources = Application.Current.Resources;
                            Assert(resources["EnvelopeFlap"] is DrawingImage flap && flap.IsFrozen &&
                                   resources["EnvelopeSeal"] is DrawingImage coin && coin.IsFrozen &&
                                   resources["EnvelopePattern"] is DrawingBrush pattern && pattern.IsFrozen,
                                "The envelope artwork must be immutable.");
                            foreach (var stop in ((LinearGradientBrush)resources["CountSurfaceBrush"]).GradientStops)
                            foreach (var key in new[] { "CountTitleBrush", "CountSubtitleBrush", "CountStatusBrush" })
                            {
                                var ink = Program.GetLuminance(Program.GetThemeColor(key));
                                var fill = Program.GetLuminance(stop.Color);
                                Assert((ink + .05) / (fill + .05) >= 4.5, "Red packet contrast: " + name + "/" + key);
                            }
                        }
                        var toggled = manager.GetMethod("Toggle", StaticInternal).Invoke(null, new object[] { false });
                        Assert(toggled.ToString() == (dark ? family + "Light" : family), "Toggle exited " + family);
                    }
                }
            }
            finally { Program.BootstrapWpf(typeof(MainWindow), "Light"); }
        }

        internal static void ThemePageNavigation()
        {
            Program.BootstrapWpf(typeof(MainWindow), "Halloween");
            var window = new MainWindow { ShowInTaskbar = false, Left = -10000, Top = -10000, WindowStartupLocation = WindowStartupLocation.Manual };
            try
            {
                window.Show();
                window.SetSettingsViewVisible(true);
                window.SetSettingsSection(MainWindow.SettingsSection.Themes);
                Assert(((FrameworkElement)window.FindName("ThemeSettingsPanel")).Visibility == Visibility.Visible &&
                       ((FrameworkElement)window.FindName("GeneralSettingsPanel")).Visibility == Visibility.Collapsed &&
                       ((FrameworkElement)window.FindName("AboutSettingsPanel")).Visibility == Visibility.Collapsed,
                    "The dedicated theme tab did not open through settings navigation.");
                foreach (var size in new[] { new Size(901, 513), new Size(1280, 720), new Size(1920, 1080), new Size(3440, 1392) })
                {
                    window.Width = size.Width; window.Height = size.Height;
                    window.UpdateLayout();
                    var panel = (FrameworkElement)window.FindName("ThemeSettingsPanel");
                    var panelBounds = new Rect(new Point(), panel.RenderSize);
                    Assert(window.ThemeCards.Children.Count == 5, "Each family must have exactly one preview card.");
                    foreach (var mode in new[] { window.SystemModeRadio, window.LightThemeRadio, window.DarkThemeRadio })
                    {
                        var bounds = mode.TransformToAncestor(panel).TransformBounds(new Rect(mode.RenderSize));
                        Assert(mode.IsVisible && mode.ActualWidth >= 60 && panelBounds.Contains(bounds) &&
                            !string.IsNullOrWhiteSpace(AutomationProperties.GetName(mode)), "Appearance option is clipped.");
                    }
                    double lastEdge = 0;
                    foreach (var name in new[] { "DefaultThemeRadio", "HalloweenThemeRadio", "ChristmasThemeRadio",
                        "NewYearThemeRadio", "SpringFestivalThemeRadio" })
                    {
                        var radio = (RadioButton)window.FindName(name);
                        Assert(AutomationProperties.GetName(radio).Length > 0 &&
                               radio.ActualHeight >= 135 && radio.ActualWidth >= 140,
                            "Theme choice is not accessible or is clipped at a supported size: " + name +
                            " " + radio.ActualWidth + "x" + radio.ActualHeight);
                        var bounds = radio.TransformToAncestor(panel).TransformBounds(new Rect(radio.RenderSize));
                        Assert(panelBounds.Contains(bounds) && bounds.Left >= lastEdge, "Theme cards overlap or escape panel: " + name + " " + bounds + " of " + panelBounds + " at " + size);
                        lastEdge = bounds.Right;
                        var content = (Grid)radio.Content;
                        var preview = (Image)content.Children[0];
                        var caption = (TextBlock)content.Children[1];
                        Assert(preview.IsVisible && preview.ActualWidth >= 116 && preview.ActualHeight >= 60 &&
                               preview.Source != null && caption.ActualWidth >= 65 && caption.ActualHeight >= 16,
                            "Theme image or label is clipped at " + size + ": " + name);
                    }
                }
                window.SetSettingsSection(MainWindow.SettingsSection.General);
                Assert(((FrameworkElement)window.FindName("ThemeSettingsPanel")).Visibility == Visibility.Collapsed,
                    "Theme controls remained visible in general settings.");
                window.SetSettingsViewVisible(false);
                window.UpdateLayout();
                var launch = (Button)window.FindName("QQButton");
                var label = FindLabel(launch, Convert.ToString(launch.Content));
                Assert(label != null && ((SolidColorBrush)label.Foreground).Color == ((SolidColorBrush)launch.Foreground).Color,
                    "Rendered button label ignored its theme-specific foreground: label=" + (label == null ? "missing" : label.Foreground.ToString()) +
                    "; button=" + launch.Foreground + "; content=" + launch.Content);
            }
            finally { window.Close(); Program.BootstrapWpf(typeof(MainWindow), "Light"); }
        }

        internal static void ReadyToInstallLayouts()
        {
            foreach (var theme in new[] { "Light", "Dark", "HalloweenLight", "Halloween", "ChristmasLight", "Christmas", "NewYearLight", "NewYear",
                "SpringFestivalLight", "SpringFestival" })
            {
                Program.BootstrapWpf(typeof(MainWindow), theme);
                var main = new MainWindow();
                try
                {
                    ShowOffscreen(main);
                    main.SetSettingsViewVisible(true);
                    main.UpdateNowButton.Content = "立即安装";
                    main.UpdateNowButton.Visibility = Visibility.Visible;
                    main.UpdateProgressBar.Visibility = Visibility.Visible;
                    main.UpdateProgressBar.Value = 100;
                    FlushLayout(main);
                    CheckButtonBounds(main);
                    CheckRenderedButtonLabels(main);
                    var bounds = new Rect(main.GeneralSettingsPanel.RenderSize);
                    foreach (FrameworkElement control in new FrameworkElement[] {
                        main.SettingsReleaseButton, main.CheckUpdateButton, main.UpdateNowButton, main.UpdateProgressBar })
                    {
                        var visual = control.TransformToAncestor(main.GeneralSettingsPanel).TransformBounds(new Rect(control.RenderSize));
                        Assert(control.IsVisible && visual.Width > 0 && bounds.Contains(visual),
                            "An update action was clipped at minimum size: " + control.Name + " " + visual + " of " + bounds);
                    }
                    main.SetSettingsViewVisible(false);
                    main.PresentCounts(new ClientReading(0), new ClientReading(1), new ClientReading(0, 2));
                    FlushLayout(main);
                    CheckButtonBounds(main);
                    foreach (var control in new[] { main.QQSelectButton, main.WeChatSelectButton, main.WeComSelectButton })
                    {
                        Assert(VisualTreeHelper.GetChildrenCount(control) > 0 &&
                               AutomationProperties.GetName(control).Contains("程序位置"),
                            "A location action is missing its rendered or accessible content.");
                    }
                }
                finally { main.Close(); }

                Program.BootstrapWpf(typeof(InstallWindow), theme);
                var setup = new InstallWindow();
                try
                {
                    setup.Width = setup.MinWidth;
                    setup.Height = setup.MinHeight;
                    ShowOffscreen(setup);
                    CheckButtonBounds(setup);
                    typeof(InstallWindow).GetMethod("EnterCompletedState", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(setup, null);
                    FlushLayout(setup);
                    var panel = (FrameworkElement)setup.FindName("CompletionPanel");
                    var label = (FrameworkElement)setup.FindName("CompletionSubtitle");
                    var rect = label.TransformToAncestor(panel).TransformBounds(new Rect(label.RenderSize));
                    Assert(panel.IsVisible && rect.Height > 0 && new Rect(panel.RenderSize).Contains(rect),
                        "The install completion message was clipped: " + theme);
                    CheckButtonBounds(setup);
                }
                finally { setup.Close(); }
            }
            Program.BootstrapWpf(typeof(MainWindow), "Light");
        }

        internal static void HeaderThemeNavigation()
        {
            Program.BootstrapWpf(typeof(MainWindow), "Light");
            var window = new MainWindow();
            try
            {
                ShowOffscreen(window);
                typeof(MainWindow).GetMethod("SetBusy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { false });
                var button = (Button)window.FindName("ThemeButton");
                var settings = (Button)window.FindName("SettingsButton");
                var workspace = (FrameworkElement)window.FindName("WorkspaceGrid");
                var themes = (FrameworkElement)window.FindName("ThemeSettingsPanel");
                var light = (RadioButton)window.FindName("LightThemeRadio");
                var dark = (RadioButton)window.FindName("DarkThemeRadio");
                foreach (var fromSettings in new[] { false, true })
                {
                    if (fromSettings) settings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    FlushLayout(window);
                    Assert(themes.IsVisible && !workspace.IsVisible && settings.IsVisible &&
                           AutomationProperties.GetName(button) == "关闭主题页面，回到主界面",
                        "Header did not open themes with a working return action.");
                    Assert(fromSettings ? dark.IsChecked == true : light.IsChecked == true,
                        "Opening themes changed the active theme.");
                    dark.IsChecked = true;
                    Assert(themes.IsVisible, "Selecting a theme closed the theme page.");
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(workspace.IsVisible && !themes.IsVisible && settings.IsVisible &&
                           AutomationProperties.GetName(settings) == "打开设置界面" && AutomationProperties.GetName(button) == "打开主题页面",
                        "The second header click did not restore the home page.");
                }
            }
            finally { window.Close(); Program.BootstrapWpf(typeof(MainWindow), "Light"); }
        }

        internal static void CloseDuringStartupRecovery()
        {
            using (var policy = new BlockingRecoveryPolicy())
            {
                var window = new MainWindow(new InstanceManager(new WindowsProcessEnvironment(), policy), new ReleaseUpdateChecker())
                    { ShowInTaskbar = false, Left = -10000, Top = -10000, WindowStartupLocation = WindowStartupLocation.Manual };
                try
                {
                    window.Show();
                    Assert(policy.Started.Wait(3000), "Startup recovery did not enter the controlled fixture.");
                    window.Close();
                    policy.Release.Set();
                    Assert(policy.Completed.Wait(3000), "Startup recovery did not finish.");
                    var frame = new DispatcherFrame();
                    window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                    Dispatcher.PushFrame(frame);
                    foreach (var name in new[] { "_refreshTimer", "_automaticUpdateTimer" })
                        Assert(!((DispatcherTimer)typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                            .GetValue(window)).IsEnabled, "Startup continuation revived a closed window's timers.");
                }
                finally { policy.Release.Set(); window.Close(); }
            }
        }

        private sealed class BlockingRecoveryPolicy : IWeComLaunchPolicy, IDisposable
        {
            internal readonly ManualResetEventSlim Started = new ManualResetEventSlim();
            internal readonly ManualResetEventSlim Release = new ManualResetEventSlim();
            internal readonly ManualResetEventSlim Completed = new ManualResetEventSlim();
            public IDisposable BeginLaunchSession(int count) => throw new NotSupportedException();
            public WeComRegistryRecoveryResult RecoverPendingSession()
            {
                Started.Set();
                Release.Wait();
                Completed.Set();
                return WeComRegistryRecoveryResult.NoPendingRecovery;
            }
            public void Dispose() { Started.Dispose(); Release.Dispose(); Completed.Dispose(); }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static TextBlock FindLabel(DependencyObject root, string content)
        {
            if (root is TextBlock text && text.Text == content) return text;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            {
                var label = FindLabel(VisualTreeHelper.GetChild(root, index), content);
                if (label != null) return label;
            }
            return null;
        }

        internal static void CheckRenderedButtonLabels(DependencyObject root)
        {
            if (root is Button button && button.IsVisible && button.Content is string content)
            {
                var label = FindLabel(button, content);
                Assert(label != null && ((SolidColorBrush)label.Foreground).Color == ((SolidColorBrush)button.Foreground).Color,
                    "Rendered secondary-window label differs from its button: " + content + "; actual=" +
                    (label == null ? "missing" : label.Foreground.ToString()) + "; expected=" + button.Foreground);
            }
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
                CheckRenderedButtonLabels(VisualTreeHelper.GetChild(root, index));
        }
    }
}
