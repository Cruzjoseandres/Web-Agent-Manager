using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Path = System.Windows.Shapes.Path;

namespace WebAgentManagerApp
{
    public static class AppleTheme
    {
        private sealed class ThemeBrush
        {
            private readonly Brush light;
            private readonly Brush dark;

            public ThemeBrush(string lightHex, string darkHex)
            {
                light = BrushFromHex(lightHex);
                dark = BrushFromHex(darkHex);
            }

            public Brush Active { get { return IsDarkMode ? dark : light; } }
        }

        private static readonly ThemeBrush WindowBackgroundColors = new ThemeBrush("#F5F5F7", "#1C1C1E");
        private static readonly ThemeBrush CardBackgroundColors = new ThemeBrush("#FFFFFF", "#2C2C2E");
        private static readonly ThemeBrush SurfaceSecondaryColors = new ThemeBrush("#F2F2F7", "#3A3A3C");
        private static readonly ThemeBrush SubtleBorderColors = new ThemeBrush("#E5E5EA", "#38383A");
        private static readonly ThemeBrush ControlBorderColors = new ThemeBrush("#D1D1D6", "#48484A");
        private static readonly ThemeBrush SystemBlueColors = new ThemeBrush("#007AFF", "#0A84FF");
        private static readonly ThemeBrush BlueHoverColors = new ThemeBrush("#0066D6", "#409CFF");
        private static readonly ThemeBrush SuccessGreenColors = new ThemeBrush("#34C759", "#30D158");
        private static readonly ThemeBrush SuccessTextColors = new ThemeBrush("#1E8E3E", "#32D74B");
        private static readonly ThemeBrush WarningAmberColors = new ThemeBrush("#FF9500", "#FF9F0A");
        private static readonly ThemeBrush DestructiveRedColors = new ThemeBrush("#FF3B30", "#FF453A");
        private static readonly ThemeBrush DestructiveRedHoverColors = new ThemeBrush("#D72E25", "#FF6961");
        private static readonly ThemeBrush PrimaryTextColors = new ThemeBrush("#1D1D1F", "#F5F5F7");
        private static readonly ThemeBrush SecondaryTextColors = new ThemeBrush("#6E6E73", "#AEAEB2");
        private static readonly ThemeBrush TertiaryTextColors = new ThemeBrush("#86868B", "#8E8E93");
        private static readonly ThemeBrush AccentTileBackgroundColors = new ThemeBrush("#E8F2FF", "#173453");
        private static readonly ThemeBrush DestructiveHoverBackgroundColors = new ThemeBrush("#FFF1F0", "#512825");
        private static readonly ThemeBrush SuccessTintBackgroundColors = new ThemeBrush("#D1E7DD", "#183C28");
        private static readonly ThemeBrush SuccessStatusTextColors = new ThemeBrush("#0F5132", "#32D74B");
        private static readonly ThemeBrush WarningTintBackgroundColors = new ThemeBrush("#FFF3CD", "#483515");
        private static readonly ThemeBrush WarningTextColors = new ThemeBrush("#664D03", "#FFBC57");
        private static readonly ThemeBrush PrimaryButtonHoverColors = new ThemeBrush("#005BBF", "#409CFF");
        private static readonly ThemeBrush ChipBackgroundColors = new ThemeBrush("#EFEFF4", "#3A3A3C");
        private static readonly ThemeBrush ChipTextColors = new ThemeBrush("#3A3A3C", "#E5E5EA");
        private static readonly ThemeBrush ErrorTintBackgroundColors = new ThemeBrush("#FFF1F0", "#512825");
        private static readonly ThemeBrush ErrorTextColors = new ThemeBrush("#A52119", "#FF8178");

