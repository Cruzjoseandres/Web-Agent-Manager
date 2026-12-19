using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WebAgentManagerApp
{
    public static class WpfControlHelper
    {
        private sealed class ButtonAccent
        {
            public Brush Background;
            public Brush HoverBackground;
            public Brush AnimatedBackground;
        }

        private static readonly DependencyProperty ButtonAccentProperty = DependencyProperty.RegisterAttached(
            "ButtonAccent", typeof(ButtonAccent), typeof(WpfControlHelper));

        public static void ApplyPrimaryButtonAccent(Button button, Brush background, Brush hoverBackground, Brush foreground = null)
        {
            if (button == null) throw new ArgumentNullException("button");
            if (background == null) throw new ArgumentNullException("background");
            if (hoverBackground == null) throw new ArgumentNullException("hoverBackground");

            var accent = (ButtonAccent)button.GetValue(ButtonAccentProperty);
            if (accent == null)
            {
                accent = new ButtonAccent();
                button.SetValue(ButtonAccentProperty, accent);
                button.MouseEnter += (s, e) => UpdateButtonHover(button, true);
                button.MouseLeave += (s, e) => UpdateButtonHover(button, false);
            }
            accent.Background = background;
            accent.HoverBackground = hoverBackground;
            button.Background = background;
            button.Foreground = foreground ?? Brushes.White;
            if (button.IsMouseOver) UpdateButtonHover(button, true);
        }

        public static void SetButtonActionState(Button button, bool isRunning, string label, string iconName)
        {
            ApplyPrimaryButtonAccent(button, isRunning ? AppleTheme.DestructiveRed : AppleTheme.SystemBlue,
                isRunning ? AppleTheme.DestructiveRedHover : AppleTheme.BlueHover);
            SetButtonContent(button, label, iconName);
        }

        private static void UpdateButtonHover(Button button, bool hovered)
        {
            var accent = (ButtonAccent)button.GetValue(ButtonAccentProperty);
            // Preserve direct Background changes made by existing callers between hovers.
            if (hovered && button.Background != accent.AnimatedBackground)
                accent.Background = button.Background;
            var current = button.Background as SolidColorBrush;
            var target = (hovered ? accent.HoverBackground : accent.Background) as SolidColorBrush;
            if (current == null || target == null)
            {
                button.SetCurrentValue(Control.BackgroundProperty, hovered ? accent.HoverBackground : accent.Background);
                return;
            }
            var animated = current.CloneCurrentValue();
            accent.AnimatedBackground = animated;
            button.SetCurrentValue(Control.BackgroundProperty, animated);
            AnimateColor(animated, target.Color);
        }

        private static void SetButtonContent(Button button, string text, string iconName)
        {
            AutomationProperties.SetName(button, text ?? "");
            button.Content = text;
            if (string.IsNullOrEmpty(iconName)) return;

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = AppleTheme.CreateVectorIcon(iconName, 15, button.Foreground);
            icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding("Foreground") { Source = button });
            row.Children.Add(icon);
            if (!string.IsNullOrEmpty(text))
                row.Children.Add(new TextBlock { Text = text, Margin = new Thickness(7, 0, 0, 0) });
            button.Content = row;
        }

        public static Button CreateStyledButton(string text, string hexColor, bool isPrimary)
        {
            Brush accent = AppleTheme.BrushFromHex(hexColor);
            return isPrimary
                ? CreatePrimaryButton(text, null, hexColor)
                : CreateButton(text, null, ReadableForeground(accent, AppleTheme.SurfaceSecondary),
                    AppleTheme.CardBackground, AppleTheme.SurfaceSecondary, AppleTheme.ControlBorder);
        }

        public static Button CreatePrimaryButton(string text, string iconName = null, string accentHex = null)
        {
            if (string.IsNullOrEmpty(accentHex))
            {
                return CreateButton(text, iconName, AppleTheme.IsDarkMode ? Brushes.Black : Brushes.White,
                    AppleTheme.IsDarkMode ? AppleTheme.SystemBlue : AppleTheme.BlueHover,
                    AppleTheme.PrimaryButtonHover, Brushes.Transparent);
            }

            Brush accent = AppleTheme.BrushFromHex(accentHex);
            Brush foreground = ReadableForeground(AppleTheme.PrimaryText, accent);
            Color hoverTarget = Luminance(foreground) > 0.5 ? Colors.Black : Colors.White;
            return CreateButton(text, iconName, foreground, accent, Tint(accent, hoverTarget, 0.16), Brushes.Transparent);
        }

        public static Button CreateSecondaryButton(string text, string iconName = null)
        {
            return CreateButton(text, iconName, AppleTheme.PrimaryText, AppleTheme.SurfaceSecondary,
                AppleTheme.IsDarkMode ? AppleTheme.ControlBorder : AppleTheme.SubtleBorder, Brushes.Transparent);
        }

        public static Button CreatePrimaryButton(string text, bool isDestructive)
        {
            if (!isDestructive) return CreatePrimaryButton(text);

            Brush background = AppleTheme.DestructiveRed;
            Brush foreground = ReadableForeground(AppleTheme.PrimaryText, background);
            return CreateButton(text, null, foreground, background,
                Tint(background, Colors.White, 0.16), Brushes.Transparent);
        }

        public static Button CreateGhostButton(string text, string iconName = null, bool isDestructive = false)
        {
            return CreateButton(text, iconName, AppleTheme.SecondaryText,
                Brushes.Transparent, isDestructive ? AppleTheme.DestructiveHoverBackground : AppleTheme.SurfaceSecondary,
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

            SetButtonContent(button, text, iconName);

            var surface = CreateControlSurface();
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            surface.AppendChild(content);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = surface };
            AddControlStates(template);
            button.Template = template;

            ApplyPrimaryButtonAccent(button, background, hover, foreground);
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
            box.CaretBrush = AppleTheme.PrimaryText;
            box.SelectionBrush = AppleTheme.SystemBlue;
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
                // Later triggers take precedence while the empty editor has focus.
                var focused = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
                focused.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed, "Placeholder"));
                template.Triggers.Add(focused);
            }
            box.Template = template;
            return box;
        }

        public static ComboBox CreateStyledComboBox(bool isEditable = false)
        {
            var combo = new ComboBox { IsEditable = isEditable, VerticalContentAlignment = VerticalAlignment.Center };
            StyleInput(combo);
            combo.Resources["ComboSurface"] = AppleTheme.CardBackground;
            combo.Resources["ComboHover"] = AppleTheme.SurfaceSecondary;
            combo.Resources["ComboSelection"] = AppleTheme.AccentTileBackground;
            combo.Resources["ComboText"] = AppleTheme.PrimaryText;
            combo.Resources["ComboAccent"] = AppleTheme.BlueHover;
            combo.Resources["ComboBorder"] = AppleTheme.ControlBorder;
            combo.Resources["ComboEditorTemplate"] = CreateStyledTextBox().Template;
            combo.Template = (ControlTemplate)XamlReader.Parse(ComboTemplate);
            combo.ItemContainerStyle = (Style)XamlReader.Parse(ComboItemStyle);
            return combo;
        }

        private const string ComboTemplate = @"
<ControlTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                 xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ComboBox"">
    <Grid>
        <ToggleButton x:Name=""Toggle"" Focusable=""False"" ClickMode=""Press""
                      IsChecked=""{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}""
                      Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}""
                      BorderThickness=""{TemplateBinding BorderThickness}"" Foreground=""{TemplateBinding Foreground}"">
            <ToggleButton.Template>
                <ControlTemplate TargetType=""ToggleButton"">
                    <Border x:Name=""Surface"" CornerRadius=""8"" Background=""{TemplateBinding Background}""
                            BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"">
                        <Path Data=""M0,0 L4,4 8,0"" Stroke=""{TemplateBinding Foreground}""
                              StrokeThickness=""1.45"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Margin=""0,0,10,0""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""Surface"" Property=""Background"" Value=""{DynamicResource ComboHover}""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </ToggleButton.Template>
        </ToggleButton>
        <ContentPresenter x:Name=""Selection"" Margin=""10,0,28,0"" VerticalAlignment=""Center""
                          IsHitTestVisible=""False"" Content=""{TemplateBinding SelectionBoxItem}""
                          ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""
                          ContentTemplateSelector=""{TemplateBinding ItemTemplateSelector}""
                          ContentStringFormat=""{TemplateBinding SelectionBoxItemStringFormat}""/>
        <TextBox x:Name=""PART_EditableTextBox"" Visibility=""Collapsed"" Margin=""1,1,26,1""
                 Padding=""9,0,0,0"" VerticalContentAlignment=""Center"" Background=""Transparent""
                 Foreground=""{TemplateBinding Foreground}"" CaretBrush=""{DynamicResource ComboText}""
                 SelectionBrush=""{DynamicResource ComboAccent}"" BorderThickness=""0""
                 IsReadOnly=""{TemplateBinding IsReadOnly}"" Template=""{DynamicResource ComboEditorTemplate}""/>
        <Popup x:Name=""PART_Popup"" Placement=""Bottom"" AllowsTransparency=""True"" Focusable=""False""
               IsOpen=""{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}"">
            <Border Background=""{DynamicResource ComboSurface}"" BorderBrush=""{DynamicResource ComboBorder}""
                    BorderThickness=""1"" CornerRadius=""8"" Padding=""3""
                    MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""{TemplateBinding MaxDropDownHeight}"">
                <ScrollViewer VerticalScrollBarVisibility=""Auto"" HorizontalScrollBarVisibility=""Auto"">
                    <ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Contained""/>
                </ScrollViewer>
            </Border>
        </Popup>
    </Grid>
    <ControlTemplate.Triggers>
        <Trigger Property=""IsEditable"" Value=""True"">
            <Setter TargetName=""Selection"" Property=""Visibility"" Value=""Collapsed""/>
            <Setter TargetName=""PART_EditableTextBox"" Property=""Visibility"" Value=""Visible""/>
        </Trigger>
        <Trigger Property=""IsKeyboardFocusWithin"" Value=""True"">
            <Setter TargetName=""Toggle"" Property=""BorderBrush"" Value=""{DynamicResource ComboAccent}""/>
        </Trigger>
        <Trigger Property=""IsEnabled"" Value=""False"">
            <Setter TargetName=""Toggle"" Property=""Opacity"" Value=""0.55""/>
        </Trigger>
    </ControlTemplate.Triggers>
