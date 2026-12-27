using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media;
using Microsoft.Win32;
using WechatDuokai.IO;

namespace WechatDuokai.Presentation
{
    internal enum AppTheme
    {
        Light,
        Dark,
        Halloween,
        HalloweenLight,
        Christmas,
        ChristmasLight,
        NewYear,
        NewYearLight,
        SpringFestival,
        SpringFestivalLight
    }

    internal enum ThemeFamily { Default, Halloween, Christmas, NewYear, SpringFestival }
    internal enum ThemeTone { System, Light, Dark }

    // These names are also the persisted identifiers used by earlier versions.

    internal enum AppThemePreference
    {
        System,
        Light,
        Dark,
        Halloween,
        HalloweenLight,
        HalloweenSystem,
        Christmas,
        ChristmasLight,
        ChristmasSystem,
        NewYear,
        NewYearLight,
        NewYearSystem,
        SpringFestival,
        SpringFestivalLight,
        SpringFestivalSystem
    }

    internal static class ThemeManager
    {
        private const string MarkerName = ".wechat-duokai-user-data";
        private const string MarkerValue = "wechat-duokai-user-data:b492a149-7644-42ca-b815-a0c11b69d07b";
        private const string ThemeFileName = "theme.ini";

        private static readonly ThemeColors Light = new ThemeColors
        {
            Window = "#F4F7FA",
            WindowTop = "#F4F7FA",
            Surface = "#FFFFFFFF",
            SurfaceRaised = "#F8FAFC",
            SurfaceHover = "#EDF2F5",
            Border = "#E2E8EC",
            BorderStrong = "#C3D1DB",
            Text = "#18242E",
            TextSecondary = "#586B7C",
            TextTertiary = "#667887",
            Accent = "#087F56",
            AccentHover = "#076F4B",
            AccentPressed = "#08583F",
            AccentText = "#FFFFFFFF",
            Green = "#087F56",
            GreenSurface = "#DFF3EA",
            Blue = "#256ABD",
            Warning = "#B66A12",
            Danger = "#BD3543",
            DangerHover = "#AE3A3A",
            DangerSurface = "#FFF1F1",
            Selection = "#DFF3EA",
            WeChatIconSurface = "#E0F7EC",
            WeComIconSurface = "#E8F3FF",
            QqIconSurface = "#E8F3FF",
            Shadow = "#24304B43"
        };

        private static readonly ThemeColors Dark = new ThemeColors
        {
            Window = "#141B21",
            WindowTop = "#141B21",
            Surface = "#1D262E",
            SurfaceRaised = "#202B33",
            SurfaceHover = "#29343F",
            Border = "#323E47",
            BorderStrong = "#475767",
            Text = "#E2E9EE",
            TextSecondary = "#ACBDCA",
            TextTertiary = "#94A6B5",
            Accent = "#216D55",
            AccentHover = "#267860",
            AccentPressed = "#19533F",
            AccentText = "#EAF6F1",
            Green = "#58A081",
            GreenSurface = "#203D35",
            Blue = "#4F83B4",
            Warning = "#B3844D",
            Danger = "#AB424C",
            DangerHover = "#A63642",
            DangerSurface = "#2D1D21",
            Selection = "#1B3029",
            WeChatIconSurface = "#1E362E",
            WeComIconSurface = "#1F3343",
            QqIconSurface = "#1F3343",
            Shadow = "#7A000000"
        };

        private static readonly ThemeColors Halloween = new ThemeColors
        {
            Window = "#17131E", WindowTop = "#1C1725",
            Surface = "#211C2B", SurfaceRaised = "#292333", SurfaceHover = "#352B40",
            Border = "#40364B", BorderStrong = "#62516D",
            Text = "#EEE6DE", TextSecondary = "#BEB0C8", TextTertiary = "#A294AC",
            Accent = "#D39560", AccentHover = "#DDA573", AccentPressed = "#BA7D4B",
            AccentText = "#22170F", Green = "#80AA91", GreenSurface = "#203329",
            Blue = "#90A0CA", Warning = "#D39560",
            Danger = "#CB8389", DangerHover = "#D79196", DangerSurface = "#39232D",
            Selection = "#392B27", WeChatIconSurface = "#23332D",
            WeComIconSurface = "#262F40", QqIconSurface = "#262F40", Shadow = "#75000000"
        };

