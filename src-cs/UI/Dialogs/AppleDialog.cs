using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace WebAgentManagerApp
{
    public enum AppleDialogKind
    {
        Info,
        Success,
        Question,
        Warning,
        Error
    }

    public sealed class AppleDialog : Window
    {
        private bool choseAlternative;

        public AppleDialog(Window owner, string title, string message, AppleDialogKind kind,
            string primaryText, string secondaryText = null, bool isPrimaryDestructive = false)
            : this(owner, title, message, kind, primaryText, secondaryText, isPrimaryDestructive, null)
        {
        }

        private AppleDialog(Window owner, string title, string message, AppleDialogKind kind,
            string primaryText, string secondaryText, bool isPrimaryDestructive, string alternativeText)
        {
            Title = title ?? string.Empty;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = AppleTheme.DialogBackdrop;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            ShowInTaskbar = false;
            UseLayoutRounding = true;
            FontFamily = AppleTheme.InterfaceFont;
            FontSize = AppleTheme.Body;

            if (owner != null && owner.IsVisible && new WindowInteropHelper(owner).Handle != IntPtr.Zero)
                Owner = owner;
            WindowStartupLocation = Owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;

            var header = new DockPanel { Background = Brushes.Transparent };
            var icon = CreateIconTile(kind);
            DockPanel.SetDock(icon, Dock.Left);
            header.Children.Add(icon);
            header.Children.Add(new TextBlock
            {
                Text = Title,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = AppleTheme.PrimaryText,
                VerticalAlignment = VerticalAlignment.Center
            });
            header.MouseLeftButtonDown += (s, e) => DragMove();

            var primary = WpfControlHelper.CreatePrimaryButton(primaryText, isPrimaryDestructive);
            primary.IsDefault = true;
            primary.MinWidth = 82;
            primary.Click += (s, e) => DialogResult = true;

            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            if (!string.IsNullOrEmpty(secondaryText))
            {
                var secondary = WpfControlHelper.CreateSecondaryButton(secondaryText);
                secondary.IsCancel = true;
                secondary.MinWidth = 82;
                secondary.Margin = new Thickness(0, 0, 8, 0);
                secondary.Click += (s, e) => DialogResult = false;
                buttons.Children.Add(secondary);
            }
            if (!string.IsNullOrEmpty(alternativeText))
            {
                var alternative = WpfControlHelper.CreateSecondaryButton(alternativeText);
                alternative.Margin = new Thickness(0, 0, 8, 0);
                alternative.Click += (s, e) =>
                {
                    choseAlternative = true;
                    DialogResult = true;
                };
                buttons.Children.Add(alternative);
            }
            buttons.Children.Add(primary);

            var content = new StackPanel();
            content.Children.Add(header);
            content.Children.Add(new ScrollViewer
            {
                Content = new TextBlock
                {
                    Text = message ?? string.Empty,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = AppleTheme.SecondaryText
                },
                MaxHeight = 320,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 14, 0, 20)
            });
            content.Children.Add(buttons);

            var card = WpfControlHelper.CreateCard(content, new Thickness(20), 14);
            card.Width = 420;
            card.MaxWidth = 500;
            card.Margin = new Thickness(20);
            Content = card;
            KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
            FocusManager.SetFocusedElement(this, primary);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Key != Key.Escape) return;

            e.Handled = true;
            Close();
        }

        private static Border CreateIconTile(AppleDialogKind kind)
        {
            string glyph;
            Brush background;
            Brush foreground;
            switch (kind)
            {
                case AppleDialogKind.Success:
                    glyph = "check";
                    background = AppleTheme.SuccessTintBackground;
                    foreground = AppleTheme.SuccessStatusText;
                    break;
                case AppleDialogKind.Warning:
                    glyph = "warning";
                    background = AppleTheme.WarningTintBackground;
                    foreground = AppleTheme.WarningText;
                    break;
                case AppleDialogKind.Error:
                    glyph = "close";
                    background = AppleTheme.ErrorTintBackground;
                    foreground = AppleTheme.ErrorText;
                    break;
                default:
                    glyph = kind == AppleDialogKind.Question ? "question" : "info";
                    background = AppleTheme.AccentTileBackground;
                    foreground = AppleTheme.BlueHover;
                    break;
            }

            return new Border
            {
                Width = 38,
                Height = 38,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 12, 0),
                CornerRadius = new CornerRadius(10),
                Background = background,
                Child = AppleTheme.CreateVectorIcon(glyph, 20, foreground)
            };
        }

        public static void ShowInfo(Window owner, string message, string title = "Información")
        {
            ShowCustom(owner, title, message, AppleDialogKind.Info, "Aceptar");
        }

        public static void ShowSuccess(Window owner, string message, string title = "Listo")
        {
            ShowCustom(owner, title, message, AppleDialogKind.Success, "Aceptar");
        }

        public static void ShowWarning(Window owner, string message, string title = "Aviso")
        {
            ShowCustom(owner, title, message, AppleDialogKind.Warning, "Aceptar");
        }

        public static void ShowError(Window owner, string message, string title = "Error")
        {
            ShowCustom(owner, title, message, AppleDialogKind.Error, "Aceptar");
        }

        public static bool Confirm(Window owner, string message, string title, string confirmText = "Sí",
            string cancelText = "No", AppleDialogKind kind = AppleDialogKind.Question, bool isDestructive = false)
        {
            return ShowCustom(owner, title, message, kind, confirmText, cancelText, isDestructive);
        }

        public static bool ShowCustom(Window owner, string title, string message, AppleDialogKind kind,
            string primaryText, string secondaryText = null, bool isPrimaryDestructive = false)
        {
            var dialog = new AppleDialog(owner, title, message, kind, primaryText, secondaryText, isPrimaryDestructive);
            return dialog.ShowDialog() == true;
        }

        public static bool? Choose(Window owner, string message, string title, string destructiveText,
            string alternativeText, string cancelText)
        {
            var dialog = new AppleDialog(owner, title, message, AppleDialogKind.Warning,
                destructiveText, cancelText, true, alternativeText);
            if (dialog.ShowDialog() != true) return null;
            return !dialog.choseAlternative;
        }
    }
}
