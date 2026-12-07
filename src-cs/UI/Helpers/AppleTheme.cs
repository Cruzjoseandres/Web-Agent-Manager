using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace WebAgentManagerApp
{
    public static class AppleTheme
    {
        public static readonly Brush WindowBackground = BrushFromHex("#F5F5F7");
        public static readonly Brush CardBackground = BrushFromHex("#FFFFFF");
        public static readonly Brush SurfaceSecondary = BrushFromHex("#F2F2F7");
        public static readonly Brush SubtleBorder = BrushFromHex("#E5E5EA");
        public static readonly Brush ControlBorder = BrushFromHex("#D1D1D6");
        public static readonly Brush SystemBlue = BrushFromHex("#007AFF");
        public static readonly Brush BlueHover = BrushFromHex("#0066D6");
        public static readonly Brush SuccessGreen = BrushFromHex("#34C759");
        public static readonly Brush SuccessText = BrushFromHex("#1E8E3E");
        public static readonly Brush WarningAmber = BrushFromHex("#FF9500");
        public static readonly Brush DestructiveRed = BrushFromHex("#FF3B30");
        public static readonly Brush PrimaryText = BrushFromHex("#1D1D1F");
        public static readonly Brush SecondaryText = BrushFromHex("#6E6E73");
        public static readonly Brush TertiaryText = BrushFromHex("#86868B");

        public static readonly FontFamily InterfaceFont = new FontFamily("Segoe UI");
        public static readonly FontFamily Monospace = new FontFamily("Consolas, Segoe UI");
        public const double Title = 21;
        public const double Subtitle = 14;
        public const double SectionHeader = 13;
        public const double Body = 13;
        public const double Caption = 12;
        public const double CardRadius = 12;
        public const double ControlRadius = 8;
        public const double BadgeRadius = 999;

        internal static SolidColorBrush BrushFromHex(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        public static DropShadowEffect CreateCardShadow()
        {
            return new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.08 };
        }

        public static Path CreateVectorIcon(string iconName, double size, Brush strokeOrFill)
        {
            string data;
            switch (iconName)
            {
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
                Background = BrushFromHex("#E8F2FF"),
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