</ControlTemplate>";

        private const string ComboItemStyle = @"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
       xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ComboBoxItem"">
    <Setter Property=""Foreground"" Value=""{DynamicResource ComboText}""/>
    <Setter Property=""Template"">
        <Setter.Value>
            <ControlTemplate TargetType=""ComboBoxItem"">
                <Border x:Name=""Surface"" Background=""Transparent"" CornerRadius=""5"" Padding=""8,5"">
                    <ContentPresenter/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property=""IsSelected"" Value=""True"">
                        <Setter TargetName=""Surface"" Property=""Background"" Value=""{DynamicResource ComboSelection}""/>
                    </Trigger>
                    <Trigger Property=""IsHighlighted"" Value=""True"">
                        <Setter TargetName=""Surface"" Property=""Background"" Value=""{DynamicResource ComboHover}""/>
                    </Trigger>
                    <Trigger Property=""IsEnabled"" Value=""False"">
                        <Setter TargetName=""Surface"" Property=""Opacity"" Value=""0.55""/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>";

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
            Brush background = AppleTheme.BrushFromHex(bgHex);
            if (AppleTheme.IsDarkMode)
                background = Tint(AppleTheme.CardBackground, ((SolidColorBrush)background).Color, 0.15);
            return CreateBadge(text, background, ReadableForeground(AppleTheme.BrushFromHex(fgHex), background));
        }

        public static Border CreateMetadataChip(string text, bool isMonospace = true)
        {
            return CreateBadge(text, AppleTheme.ChipBackground, AppleTheme.ChipText, AppleTheme.ChipBorder, isMonospace);
        }

        public static Border CreateBadge(string text, Brush background, Brush foreground,
            Brush borderBrush = null, bool useMonospace = false)
        {
            return new Border
            {
                Background = background,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(borderBrush == null ? 0 : 1),
                CornerRadius = new CornerRadius(AppleTheme.BadgeRadius),
                Padding = new Thickness(8, 3, 8, 3),
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = useMonospace ? AppleTheme.Monospace : AppleTheme.InterfaceFont,
                    FontSize = borderBrush == null ? AppleTheme.Caption : 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = foreground
                }
            };
        }

        private static Brush Tint(Brush brush, Color target, double strength)
        {
            Color source = ((SolidColorBrush)brush).Color;
            var result = new SolidColorBrush(Color.FromRgb(
                (byte)(source.R + (target.R - source.R) * strength),
                (byte)(source.G + (target.G - source.G) * strength),
                (byte)(source.B + (target.B - source.B) * strength)));
            result.Freeze();
            return result;
        }

        private static Brush ReadableForeground(Brush preferred, Brush background)
        {
            double text = Luminance(preferred) + 0.05;
            double surface = Luminance(background) + 0.05;
            if (Math.Max(text, surface) / Math.Min(text, surface) >= 4.5)
                return preferred;
            return surface / 0.05 >= 1.05 / surface ? Brushes.Black : Brushes.White;
        }

        private static double Luminance(Brush brush)
        {
            Color color = ((SolidColorBrush)brush).Color;
            return 0.2126 * LinearChannel(color.R) + 0.7152 * LinearChannel(color.G) + 0.0722 * LinearChannel(color.B);
        }

        private static double LinearChannel(byte value)
        {
            double channel = value / 255.0;
            return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }
    }
}