        private static readonly ThemeColors HalloweenLight = new ThemeColors
        {
            Window = "#FFF7EE", WindowTop = "#FFFBF6", Surface = "#FFFEFC",
            SurfaceRaised = "#FFF7EF", SurfaceHover = "#F8EBDD",
            Border = "#E9D6C3", BorderStrong = "#D5B99C",
            Text = "#322824", TextSecondary = "#746451", TextTertiary = "#826E60",
            Accent = "#A95723", AccentHover = "#934615", AccentPressed = "#7D3A0F", AccentText = "#FFFDF9",
            Green = "#35774E", GreenSurface = "#E9F3E8", Blue = "#7460A2", Warning = "#A95723",
            Danger = "#AD4952", DangerHover = "#963944", DangerSurface = "#FBECEE",
            Selection = "#FCEBDD", WeChatIconSurface = "#E9F4E9",
            WeComIconSurface = "#F0EDF8", QqIconSurface = "#F0EDF8", Shadow = "#203D2C1B"
        };

        private static readonly ThemeColors Christmas = new ThemeColors
        {
            Window = "#101F20", WindowTop = "#152D2C", Surface = "#192B2D",
            SurfaceRaised = "#203637", SurfaceHover = "#2B4646",
            Border = "#344E4C", BorderStrong = "#57726C",
            Text = "#F1ECE0", TextSecondary = "#BECFC9", TextTertiary = "#9EB4AE",
            Accent = "#87C6A7", AccentHover = "#A2D3B9", AccentPressed = "#70B694", AccentText = "#102A22",
            Green = "#86C4A4", GreenSurface = "#1E3D35", Blue = "#9FBFDB", Warning = "#E1BC82",
            Danger = "#AC4458", DangerHover = "#98354B", DangerSurface = "#422B34",
            Selection = "#24443C", WeChatIconSurface = "#1E3931", WeComIconSurface = "#243B45",
            QqIconSurface = "#253943", Shadow = "#7006090B"
        };

        private static readonly ThemeColors ChristmasLight = new ThemeColors
        {
            Window = "#F1F6F2", WindowTop = "#E4F0EC", Surface = "#FFFEFA",
            SurfaceRaised = "#F6F8F3", SurfaceHover = "#E7F1EA",
            Border = "#D8E4DB", BorderStrong = "#AEC7BB",
            Text = "#19332D", TextSecondary = "#4D695F", TextTertiary = "#5E766D",
            Accent = "#17654E", AccentHover = "#0E563F", AccentPressed = "#0A4436", AccentText = "#FFFEF9",
            Green = "#116A4D", GreenSurface = "#E3F2E9", Blue = "#376D89", Warning = "#995A18",
            Danger = "#A33148", DangerHover = "#8A253A", DangerSurface = "#F9E7E9",
            Selection = "#DFEFE5", WeChatIconSurface = "#E1F4E9", WeComIconSurface = "#E5F1F7",
            QqIconSurface = "#E5F1F7", Shadow = "#1C183F31"
        };

        private static readonly ThemeColors NewYear = new ThemeColors
        {
            Window = "#21151A", WindowTop = "#331C23", Surface = "#302025",
            SurfaceRaised = "#3B282D", SurfaceHover = "#503139",
            Border = "#51373B", BorderStrong = "#856056",
            Text = "#F7E8D6", TextSecondary = "#D2BEB0", TextTertiary = "#B69D93",
            Accent = "#E6B577", AccentHover = "#F0C58F", AccentPressed = "#D8A36A", AccentText = "#391E19",
            Green = "#B3CDAA", GreenSurface = "#30382D", Blue = "#A8C7D3", Warning = "#ECB173",
            Danger = "#A53344", DangerHover = "#912E3D", DangerSurface = "#512B32",
            Selection = "#54302F", WeChatIconSurface = "#29352C", WeComIconSurface = "#29303A",
            QqIconSurface = "#2B303E", Shadow = "#750F0605"
        };