        public static Brush WindowBackground { get { return WindowBackgroundColors.Active; } }
        public static Brush CardBackground { get { return CardBackgroundColors.Active; } }
        public static Brush SurfaceSecondary { get { return SurfaceSecondaryColors.Active; } }
        public static Brush SubtleBorder { get { return SubtleBorderColors.Active; } }
        public static Brush ControlBorder { get { return ControlBorderColors.Active; } }
        public static Brush SystemBlue { get { return SystemBlueColors.Active; } }
        public static Brush BlueHover { get { return BlueHoverColors.Active; } }
        public static Brush SuccessGreen { get { return SuccessGreenColors.Active; } }
        public static Brush SuccessText { get { return SuccessTextColors.Active; } }
        public static Brush WarningAmber { get { return WarningAmberColors.Active; } }
        public static Brush DestructiveRed { get { return DestructiveRedColors.Active; } }
        public static Brush DestructiveRedHover { get { return DestructiveRedHoverColors.Active; } }
        public static Brush ActiveRailBrush { get { return SuccessGreenColors.Active; } }
        public static Brush PrimaryText { get { return PrimaryTextColors.Active; } }
        public static Brush SecondaryText { get { return SecondaryTextColors.Active; } }
        public static Brush TertiaryText { get { return TertiaryTextColors.Active; } }
        public static Brush AccentTileBackground { get { return AccentTileBackgroundColors.Active; } }
        public static Brush DestructiveHoverBackground { get { return DestructiveHoverBackgroundColors.Active; } }
        public static Brush SuccessTintBackground { get { return SuccessTintBackgroundColors.Active; } }
        public static Brush SuccessStatusText { get { return SuccessStatusTextColors.Active; } }
        public static Brush WarningTintBackground { get { return WarningTintBackgroundColors.Active; } }
        public static Brush WarningText { get { return WarningTextColors.Active; } }
        public static Brush PrimaryButtonHover { get { return PrimaryButtonHoverColors.Active; } }
        public static Brush ChipBackground { get { return ChipBackgroundColors.Active; } }
        public static Brush ChipBorder { get { return IsDarkMode ? ControlBorder : SubtleBorder; } }
        public static Brush ChipText { get { return ChipTextColors.Active; } }
        public static Brush DialogBackdrop { get { return Brushes.Transparent; } }
        public static Brush ErrorTintBackground { get { return ErrorTintBackgroundColors.Active; } }
        public static Brush ErrorText { get { return ErrorTextColors.Active; } }

        public static bool IsDarkMode { get; private set; }

        public static void SetDarkMode(bool isDark)
        {
            IsDarkMode = isDark;
        }

        public static void ToggleDarkMode()
        {
            SetDarkMode(!IsDarkMode);
        }

