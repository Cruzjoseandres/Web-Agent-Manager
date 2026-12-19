using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WebAgentManagerApp.Tests
{
    public static class UiPresentationHelperTests
    {
        private static int failures;
        private static int passed;

        [STAThread]
        public static int Main()
        {
            Run("Agrega http a una IP sin esquema", TestAddsHttpToRawAddress);
            Run("Conserva direcciones http y https", TestPreservesSupportedSchemes);
            Run("Rechaza esquemas que no son web", TestRejectsUnsupportedSchemes);
            Run("Busca todos los ambientes al coincidir el cliente", TestClientNameMatchReturnsAllEnvironments);
            Run("Busca ambientes por nombre sin distinguir mayusculas", TestFiltersByEnvironmentName);
            Run("Busca ambientes por IP parcial", TestFiltersByPartialIp);
            Run("Determina si un cliente coincide con cualquier campo buscable", TestMatchesClientOrEnvironment);
            Run("No modifica la coleccion original al filtrar", TestFilteringDoesNotMutateClient);
            Run("Expande ambientes mientras existe una busqueda", TestSearchTemporarilyExpandsClients);
            Run("Parsea direccion de servidor separando host, puerto y esquema", TestParseServerAddress);
            Run("Concatena direccion web con https o http y sufijo webapp", TestBuildServerAddress);
            Run("Parsea lineas LISTENING de netstat IPv4 e IPv6", TestParseNetstatListeningLine);
            Run("Resuelve el puerto primario del agente evitando caidas a 21021", TestResolvePrimaryAgentPort);
            Run("Detecta arquitectura PE y resuelve nombre limpio de version", TestDetectPeArchitectureAndFolderResolution);
            Run("Ignora SYN_SENT y solo activa agentes en estado LISTENING", TestParseWebAgentPortsIgnoresSynSent);
            Run("Detecta puertos locales libres u ocupados mediante Socket.Bind", TestCanBindLocalPort);
            Run("Genera argumentos silenciosos con /currentuser y comandos seguros de desinstalacion", TestSilentArgsAndUninstallCleanup);
            Run("Alterna la paleta de AppleTheme y crea los iconos de tema", TestThemePalette);
            Run("Persiste la preferencia de tema", TestThemePreference);
            Run("Aplica las plantillas WPF en modo claro y oscuro", TestThemeControlTemplates);
            Run("Actualiza el estado del cliente sin depender de filas expandidas", TestClientHeaderLiveStatus);

            PortProtectionServiceTests.RunAll(Run);
            UpdateServiceTests.RunAll(Run);
            Run("Aplica diálogos y chips Apple en modo claro y oscuro", AppleDialogTests.Run);
            Console.WriteLine(passed + " pruebas superadas de " + (passed + failures) + ".");

            if (failures == 0)
            {
                return 0;
            }

            Console.Error.WriteLine("ERROR: " + failures + " prueba(s) fallaron.");
            return 1;
        }

        private static void TestClientHeaderLiveStatus()
        {
            bool previousTheme = AppleTheme.IsDarkMode;
            try
            {
                foreach (bool dark in new[] { false, true })
                {
                    AppleTheme.SetDarkMode(dark);
                    var client = new ClientItem();
                    client.Environments.Add(new EnvironmentItem { AgentPort = "47141" });
                    client.Environments.Add(new EnvironmentItem { AgentPort = "47142" });
                    var text = new TextBlock();
                    var pill = new Border { Child = text };
                    Type bindingType = typeof(MainWindow).GetNestedType("ClientHeaderBinding", BindingFlags.NonPublic);
                    object binding = Activator.CreateInstance(bindingType, true);
                    bindingType.GetField("Client").SetValue(binding, client);
                    bindingType.GetField("StatusText").SetValue(binding, text);
                    bindingType.GetField("StatusPill").SetValue(binding, pill);
                    bindingType.GetField("Summary").SetValue(binding, "2 ambientes");
                    MethodInfo update = typeof(MainWindow).GetMethod("UpdateClientHeader", BindingFlags.NonPublic | BindingFlags.Static);
                    var ports = new List<PortProcessHelper.PortOwnerInfo>();
                    update.Invoke(null, new object[] { binding, ports });
                    AssertEqual("2 ambientes", text.Text);
                    AssertEqual(Brushes.Transparent, pill.Background);
                    ports.Add(new PortProcessHelper.PortOwnerInfo { Port = 47141 });
                    update.Invoke(null, new object[] { binding, ports });
                    AssertEqual("1 activo · 2 ambientes", text.Text);
                    AssertEqual(AppleTheme.SuccessTintBackground, pill.Background);
                    AssertEqual(AppleTheme.SuccessStatusText, text.Foreground);
                    ports.Add(new PortProcessHelper.PortOwnerInfo { Port = 47142 });
                    update.Invoke(null, new object[] { binding, ports });
                    AssertEqual("2 activos · 2 ambientes", text.Text);
                    ports.Clear();
                    update.Invoke(null, new object[] { binding, ports });
                    AssertEqual("2 ambientes", text.Text);
                    AssertEqual(AppleTheme.SecondaryText, text.Foreground);
                    AssertEqual(Brushes.Transparent, pill.Background);
                }
            }
            finally { AppleTheme.SetDarkMode(previousTheme); }
        }

        private static void TestThemePalette()
        {
            try
            {
                AppleTheme.SetDarkMode(false);
                AssertEqual(false, AppleTheme.IsDarkMode);
                AssertEqual("#FFF5F5F7", ((SolidColorBrush)AppleTheme.WindowBackground).Color.ToString());
                AssertEqual("#FF1D1D1F", ((SolidColorBrush)AppleTheme.PrimaryText).Color.ToString());
                AssertEqual(0.08, AppleTheme.CreateCardShadow().Opacity);
                AppleTheme.ToggleDarkMode();
                AssertEqual(true, AppleTheme.IsDarkMode);
                AssertEqual("#FF1C1C1E", ((SolidColorBrush)AppleTheme.WindowBackground).Color.ToString());
                AssertEqual("#FF2C2C2E", ((SolidColorBrush)AppleTheme.CardBackground).Color.ToString());
                AssertEqual("#FFF5F5F7", ((SolidColorBrush)AppleTheme.PrimaryText).Color.ToString());
                AssertEqual("#FF0A84FF", ((SolidColorBrush)AppleTheme.SystemBlue).Color.ToString());
                AssertEqual(0.28, AppleTheme.CreateCardShadow().Opacity);
                AssertEqual(false, AppleTheme.CreateVectorIcon("sun", 16, AppleTheme.PrimaryText).Data.Bounds.IsEmpty);
                AssertEqual(false, AppleTheme.CreateVectorIcon("moon", 16, AppleTheme.PrimaryText).Data.Bounds.IsEmpty);
                AppleTheme.ToggleDarkMode();
                AssertEqual("#FFFFFFFF", ((SolidColorBrush)AppleTheme.CardBackground).Color.ToString());
            }
            finally
            {
                AppleTheme.SetDarkMode(false);
            }
        }

        private static void TestThemePreference()
        {
            string configDir = Path.Combine(Path.GetTempPath(), "wam_theme_" + Guid.NewGuid().ToString("N"));
            try
            {
                string themeFile = Path.Combine(configDir, "theme.txt");
                AssertEqual(false, AppleTheme.LoadThemePreference(configDir));
                AppleTheme.SaveThemePreference(configDir, true);
                AssertEqual("dark", File.ReadAllText(themeFile));
                AssertEqual(true, AppleTheme.LoadThemePreference(configDir));
                AppleTheme.SaveThemePreference(configDir, false);
                AssertEqual("light", File.ReadAllText(themeFile));
                AssertEqual(false, AppleTheme.LoadThemePreference(configDir));
                AppleTheme.SaveThemePreference(themeFile, true);
                AssertEqual(false, AppleTheme.LoadThemePreference(themeFile));
            }
            finally
            {
                if (Directory.Exists(configDir))
                {
                    File.Delete(Path.Combine(configDir, "theme.txt"));
                    Directory.Delete(configDir);
                }
            }
        }

        private static void TestThemeControlTemplates()
        {
            try
            {
                foreach (bool dark in new[] { false, true })
                {
                    AppleTheme.SetDarkMode(dark);
                    var form = new StackPanel();
                    form.Children.Add(AppleTheme.CreateDialogHeading("Ambiente", "server"));
                    form.Children.Add(WpfControlHelper.CreatePrimaryButton("Guardar", "check"));
                    form.Children.Add(WpfControlHelper.CreateSecondaryButton("Cancelar"));
                    form.Children.Add(WpfControlHelper.CreateGhostButton("Eliminar", "trash", true));
                    form.Children.Add(WpfControlHelper.CreateIconButton("edit", "Editar"));
                    form.Children.Add(WpfControlHelper.CreateStyledButton("Version", "#007AFF", false));
                    form.Children.Add(WpfControlHelper.CreateBadge("Activo", "#D1E7DD", "#0F5132"));
                    var editor = WpfControlHelper.CreateStyledTextBox("Buscar");
                    form.Children.Add(editor);
                    var combo = WpfControlHelper.CreateStyledComboBox(true);
                    combo.Items.Add("web-agent-1.1.1-x64");
                    combo.SelectedIndex = 0;
                    form.Children.Add(combo);

                    var hostParameters = new HwndSourceParameters("Prueba de tema");
                    hostParameters.SetSize(480, 480);
                    hostParameters.SetPosition(-10000, -10000);
                    using (var host = new HwndSource(hostParameters))
                    {
                        host.RootVisual = AppleTheme.CreateDialogContent(form);
                        form.UpdateLayout();
                        AssertEqual(true, editor.Template.FindName("PART_ContentHost", editor) is ScrollViewer);
                        AssertEqual(AppleTheme.PrimaryText, editor.CaretBrush);
                        var comboEditor = (TextBox)combo.Template.FindName("PART_EditableTextBox", combo);
                        AssertEqual("web-agent-1.1.1-x64", comboEditor.Text);
                        AssertEqual(AppleTheme.PrimaryText, comboEditor.CaretBrush);
                        comboEditor.Text = "version-personalizada";
                        AssertEqual("version-personalizada", combo.Text);

                        combo.IsDropDownOpen = true;
                        try
                        {
                            combo.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                            var popup = (Popup)combo.Template.FindName("PART_Popup", combo);
                            AssertEqual(true, popup.IsOpen);
                            var item = (ComboBoxItem)combo.ItemContainerGenerator.ContainerFromIndex(0);
                            AssertEqual(AppleTheme.PrimaryText, item.Foreground);
                            AssertEqual(AppleTheme.CardBackground, ((Border)popup.Child).Background);
                        }
                        finally
                        {
                            combo.IsDropDownOpen = false;
                        }
                    }
                }
            }
            finally
            {
                AppleTheme.SetDarkMode(false);
            }
        }

        private static void TestAddsHttpToRawAddress()
        {
            AssertEqual("http://192.168.0.10:50200", UiPresentationHelper.NormalizeBrowserUrl(" 192.168.0.10:50200 "));
        }

        private static void TestPreservesSupportedSchemes()
        {
            AssertEqual("http://10.12.35.82:30008/", UiPresentationHelper.NormalizeBrowserUrl("http://10.12.35.82:30008/"));
            AssertEqual("https://cliente.local/protheus", UiPresentationHelper.NormalizeBrowserUrl("https://cliente.local/protheus"));
        }

        private static void TestRejectsUnsupportedSchemes()
        {
            AssertEqual(null, UiPresentationHelper.NormalizeBrowserUrl("ftp://cliente.local"));
            AssertEqual(null, UiPresentationHelper.NormalizeBrowserUrl("javascript:alert(1)"));
            AssertEqual(null, UiPresentationHelper.NormalizeBrowserUrl("   "));
        }

        private static void TestClientNameMatchReturnsAllEnvironments()
        {
            ClientItem client = CreateClient();
            List<EnvironmentItem> result = UiPresentationHelper.GetVisibleEnvironments(client, "MAPRIAL");
            AssertEqual(2, result.Count);
        }

        private static void TestFiltersByEnvironmentName()
        {
            ClientItem client = CreateClient();
            List<EnvironmentItem> result = UiPresentationHelper.GetVisibleEnvironments(client, "desARROLLo");
            AssertEqual(1, result.Count);
            AssertEqual("Desarrollo", result[0].Name);
        }

        private static void TestFiltersByPartialIp()
        {
            ClientItem client = CreateClient();
            List<EnvironmentItem> result = UiPresentationHelper.GetVisibleEnvironments(client, "50101");
            AssertEqual(1, result.Count);
            AssertEqual("Desarrollo", result[0].Name);
        }

        private static void TestMatchesClientOrEnvironment()
        {
            ClientItem client = CreateClient();
            AssertEqual(true, UiPresentationHelper.ClientMatchesSearch(client, "maprial"));
            AssertEqual(true, UiPresentationHelper.ClientMatchesSearch(client, "desarrollo"));
            AssertEqual(true, UiPresentationHelper.ClientMatchesSearch(client, "50200"));
            AssertEqual(false, UiPresentationHelper.ClientMatchesSearch(client, "lafage"));
        }

        private static void TestFilteringDoesNotMutateClient()
        {
            ClientItem client = CreateClient();
            List<EnvironmentItem> result = UiPresentationHelper.GetVisibleEnvironments(client, "no-existe");
            AssertEqual(0, result.Count);
            AssertEqual(2, client.Environments.Count);
        }

        private static void TestSearchTemporarilyExpandsClients()
        {
            AssertEqual(false, UiPresentationHelper.ShouldShowEnvironments(true, ""));
            AssertEqual(true, UiPresentationHelper.ShouldShowEnvironments(false, ""));
            AssertEqual(true, UiPresentationHelper.ShouldShowEnvironments(true, "produccion"));
        }

        private static void TestParseServerAddress()
        {
            var p1 = UiPresentationHelper.ParseServerAddress("https://10.12.35.82:30008/webapp/");
            AssertEqual(true, p1.IsHttps);
            AssertEqual("10.12.35.82", p1.Host);
            AssertEqual("30008", p1.WebPort);

            var p2 = UiPresentationHelper.ParseServerAddress("http://10.12.35.82:30008/");
            AssertEqual(false, p2.IsHttps);
            AssertEqual("10.12.35.82", p2.Host);
            AssertEqual("30008", p2.WebPort);

            var p3 = UiPresentationHelper.ParseServerAddress("192.168.0.10:50200");
            AssertEqual(false, p3.IsHttps);
            AssertEqual("192.168.0.10", p3.Host);
            AssertEqual("50200", p3.WebPort);

            var p4 = UiPresentationHelper.ParseServerAddress("erp.empresa.com");
            AssertEqual(false, p4.IsHttps);
            AssertEqual("erp.empresa.com", p4.Host);
            AssertEqual("", p4.WebPort);
        }

        private static void TestBuildServerAddress()
        {
            AssertEqual("https://10.12.35.82:30008/webapp/", UiPresentationHelper.BuildServerAddress(true, "10.12.35.82", "30008"));
            AssertEqual("http://10.12.35.82:30008/webapp/", UiPresentationHelper.BuildServerAddress(false, "10.12.35.82", "30008"));
            AssertEqual("https://192.168.0.10:50200/webapp/", UiPresentationHelper.BuildServerAddress(true, "http://192.168.0.10", "50200"));
            AssertEqual("http://erp.empresa.com:8080/webapp/", UiPresentationHelper.BuildServerAddress(false, "erp.empresa.com/", "8080"));
        }

        private static void TestParseNetstatListeningLine()
        {
            int port;
            int pid;
            AssertEqual(true, PortProcessHelper.ParseNetstatListeningLine("  TCP    0.0.0.0:43141          0.0.0.0:0              LISTENING       1234", out port, out pid));
            AssertEqual(43141, port);
            AssertEqual(1234, pid);

            AssertEqual(true, PortProcessHelper.ParseNetstatListeningLine("  TCP    [::1]:47141            [::]:0                 LISTENING       5678", out port, out pid));
            AssertEqual(47141, port);
            AssertEqual(5678, pid);

            AssertEqual(false, PortProcessHelper.ParseNetstatListeningLine("  TCP    127.0.0.1:43141        127.0.0.1:51234        ESTABLISHED     1234", out port, out pid));
        }

        private static void TestResolvePrimaryAgentPort()
        {
            AssertEqual(43141, SmartRouter.ResolvePrimaryAgentPort(new EnvironmentItem { AgentPort = "43141, 47141", ServerIp = "192.168.0.10:50200" }));
            AssertEqual(50241, SmartRouter.ResolvePrimaryAgentPort(new EnvironmentItem { AgentPort = "", ServerIp = "http://192.168.0.10:50200" }));
            AssertEqual(0, SmartRouter.ResolvePrimaryAgentPort(new EnvironmentItem { AgentPort = "", ServerIp = "http://erp.local/webapp" }));
        }

        private static void TestDetectPeArchitectureAndFolderResolution()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wam_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(tempDir);
                string exePath = System.IO.Path.Combine(tempDir, "web-agent.exe");
                byte[] pe64 = new byte[0x90];
                pe64[0] = (byte)'M';
                pe64[1] = (byte)'Z';
                pe64[0x3C] = 0x80;
                pe64[0x80] = (byte)'P';
                pe64[0x81] = (byte)'E';
                pe64[0x84] = 0x64;
                pe64[0x85] = 0x86; // 0x8664 (x64)
                System.IO.File.WriteAllBytes(exePath, pe64);
                System.IO.File.WriteAllText(System.IO.Path.Combine(tempDir, "package.json"), "{\"name\":\"web-agent\",\"version\":\"1.1.0\"}");

                AssertEqual("x64", InstallerExtractor.DetectPeArchitecture(exePath));
                AssertEqual("web-agent-1.1.0-x64", InstallerExtractor.ResolveTargetFolderName("web-agent-importado-20261112", tempDir, ""));

                pe64[0x84] = 0x4C;
                pe64[0x85] = 0x01; // 0x014C (x86)
                System.IO.File.WriteAllBytes(exePath, pe64);
                AssertEqual("x86", InstallerExtractor.DetectPeArchitecture(exePath));
                AssertEqual("web-agent-1.1.0-x86", InstallerExtractor.ResolveTargetFolderName("web-agent-1.1.0-x64", tempDir, ""));
            }
            finally
            {
                try { if (System.IO.Directory.Exists(tempDir)) System.IO.Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static void TestParseWebAgentPortsIgnoresSynSent()
        {
            var procs = new Dictionary<int, string>
            {
                { 6664, @"C:\WebAgent\web-agent.exe" }
            };

            string synSentOnly = "  TCP    127.0.0.1:9622         127.0.0.1:50241        SYN_SENT        6664\r\n";
            var r1 = PortProcessHelper.ParseWebAgentPortsOutput(synSentOnly, procs);
            AssertEqual(0, r1.Count);

            string listeningOnly = "  TCP    127.0.0.1:50241        0.0.0.0:0              LISTENING       6664\r\n";
            var r2 = PortProcessHelper.ParseWebAgentPortsOutput(listeningOnly, procs);
            AssertEqual(1, r2.Count);
            AssertEqual(50241, r2[0].Port);
            AssertEqual(false, r2[0].HasEstablishedConnection);

            string listeningAndEstablished =
                "  TCP    127.0.0.1:50241        0.0.0.0:0              LISTENING       6664\r\n" +
                "  TCP    127.0.0.1:50241        127.0.0.1:55100        ESTABLISHED     6664\r\n";
            var r3 = PortProcessHelper.ParseWebAgentPortsOutput(listeningAndEstablished, procs);
            AssertEqual(1, r3.Count);
            AssertEqual(true, r3[0].HasEstablishedConnection);
        }

        private static void TestCanBindLocalPort()
        {
            using (var sock = new System.Net.Sockets.Socket(
                System.Net.Sockets.AddressFamily.InterNetwork,
                System.Net.Sockets.SocketType.Stream,
                System.Net.Sockets.ProtocolType.Tcp))
            {
                sock.ExclusiveAddressUse = true;
                sock.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
                int busyPort = ((System.Net.IPEndPoint)sock.LocalEndPoint).Port;

                int err;
                AssertEqual(false, PortProcessHelper.CanBindLocalPort(busyPort, out err));
                AssertEqual(true, err != 0);
                sock.Close();

                AssertEqual(true, PortProcessHelper.CanBindLocalPort(busyPort, out err));
                AssertEqual(0, err);
            }
        }

        private static void TestSilentArgsAndUninstallCleanup()
        {
            AssertEqual("/S /currentuser", InstallerExtractor.BuildSilentInstallArgs());
            AssertEqual(true, UninstallService.GetShortcutCandidates().Count >= 1);

            string fakeDataRoot = @"C:\Users\Demo\AppData\Local\Programs\WebAgentManager";
            string cmdFull = UninstallService.BuildDelayedFolderCleanupCommand(fakeDataRoot, fakeDataRoot + @"\WebAgentManager.exe", true, 3);
            AssertEqual(true, cmdFull.Contains("rmdir /s /q \"" + fakeDataRoot + "\""));

            string cmdPartial = UninstallService.BuildDelayedFolderCleanupCommand(fakeDataRoot, @"C:\Users\Demo\Downloads\WebAgentManager.exe", false, 2);
            AssertEqual(false, cmdPartial.Contains("rmdir /s /q"));
            AssertEqual(true, cmdPartial.Contains("WebAgentManager.exe"));
        }

        private static ClientItem CreateClient()
        {
            return new ClientItem
            {
                Name = "Maprial",
                Environments = new List<EnvironmentItem>
                {
                    new EnvironmentItem { Name = "Produccion", ServerIp = "192.168.0.10:50200" },
                    new EnvironmentItem { Name = "Desarrollo", ServerIp = "192.168.0.10:50101" }
                }
            };
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                passed++;
                Console.WriteLine("PASS: " + name);
            }
            catch (Exception ex)
            {
                failures++;
                Console.Error.WriteLine("FAIL: " + name + " -> " + ex.Message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new InvalidOperationException("esperado <" + expected + ">, obtenido <" + actual + ">");
            }
        }
    }
}