        private static readonly ThemeColors NewYearLight = new ThemeColors
        {
            Window = "#F9F0E4", WindowTop = "#FAEDDC", Surface = "#FFFDF8",
            SurfaceRaised = "#FDF6EC", SurfaceHover = "#F8E9DB",
            Border = "#EBDACA", BorderStrong = "#C5A586",
            Text = "#3E2722", TextSecondary = "#72594D", TextTertiary = "#836955",
            Accent = "#A02F2B", AccentHover = "#932824", AccentPressed = "#7A2421", AccentText = "#FFFAEE",
            Green = "#336443", GreenSurface = "#E8F0E7", Blue = "#465E75", Warning = "#975719",
            Danger = "#9D2537", DangerHover = "#852337", DangerSurface = "#F9E4DD",
            Selection = "#F9E3D4", WeChatIconSurface = "#F0F4E7", WeComIconSurface = "#EAF0F4",
            QqIconSurface = "#E9EEF6", Shadow = "#243C190D"
        };

        private static readonly ThemeColors SpringFestival = new ThemeColors
        {
            Window = "#191627", WindowTop = "#25192A", Surface = "#232438",
            SurfaceRaised = "#302E46", SurfaceHover = "#40374C",
            Border = "#443B50", BorderStrong = "#8D6C69",
            Text = "#F4E8D9", TextSecondary = "#D1BCC0", TextTertiary = "#B29FAF",
            Accent = "#F1AA83", AccentHover = "#F8BA92", AccentPressed = "#DF956E", AccentText = "#3C1722",
            Green = "#A0CAB3", GreenSurface = "#2B383D", Blue = "#A3C5E5", Warning = "#F1BB7A",
            Danger = "#A72D4A", DangerHover = "#972339", DangerSurface = "#522938",
            Selection = "#51303B", WeChatIconSurface = "#223638", WeComIconSurface = "#253247",
            QqIconSurface = "#28314D", Shadow = "#820C0A1A"
        };
        private static readonly ThemeColors SpringFestivalLight = new ThemeColors
        {
            Window = "#FFF5E6", WindowTop = "#FFF1DB", Surface = "#FFFDFC",
            SurfaceRaised = "#FFF5F1", SurfaceHover = "#FFE7E2",
            Border = "#F0D8CE", BorderStrong = "#CB9282",
            Text = "#431F2B", TextSecondary = "#765060", TextTertiary = "#8A6070",
            Accent = "#B31336", AccentHover = "#99142E", AccentPressed = "#85102C", AccentText = "#FFF9E9",
            Green = "#306553", GreenSurface = "#E5F1E8", Blue = "#4B6286", Warning = "#944510",
            Danger = "#A01336", DangerHover = "#860C2E", DangerSurface = "#FCE2E6",
            Selection = "#FDE0DB", WeChatIconSurface = "#EFF6ED", WeComIconSurface = "#ECF2F7",
            QqIconSurface = "#ECF0FA", Shadow = "#29A0212B"
        };

        internal static AppTheme Current { get; private set; }
        internal static bool IsDark => Current == ThemeFor(Preference).Dark;
        internal static bool IsHalloween => Family == ThemeFamily.Halloween;
        internal static bool IsChristmas => Family == ThemeFamily.Christmas;
        internal static bool IsSeasonal => Family != ThemeFamily.Default;
        internal static string CommandLineName => Current.ToString().ToLowerInvariant();
        // A single mapping keeps old theme.ini identities and the two independent choices in sync.
        private sealed class ThemeSet(ThemeFamily family, string caption, AppThemePreference system, AppTheme light, AppTheme dark)
        {
            internal readonly ThemeFamily Family = family;
            internal readonly string Caption = caption;
            internal readonly AppTheme Light = light;
            internal readonly AppTheme Dark = dark;
            internal readonly AppThemePreference SystemMode = system;
            internal readonly AppThemePreference DayMode = PreferenceFor(light);
            internal readonly AppThemePreference NightMode = PreferenceFor(dark);