        public static bool LoadThemePreference(string configDir)
        {
            if (string.IsNullOrWhiteSpace(configDir)) return false;
            try
            {
                string path = System.IO.Path.Combine(configDir, "theme.txt");
                return string.Equals(File.ReadAllText(path).Trim(), "dark", StringComparison.OrdinalIgnoreCase);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (System.Security.SecurityException) { return false; }
        }

        public static void SaveThemePreference(string configDir, bool isDark)
        {
            if (string.IsNullOrWhiteSpace(configDir)) return;
            try
            {
                Directory.CreateDirectory(configDir);
                File.WriteAllText(System.IO.Path.Combine(configDir, "theme.txt"), isDark ? "dark" : "light");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            catch (System.Security.SecurityException) { }
        }

        public static readonly FontFamily InterfaceFont = new FontFamily("Segoe UI");
        public static readonly FontFamily Monospace = new FontFamily("Consolas, Segoe UI");
        public const double Title = 21;
        public const double Subtitle = 14;
        public const double SectionHeader = 13;
        public const double Body = 13;
        public const double Caption = 12;
        public const double CardRadius = 12;
        public const double ControlRadius = 8;
        public const double BadgeRadius = 6;

        internal static SolidColorBrush BrushFromHex(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        public static DropShadowEffect CreateCardShadow()
        {
            return new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = IsDarkMode ? 0.28 : 0.08 };
        }

        public static Path CreateVectorIcon(string iconName, double size, Brush strokeOrFill)
        {
            string data;
            switch (iconName)
            {
                case "moon": data = "M13.8,10.2 A6,6 0 0 1 5.8,2.2 A6.3,6.3 0 1 0 13.8,10.2 Z"; break;
                case "sun": data = "M11,8 A3,3 0 1 1 5,8 A3,3 0 1 1 11,8 M8,1 V2 M8,14 V15 M1,8 H2 M14,8 H15 M3,3 L4,4 M12,12 L13,13 M3,13 L4,12 M12,4 L13,3"; break;
                case "building": data = "M3,16 V2 H13 V16 Z M7,16 V12 H9 V16 M6,5 H7 M9,5 H10 M6,8 H7 M9,8 H10"; break;
                case "server": data = "M2,3 H14 V8 H2 Z M2,10 H14 V15 H2 Z M5,5.5 H6 M5,12.5 H6"; break;
                case "layers": data = "M1,5 L8,1 15,5 8,9 Z M1,8 L8,12 15,8 M1,11 L8,15 15,11"; break;
                case "bolt": data = "M9,1 L2,9 H7 L6,15 14,7 H9 Z"; break;
                case "play": data = "M4,2 L14,8 4,14 Z"; break;
                case "search": data = "M12,7 A5,5 0 1 1 2,7 A5,5 0 1 1 12,7 M11,11 L15,15"; break;
                case "save": data = "M2,2 H12 L15,5 V15 H2 Z M5,2 V6 H11 V2 M5,15 V9 H12 V15"; break;
                case "check": data = "M2,8 L6,12 14,4"; break;
                case "plus": data = "M8,2 V14 M2,8 H14"; break;
                case "edit": data = "M2,14 L3,10 11,2 14,5 6,13 Z M9,4 L12,7"; break;
                case "trash": data = "M2,4 H14 M6,4 V2 H10 V4 M4,4 L5,14 H11 L12,4 M7,7 V11 M9,7 V11"; break;
                case "download": data = "M8,1 V10 M4,6 L8,10 12,6 M2,11 V15 H14 V11"; break;
                case "refresh": data = "M14,6 A6,6 0 1 0 14,10 M14,2 V6 H10"; break;
                case "shield": data = "M8,1 L14,4 V8 Q14,12 8,15 Q2,12 2,8 V4 Z M5,8 L7,10 11,6"; break;
                case "globe": data = "M15,8 A7,7 0 1 1 1,8 A7,7 0 1 1 15,8 M1,8 H15 M8,1 C4,4 4,12 8,15 C12,12 12,4 8,1"; break;
                case "external": data = "M8,3 H2 V14 H13 V8 M9,2 H14 V7 M14,2 L7,9"; break;
                case "chevron-down": data = "M3,6 L8,11 13,6"; break;
                case "chevron-right": data = "M6,3 L11,8 6,13"; break;
                case "settings": data = "M6,1 H10 L10.5,3.5 13,3 15,6 13,8 15,10 13,13 10.5,12.5 10,15 H6 L5.5,12.5 3,13 1,10 3,8 1,6 3,3 5.5,3.5 Z M10,8 A2,2 0 1 1 6,8 A2,2 0 1 1 10,8"; break;
                case "close": data = "M3,3 L13,13 M13,3 L3,13"; break;
                case "stop": data = "M3,3 H13 V13 H3 Z"; break;
                case "info": data = "M15,8 A7,7 0 1 1 1,8 A7,7 0 1 1 15,8 M8,7 V12 M8,4 V4.5"; break;
                case "question": data = "M15,8 A7,7 0 1 1 1,8 A7,7 0 1 1 15,8 M6,5.5 C6,3 10,3 10,5.5 C10,7 8,7.2 8,9 M8,11.5 V12"; break;
                case "warning": data = "M7,2.5 Q8,1 9,2.5 L15,13 Q15.7,14.5 14,14.5 H2 Q0.3,14.5 1,13 Z M8,6 V9 M8,11.5 V12"; break;
                default: throw new ArgumentException("Unknown vector icon: " + iconName, "iconName");
            }

            var icon = new Path
            {
                Data = Geometry.Parse(data),
                Width = size,
                Height = size,
                Stroke = strokeOrFill,
                StrokeThickness = 1.45,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                SnapsToDevicePixels = true,
                Stretch = Stretch.Uniform,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center
            };
            return icon;
        }

        internal static TextBlock CreateFieldLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = SectionHeader,
                FontWeight = FontWeights.SemiBold,
                Foreground = PrimaryText,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 5)
            };
        }

        internal static DockPanel CreateDialogHeading(string text, string iconName)
        {
            var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 20) };
            var tile = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(ControlRadius),
                Background = AccentTileBackground,
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = CreateVectorIcon(iconName, 20, BlueHover)
            };
            heading.Children.Add(tile);
            heading.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = Title,
                FontWeight = FontWeights.SemiBold,
                Foreground = PrimaryText,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            });
            return heading;
        }

        internal static ScrollViewer CreateDialogContent(UIElement form)
        {
            Border card = WpfControlHelper.CreateCard(form, new Thickness(22));
            card.Margin = new Thickness(20);
            return new ScrollViewer
            {
                Content = card,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
        }
    }
}
