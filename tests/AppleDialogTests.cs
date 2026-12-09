using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace WebAgentManagerApp.Tests
{
    internal static class AppleDialogTests
    {
        [STAThread]
        private static void Main()
        {
            Run();
            Console.WriteLine("AppleDialogTests passed.");
        }

        internal static void Run()
        {
            bool previousTheme = AppleTheme.IsDarkMode;
            try
            {
                VerifyTheme(false);
                VerifyTheme(true);
            }
            finally
            {
                AppleTheme.SetDarkMode(previousTheme);
            }
        }

        private static void VerifyTheme(bool dark)
        {
            AppleTheme.SetDarkMode(dark);
            var version = WpfControlHelper.CreateMetadataChip("web-agent-1.1.0-x64");
            var port = WpfControlHelper.CreateMetadataChip("Puerto: 47141", false);
            VerifyBadge(version);
            VerifyBadge(port);
            VerifyBadge(WpfControlHelper.CreateBadge("Activo", "#D1E7DD", "#0F5132"));
            VerifyBadge(WpfControlHelper.CreateBadge("Puerto", AppleTheme.ChipBackground, AppleTheme.ChipText));
            Assert(version.BorderThickness == new Thickness(1), "Metadata chip has a one-pixel border.");
            Assert(version.Padding == new Thickness(8, 3, 8, 3), "Metadata chip has the expected padding.");
            Assert(((TextBlock)version.Child).FontFamily == AppleTheme.Monospace, "Version uses monospace.");
            Assert(((TextBlock)port.Child).FontFamily == AppleTheme.InterfaceFont, "Port can use the interface font.");

            var unopenedOwner = new Window();
            try
            {
                foreach (AppleDialogKind kind in Enum.GetValues(typeof(AppleDialogKind)))
                {
                    VerifyDialog(null, kind, false, false);
                    VerifyDialog(unopenedOwner, kind, true, false);
                    VerifyDialog(unopenedOwner, kind, true, true);
                }
            }
            finally
            {
                unopenedOwner.Close();
            }

            VerifyModalResult(true, true);
            VerifyModalResult(false, false);
        }

        private static void VerifyBadge(Border badge)
        {
            Assert(badge.CornerRadius.TopLeft <= 8, "Badge radius must stay below 9.");
            VerifyContrast(((TextBlock)badge.Child).Foreground, badge.Background);
        }

        private static void VerifyDialog(Window owner, AppleDialogKind kind, bool hasSecondary, bool destructive)
        {
            var dialog = new AppleDialog(owner, "Título", new string('x', 5000), kind,
                "Aceptar", hasSecondary ? "Cancelar" : null, destructive);
            try
            {
                Assert(dialog.Owner == null && dialog.WindowStartupLocation == WindowStartupLocation.CenterScreen,
                    "A missing or unopened owner centers the dialog on screen.");
                var card = (Border)dialog.Content;
                var content = (StackPanel)card.Child;
                var header = (DockPanel)content.Children[0];
                var tile = (Border)header.Children[0];
                Assert(((System.Windows.Shapes.Path)tile.Child).Data != null, "Every kind has a vector icon.");
                var scrollViewer = (ScrollViewer)content.Children[1];
                Assert(scrollViewer.MaxHeight == 320 && scrollViewer.VerticalScrollBarVisibility == ScrollBarVisibility.Auto,
                    "Long messages can scroll.");
                VerifyContrast(((TextBlock)scrollViewer.Content).Foreground, card.Background);

                var buttons = (Panel)content.Children[2];
                Assert(buttons.Children.Count == (hasSecondary ? 2 : 1), "The optional cancel button is present when requested.");
                var primary = (Button)buttons.Children[buttons.Children.Count - 1];
                Assert(primary.IsDefault, "Primary is the default action.");
                Assert(Equals(primary.Background, AppleTheme.DestructiveRed) == destructive,
                    "Only the destructive primary uses the theme red.");
                VerifyContrast(primary.Foreground, primary.Background);
                if (hasSecondary)
                    Assert(((Button)buttons.Children[0]).IsCancel, "Secondary is the cancel action.");
            }
            finally
            {
                dialog.Close();
            }
        }

        private static void VerifyModalResult(bool accept, bool withSecondary)
        {
            var dialog = new AppleDialog(null, "Confirmar", "Mensaje", AppleDialogKind.Question,
                "Sí", withSecondary ? "No" : null);
            dialog.Loaded += delegate
            {
                dialog.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
                {
                    if (!accept)
                    {
                        dialog.Close();
                        return;
                    }

                    var content = (StackPanel)((Border)dialog.Content).Child;
                    var buttons = (Panel)content.Children[2];
                    ((Button)buttons.Children[buttons.Children.Count - 1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }));
            };
            Assert((dialog.ShowDialog() == true) == accept, "Modal result reflects acceptance or dismissal.");
        }

        private static void VerifyContrast(Brush foreground, Brush background)
        {
            double text = Luminance(((SolidColorBrush)foreground).Color) + 0.05;
            double surface = Luminance(((SolidColorBrush)background).Color) + 0.05;
            Assert(Math.Max(text, surface) / Math.Min(text, surface) >= 4.5, "Text contrast must be at least 4.5:1.");
        }

        private static double Luminance(Color color)
        {
            return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        }

        private static double Linear(byte value)
        {
            double channel = value / 255.0;
            return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