            internal ThemeTone ToneFor(AppThemePreference value) => value == SystemMode ? ThemeTone.System :
                value == DayMode ? ThemeTone.Light : ThemeTone.Dark;
        }

        private static readonly ThemeSet[] Themes =
        {
            new(ThemeFamily.Default, "默认", AppThemePreference.System, AppTheme.Light, AppTheme.Dark),
            new(ThemeFamily.Halloween, "万圣节", AppThemePreference.HalloweenSystem, AppTheme.HalloweenLight, AppTheme.Halloween),
            new(ThemeFamily.Christmas, "圣诞节", AppThemePreference.ChristmasSystem, AppTheme.ChristmasLight, AppTheme.Christmas),
            new(ThemeFamily.NewYear, "元旦", AppThemePreference.NewYearSystem, AppTheme.NewYearLight, AppTheme.NewYear),
            new(ThemeFamily.SpringFestival, "春节", AppThemePreference.SpringFestivalSystem, AppTheme.SpringFestivalLight, AppTheme.SpringFestival)
        };

        private static ThemeSet ThemeFor(AppThemePreference preference)
        {
            foreach (var item in Themes)
                if (item.SystemMode == preference || item.DayMode == preference || item.NightMode == preference) return item;
            throw new ArgumentOutOfRangeException(nameof(preference));
        }

        internal static string DisplayName => ThemeFor(Preference).Caption;
        internal static ThemeFamily Family => ThemeFor(Preference).Family;
        internal static ThemeTone Tone => ThemeFor(Preference).ToneFor(Preference);

        internal static AppThemePreference Combine(ThemeFamily family, ThemeTone tone)
        {
            foreach (var item in Themes)
                if (item.Family == family) return tone switch
                {
                    ThemeTone.System => item.SystemMode,
                    ThemeTone.Light => item.DayMode,
                    ThemeTone.Dark => item.NightMode,
                    _ => throw new ArgumentOutOfRangeException(nameof(tone))
                };
            throw new ArgumentOutOfRangeException(nameof(family));
        }

        internal static AppThemePreference Preference { get; private set; } = AppThemePreference.System;

        internal static void Initialize(AppTheme? forcedTheme = null)
        {
            if (forcedTheme.HasValue)
            {
                if (!Enum.IsDefined(typeof(AppTheme), forcedTheme.Value))
                    throw new ArgumentOutOfRangeException(nameof(forcedTheme));
                Preference = PreferenceFor(forcedTheme.Value);
                Current = forcedTheme.Value;
            }
            else
            {
                Preference = LoadSavedPreference();
                Current = ResolveTheme(Preference);
            }
            ApplyResources(Current);
        }

        internal static AppTheme Toggle(bool persist = true)
        {
            SetPreference(Combine(Family, IsDark ? ThemeTone.Light : ThemeTone.Dark), persist);
            return Current;
        }

        internal static void SetTheme(AppTheme theme, bool persist = true)
        {
            if (!Enum.IsDefined(typeof(AppTheme), theme)) throw new ArgumentOutOfRangeException(nameof(theme));
            Preference = PreferenceFor(theme);
            Current = theme;
            ApplyResources(theme);
            if (persist)
            {
                SavePreference(Preference);
            }
        }

        internal static bool SetPreference(AppThemePreference preference, bool persist = true)
        {
            if (!Enum.IsDefined(typeof(AppThemePreference), preference))
                throw new ArgumentOutOfRangeException(nameof(preference));
            Preference = preference;
            Current = ResolveTheme(preference);
            ApplyResources(Current);
            return !persist || SavePreference(preference);
        }

        private static AppThemePreference PreferenceFor(AppTheme theme)
        {
            return (AppThemePreference)Enum.Parse(typeof(AppThemePreference), theme.ToString());
        }

