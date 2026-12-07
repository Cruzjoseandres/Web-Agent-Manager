using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WebAgentManagerApp
{
    public static class WpfControlHelper
    {
        public static Button CreateStyledButton(string text, string hexColor, bool isPrimary)
        {
            Brush accent = AppleTheme.BrushFromHex(hexColor);
            return isPrimary
                ? CreatePrimaryButton(text, null, hexColor)
                : CreateButton(text, null, accent, AppleTheme.CardBackground, AppleTheme.SurfaceSecondary, AppleTheme.ControlBorder);
        }

        public static Button CreatePrimaryButton(string text, string iconName = null, string accentHex = null)
        {
            Brush accent = string.IsNullOrEmpty(accentHex) ? AppleTheme.SystemBlue : AppleTheme.BrushFromHex(accentHex);
            Color color = ((SolidColorBrush)accent).Color;
            Brush hover = string.IsNullOrEmpty(accentHex) || color == ((SolidColorBrush)AppleTheme.SystemBlue).Color
                ? AppleTheme.BlueHover
                : new SolidColorBrush(Color.FromRgb((byte)(color.R * 0.84), (byte)(color.G * 0.84), (byte)(color.B * 0.84)));
            return CreateButton(text, iconName, Brushes.White, accent, hover, Brushes.Transparent);
        }

        public static Button CreateSecondaryButton(string text, string iconName = null)
        {
            return CreateButton(text, iconName, AppleTheme.PrimaryText, AppleTheme.SurfaceSecondary,
                AppleTheme.SubtleBorder, Brushes.Transparent);
        }

        public static Button CreateGhostButton(string text, string iconName = null, bool isDestructive = false)
        {
            return CreateButton(text, iconName, isDestructive ? AppleTheme.DestructiveRed : AppleTheme.SecondaryText,
                Brushes.Transparent, isDestructive ? AppleTheme.BrushFromHex("#FFF1F0") : AppleTheme.SurfaceSecondary,
                Brushes.Transparent);
        }

        public static Button CreateIconButton(string iconName, string tooltip, bool isDestructive = false)
        {
            Button button = CreateGhostButton(null, iconName, isDestructive);
            button.Padding = new Thickness(8);
            button.ToolTip = tooltip;
            AutomationProperties.SetName(button, tooltip);
            return button;
        }

        private static Button CreateButton(string text, string iconName, Brush foreground, Brush background, Brush hover, Brush border)
        {
            var scale = new ScaleTransform(1, 1);
            var button = new Button
            {
                Content = text,
                Cursor = Cursors.Hand,
                FontFamily = AppleTheme.InterfaceFont,
                FontSize = AppleTheme.Body,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(14, 7, 14, 7),
                MinHeight = 34,
                BorderThickness = new Thickness(1),
                BorderBrush = border,
                Background = background,
                Foreground = foreground,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = scale,
                SnapsToDevicePixels = true
            };

            if (!string.IsNullOrEmpty(iconName))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(AppleTheme.CreateVectorIcon(iconName, 15, foreground));
                if (!string.IsNullOrEmpty(text))
                {
                    row.Children.Add(new TextBlock { Text = text, Margin = new Thickness(7, 0, 0, 0) });
                    AutomationProperties.SetName(button, text);
                }
                button.Content = row;
            }

            var surface = CreateControlSurface();
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            surface.AppendChild(content);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = surface };
            AddControlStates(template);
            button.Template = template;

            // A private brush allows hover to animate independently for each button.
            SolidColorBrush animatedBackground = null;
            Color restColor = Colors.Transparent;
            Action<bool> setHovered = entered =>
            {
                if (entered)
                {
                    if (animatedBackground == null || button.Background != animatedBackground)
                    {
                        var current = button.Background as SolidColorBrush;
                        if (current == null) return;
                        restColor = current.Color;
                        animatedBackground = current.CloneCurrentValue();
                        button.SetCurrentValue(Control.BackgroundProperty, animatedBackground);
                    }
                    Color hoverColor = ((SolidColorBrush)hover).Color;
                    if (restColor != ((SolidColorBrush)background).Color && background != Brushes.Transparent)
                        hoverColor = Color.FromArgb(restColor.A, (byte)(restColor.R * 0.84), (byte)(restColor.G * 0.84), (byte)(restColor.B * 0.84));
                    AnimateColor(animatedBackground, hoverColor);
                }
                else if (animatedBackground != null)
                {
                    AnimateColor(animatedBackground, restColor);
                }
            };
            button.MouseEnter += (s, e) => setHovered(true);
            button.MouseLeave += (s, e) => setHovered(false);
            button.PreviewMouseLeftButtonDown += (s, e) => SetScale(scale, 0.98);
            button.PreviewMouseLeftButtonUp += (s, e) => SetScale(scale, 1);
            button.MouseLeave += (s, e) => SetScale(scale, 1);
            button.LostMouseCapture += (s, e) => SetScale(scale, 1);
            return button;
        }

        private static void SetScale(ScaleTransform scale, double target)
        {
            var duration = TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 100 : 0);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(target, duration));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(target, duration));
        }

        private static void AnimateColor(SolidColorBrush brush, Color target)
        {
            var duration = TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 120 : 0);
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(brush.Color, target, duration));
        }

        public static Border CreateCard(UIElement child, Thickness? padding = null, double cornerRadius = AppleTheme.CardRadius)
        {
            return new Border
            {
                Child = child,
                Padding = padding ?? new Thickness(16),
                CornerRadius = new CornerRadius(cornerRadius),
                Background = AppleTheme.CardBackground,
                BorderBrush = AppleTheme.SubtleBorder,
                BorderThickness = new Thickness(1),
                Effect = AppleTheme.CreateCardShadow(),
                SnapsToDevicePixels = true
            };
        }

        public static TextBox CreateStyledTextBox(string placeholder = null, string initialText = "")
        {
            var box = new TextBox { Text = initialText ?? "", VerticalContentAlignment = VerticalAlignment.Center };
            StyleInput(box);
            var surface = CreateControlSurface();
            var grid = new FrameworkElementFactory(typeof(Grid));
            var editor = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
            editor.SetValue(ScrollViewer.FocusableProperty, false);
            grid.AppendChild(editor);
            if (!string.IsNullOrEmpty(placeholder))
            {
                var hint = new FrameworkElementFactory(typeof(TextBlock), "Placeholder");
                hint.SetValue(TextBlock.TextProperty, placeholder);
                hint.SetValue(TextBlock.ForegroundProperty, AppleTheme.SecondaryText);
                hint.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
                hint.SetValue(TextBlock.IsHitTestVisibleProperty, false);
                hint.SetValue(TextBlock.VisibilityProperty, Visibility.Collapsed);
                hint.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                grid.AppendChild(hint);
            }
            surface.AppendChild(grid);
            var template = new ControlTemplate(typeof(TextBox)) { VisualTree = surface };
            AddControlStates(template);
            if (!string.IsNullOrEmpty(placeholder))
            {
                var empty = new Trigger { Property = TextBox.TextProperty, Value = "" };
                empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Placeholder"));
                template.Triggers.Add(empty);
            }
            box.Template = template;
            return box;
        }

        public static ComboBox CreateStyledComboBox(bool isEditable = false)
        {
            var combo = new ComboBox { IsEditable = isEditable, VerticalContentAlignment = VerticalAlignment.Center };
            StyleInput(combo);
            return combo;
        }

        private static void StyleInput(Control control)
        {
            control.FontFamily = AppleTheme.InterfaceFont;
            control.FontSize = AppleTheme.Body;
            control.Foreground = AppleTheme.PrimaryText;
            control.Background = AppleTheme.CardBackground;
            control.BorderBrush = AppleTheme.ControlBorder;
            control.BorderThickness = new Thickness(1);
            control.Padding = new Thickness(10, 6, 10, 6);
            control.MinHeight = 34;
            control.SnapsToDevicePixels = true;
        }

        private static FrameworkElementFactory CreateControlSurface()
        {
            var surface = new FrameworkElementFactory(typeof(Border), "Surface");
            surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(AppleTheme.ControlRadius));
            surface.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            surface.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            surface.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            surface.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            return surface;
        }

        private static void AddControlStates(ControlTemplate template)
        {
            var focused = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
            focused.Setters.Add(new Setter(Border.BorderBrushProperty, AppleTheme.BlueHover, "Surface"));
            template.Triggers.Add(focused);
            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55, "Surface"));
            template.Triggers.Add(disabled);
        }

        public static Border CreateBadge(string text, string bgHex, string fgHex)
        {
            return new Border
            {
                Background = AppleTheme.BrushFromHex(bgHex),
                CornerRadius = new CornerRadius(AppleTheme.BadgeRadius),
                Padding = new Thickness(8, 3, 8, 3),
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = AppleTheme.InterfaceFont,
                    FontSize = AppleTheme.Caption,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = AppleTheme.BrushFromHex(fgHex)
                }
            };
        }
    }
}