        internal static AppTheme? ParseForcedTheme(string[] arguments)
        {
            foreach (var argument in arguments ?? new string[0])
            {
                if (argument == null || !argument.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase)) continue;
                var name = argument.Substring("--theme=".Length);
                foreach (AppTheme theme in Enum.GetValues(typeof(AppTheme)))
                    if (string.Equals(name, theme.ToString(), StringComparison.OrdinalIgnoreCase)) return theme;
                return null;
            }
            return null;
        }

        internal static bool RefreshSystemTheme()
        {
            if (Tone != ThemeTone.System)
            {
                return false;
            }

            var resolved = ResolveTheme(Preference);
            if (resolved == Current)
            {
                return false;
            }

            Current = resolved;
            ApplyResources(Current);
            return true;
        }

        private static void ApplyResources(AppTheme theme)
        {
            var application = Application.Current;
            if (application == null)
            {
                return;
            }

            var colors = theme switch
            {
                AppTheme.SpringFestival => SpringFestival,
                AppTheme.SpringFestivalLight => SpringFestivalLight,
                AppTheme.NewYear => NewYear,
                AppTheme.NewYearLight => NewYearLight,
                AppTheme.Christmas => Christmas,
                AppTheme.ChristmasLight => ChristmasLight,
                AppTheme.HalloweenLight => HalloweenLight,
                AppTheme.Halloween => Halloween,
                AppTheme.Dark => Dark,
                _ => Light
            };
            application.Resources["SeasonalDecorationVisibility"] = IsSeasonal
                ? Visibility.Visible : Visibility.Collapsed;
            SetBrush(application, "WindowBackgroundBrush", colors.Window);
            SetBrush(application, "WindowTopBrush", colors.WindowTop);
            SetBrush(application, "SurfaceBrush", colors.Surface);
            SetBrush(application, "SurfaceRaisedBrush", colors.SurfaceRaised);
            SetBrush(application, "SurfaceHoverBrush", colors.SurfaceHover);
            SetBrush(application, "BorderBrush", colors.Border);
            SetBrush(application, "BorderStrongBrush", colors.BorderStrong);
            SetBrush(application, "TextBrush", colors.Text);
            SetBrush(application, "TextSecondaryBrush", colors.TextSecondary);
            SetBrush(application, "TextTertiaryBrush", colors.TextTertiary);
            SetBrush(application, "AccentBrush", colors.Accent);
            SetBrush(application, "AccentHoverBrush", colors.AccentHover);
            SetBrush(application, "AccentPressedBrush", colors.AccentPressed);
            SetBrush(application, "AccentTextBrush", colors.AccentText);
            SetBrush(application, "SuccessBrush", colors.Green);
            SetBrush(application, "SuccessSurfaceBrush", colors.GreenSurface);
            SetBrush(application, "InfoBrush", colors.Blue);
            SetBrush(application, "WarningBrush", colors.Warning);
            SetBrush(application, "DangerBrush", colors.Danger);
            SetBrush(application, "DangerHoverBrush", colors.DangerHover);
            SetBrush(application, "DangerSurfaceBrush", colors.DangerSurface);
            SetBrush(application, "SelectionBrush", colors.Selection);
            SetBrush(application, "WeChatIconSurfaceBrush", colors.WeChatIconSurface);
            SetBrush(application, "WeComIconSurfaceBrush", colors.WeComIconSurface);
            SetBrush(application, "QqIconSurfaceBrush", colors.QqIconSurface);
            application.Resources["ShadowColor"] = ParseColor(colors.Shadow);
            SetBrush(application, "QQGlyphBrush", IsDark ? "#87B2FC" : "#1D6EDF");
            SetBrush(application, "StatusAccentBrush", IsSeasonal ? colors.Accent : IsDark ? "#76C6A9" : "#087550");
            SetBrush(application, "DangerTextBrush", theme == AppTheme.Halloween ? "#22170F" : "#FFFFFF");
            SetBrush(application, "ExitHoverBrush", IsDark ? "#F399A1" : colors.Danger);
            SetBrush(application, "RunningDotBrush", IsDark ? "#5FB899" : "#16A874");
            application.Resources["ClientIconOpacity"] = IsDark ? 0.87 : 1.0;
            var counter = new LinearGradientBrush(ParseColor(colors.Selection), ParseColor(colors.Surface), 65);
            counter.Freeze();
            application.Resources["CountSurfaceBrush"] = counter;
            SeasonalPresentation.ApplyResources(application);
        }

        private static void SetBrush(Application application, string key, string value)
        {
            var brush = new SolidColorBrush(ParseColor(value));
            brush.Freeze();
            application.Resources[key] = brush;
        }

        private static Color ParseColor(string value)
        {
            return (Color)ColorConverter.ConvertFromString(value);
        }

        private static string DataDirectory => Path.Combine(
            Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory), "data");

        private static AppThemePreference LoadSavedPreference()
        {
            return LoadPreferenceFromDirectory(DataDirectory);
        }

        internal static AppThemePreference LoadPreferenceFromDirectory(string dataDirectory)
        {
            try
            {
                var marker = Path.Combine(dataDirectory, MarkerName);
                var themeFile = Path.Combine(dataDirectory, ThemeFileName);
                SafeLocalFile.RejectReparsePoints(marker);
                SafeLocalFile.RejectReparsePoints(themeFile);
                if (!File.Exists(marker) || !File.Exists(themeFile) ||
                    !string.Equals(SafeLocalFile.ReadTextBounded(marker, 128).Trim(), MarkerValue, StringComparison.Ordinal))
                {
                    return AppThemePreference.System;
                }

                var saved = SafeLocalFile.ReadTextBounded(themeFile, 64).Trim();
                AppThemePreference preference;
                if (Enum.TryParse(saved, true, out preference) &&
                    Enum.IsDefined(typeof(AppThemePreference), preference) &&
                    string.Equals(preference.ToString(), saved, StringComparison.OrdinalIgnoreCase)) return preference;
            }
            catch (Exception)
            {
            }

            return AppThemePreference.System;
        }

        private static bool SavePreference(AppThemePreference preference)
        {
            return TrySavePreferenceToDirectory(DataDirectory, preference);
        }

        internal static bool TrySavePreferenceToDirectory(string directory, AppThemePreference preference)
        {
            try
            {
                SavePreferenceToDirectory(directory, preference);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static void SavePreferenceToDirectory(string dataDirectory, AppThemePreference preference)
        {
            if (!Enum.IsDefined(typeof(AppThemePreference), preference))
                throw new ArgumentOutOfRangeException(nameof(preference));
            SafeLocalFile.EnsureDirectory(dataDirectory);
            var marker = Path.Combine(dataDirectory, MarkerName);
            var target = Path.Combine(dataDirectory, ThemeFileName);
            // Validate both before committing either, so a redirected preference cannot alter the marker.
            SafeLocalFile.RejectReparsePoints(marker);
            SafeLocalFile.RejectReparsePoints(target);
            SafeLocalFile.WriteTextAtomic(marker, MarkerValue);
            SafeLocalFile.WriteTextAtomic(target, preference.ToString());
        }

        private static AppTheme ResolveTheme(AppThemePreference preference) =>
            ResolveForWindows(preference, ThemeFor(preference).SystemMode == preference && ReadWindowsTheme() == AppTheme.Dark);

        internal static AppTheme ResolveForWindows(AppThemePreference preference, bool windowsDark)
        {
            var item = ThemeFor(preference);
            var tone = item.ToneFor(preference);
            return tone == ThemeTone.Dark || (tone == ThemeTone.System && windowsDark) ? item.Dark : item.Light;
        }

        private static AppTheme ReadWindowsTheme()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    var value = key?.GetValue("AppsUseLightTheme");
                    if (value is int number)
                    {
                        return number == 0 ? AppTheme.Dark : AppTheme.Light;
                    }
                }
            }
            catch (Exception)
            {
            }

            return AppTheme.Light;
        }

        private sealed class ThemeColors
        {
            internal string Window { get; set; }
            internal string WindowTop { get; set; }
            internal string Surface { get; set; }
            internal string SurfaceRaised { get; set; }
            internal string SurfaceHover { get; set; }
            internal string Border { get; set; }
            internal string BorderStrong { get; set; }
            internal string Text { get; set; }
            internal string TextSecondary { get; set; }
            internal string TextTertiary { get; set; }
            internal string Accent { get; set; }
            internal string AccentHover { get; set; }
            internal string AccentPressed { get; set; }
            internal string AccentText { get; set; }
            internal string Green { get; set; }
            internal string GreenSurface { get; set; }
            internal string Blue { get; set; }
            internal string Warning { get; set; }
            internal string Danger { get; set; }
            internal string DangerHover { get; set; }
            internal string DangerSurface { get; set; }
            internal string Selection { get; set; }
            internal string WeChatIconSurface { get; set; }
            internal string WeComIconSurface { get; set; }
            internal string QqIconSurface { get; set; }
            internal string Shadow { get; set; }
        }
    }

    // All three executables share the same motion timings. Re-read Windows settings
    // at the start of each transition, including when the preference changes at runtime.
    public static class InterfaceMotion
    {
        internal static bool Allowed => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

        public static readonly DependencyProperty InteractiveProperty = DependencyProperty.RegisterAttached(
            "Interactive", typeof(bool), typeof(InterfaceMotion), new PropertyMetadata(false, OnInteractiveChanged));

        public static void SetInteractive(DependencyObject target, bool value) => target.SetValue(InteractiveProperty, value);
        public static bool GetInteractive(DependencyObject target) => (bool)target.GetValue(InteractiveProperty);

        private static void OnInteractiveChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
        {
            if (!(target is Button button)) return;
            if ((bool)args.NewValue)
            {
                button.MouseEnter += Hover;
                button.PreviewMouseLeftButtonDown += Press;
                button.PreviewKeyDown += KeyPress;
            }
            else
            {
                button.MouseEnter -= Hover;
                button.PreviewMouseLeftButtonDown -= Press;
                button.PreviewKeyDown -= KeyPress;
            }
        }

        private static void Hover(object sender, MouseEventArgs args) => Reveal((Button)sender, 0.88, 120);
        private static void Press(object sender, MouseButtonEventArgs args) => Nudge((Button)sender, 1.6, 75, true);
        private static void KeyPress(object sender, KeyEventArgs args)
        {
            if (!args.IsRepeat && (args.Key == Key.Space || args.Key == Key.Enter))
                Nudge((Button)sender, 1.6, 75, true);
        }

        private static DoubleAnimation Ease(double from, double to, int duration, bool reverse = false) =>
            new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(duration))
            {
                AutoReverse = reverse, FillBehavior = FillBehavior.Stop,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

        internal static void Reveal(UIElement target, double start = 0.78, int duration = 160)
        {
            if (target?.IsVisible == true && target.IsEnabled && Allowed)
                target.BeginAnimation(UIElement.OpacityProperty, Ease(start, 1, duration));
        }

        internal static void Nudge(UIElement target, double offset, int duration = 150, bool reverse = false)
        {
            if (!target.IsVisible || !target.IsEnabled || !Allowed) return;
            var shift = target.RenderTransform as TranslateTransform;
            if (shift == null || shift.IsFrozen)
            {
                if (!target.RenderTransform.Value.IsIdentity) return;
                target.RenderTransform = shift = new TranslateTransform();
            }
            shift.BeginAnimation(TranslateTransform.YProperty,
                reverse ? Ease(0, offset, duration, true) : Ease(offset, 0, duration));
        }
    }

    internal static class WindowChromeHelper
    {
        private const int DwmUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmUseImmersiveDarkMode = 20;
        private const int DwmWindowCornerPreference = 33;
        private const int DwmBorderColor = 34;
        private const int DwmCaptionColor = 35;
        private const int DwmTextColor = 36;

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo
        {
            public int Size;
            public int Left, Top, Right, Bottom;
            public int WorkLeft, WorkTop, WorkRight, WorkBottom;
            public int Flags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

        internal static double WorkAreaScale(double width, double height, double minWidth, double minHeight) =>
            Math.Min(1, Math.Min(width / minWidth, height / minHeight));

        // Called once at SourceInitialized. Keep the original minimum on a larger destination monitor.
        internal static void FitToScreen(Window window, bool scalesContent = false)
        {
            var width = window.MinWidth;
            var height = window.MinHeight;
            var handle = new WindowInteropHelper(window).Handle;
            var content = window.Content as FrameworkElement;
            var pending = false;
            void Fit()
            {
                pending = false;
                if (window.WindowState != WindowState.Normal || content == null) return;
                var source = HwndSource.FromHwnd(handle);
                var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
                if (source?.CompositionTarget == null || !GetMonitorInfoW(MonitorFromWindow(handle, 2), ref info)) return;
                var matrix = source.CompositionTarget.TransformFromDevice;
                var area = matrix.Transform(new Vector(info.WorkRight - info.WorkLeft, info.WorkBottom - info.WorkTop));
                if (area.X <= 0 || area.Y <= 0) return;
                var scale = WorkAreaScale(area.X, area.Y, width, height);
                window.MinWidth = Math.Floor(width * scale);
                window.MinHeight = Math.Floor(height * scale);
                if (window.Width > area.X) window.Width = Math.Floor(area.X);
                if (window.Height > area.Y) window.Height = Math.Floor(area.Y);
                if (!scalesContent)
                {
                    // Non-client title bars stay at system size.
                    double actual = scale < 1 ? Math.Min(scale, Math.Max(0.1, (area.Y - 42) / (height - 42))) : 1;
                    if (actual == 1) content.ClearValue(FrameworkElement.LayoutTransformProperty);
                    else content.LayoutTransform = new ScaleTransform(actual, actual);
                }
            }
            void Schedule()
            {
                if (pending) return;
                pending = true;
                window.Dispatcher.BeginInvoke(new Action(Fit), System.Windows.Threading.DispatcherPriority.Background);
            }
            Fit();
            window.DpiChanged += (s, e) => Schedule();
            window.LocationChanged += (s, e) => Schedule();
            window.StateChanged += (s, e) => Schedule();
        }

        internal static void Apply(Window window)
        {
            if (window == null || Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                return;
            }

            if (window.IsLoaded) InterfaceMotion.Reveal(window.Content as UIElement, 0.8, 180);
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero)
            {
                return;
            }

            try
            {
                var dark = ThemeManager.IsDark ? 1 : 0;
                if (DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref dark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, DwmUseImmersiveDarkModeBefore20H1, ref dark, sizeof(int));
                }

                var roundedCorners = 2;
                DwmSetWindowAttribute(handle, DwmWindowCornerPreference, ref roundedCorners, sizeof(int));

                var caption = ToColorRef(GetColor("WindowTopBrush"));
                var border = ToColorRef(GetColor("BorderBrush"));
                var text = ToColorRef(GetColor("TextBrush"));
                DwmSetWindowAttribute(handle, DwmCaptionColor, ref caption, sizeof(int));
                DwmSetWindowAttribute(handle, DwmBorderColor, ref border, sizeof(int));
                DwmSetWindowAttribute(handle, DwmTextColor, ref text, sizeof(int));
            }
            catch (DllNotFoundException)
            {
            }
            catch (EntryPointNotFoundException)
            {
            }
        }

        private static Color GetColor(string resourceKey)
        {
            var brush = Application.Current?.Resources[resourceKey] as SolidColorBrush;
            return brush?.Color ?? Colors.Black;
        }

        private static int ToColorRef(Color color)
        {
            return color.R | (color.G << 8) | (color.B << 16);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(
            IntPtr windowHandle,
            int attribute,
            ref int attributeValue,
            int attributeSize);
    }
}
