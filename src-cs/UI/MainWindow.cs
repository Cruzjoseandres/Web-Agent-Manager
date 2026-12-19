using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace WebAgentManagerApp
{
    public class MainWindow : Window
    {
        private string exeDir;
        private string localRoot;
        private string versionsDir;
        private string configFile;
        private string toolsDir;

        private List<ClientItem> clients = new List<ClientItem>();
        private List<WebAgentVersion> detectedVersions = new List<WebAgentVersion>();
        private List<PortProcessHelper.PortOwnerInfo> lastActivePorts = new List<PortProcessHelper.PortOwnerInfo>();
        private readonly HashSet<string> collapsedClientKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private DispatcherTimer statusTimer;

        private class EnvVisualBinding
        {
            public string ClientId;
            public string EnvId;
            public EnvironmentItem Env;
            public Border StatusPill;
            public TextBlock StatusTxt;
            public Button ActionBtn;
            public Border ActiveRail;
            public bool LastRunning;
            public int EnvPort;
        }

        private readonly List<EnvVisualBinding> envBindings = new List<EnvVisualBinding>();
        private class ClientHeaderBinding
        {
            public ClientItem Client;
            public Border StatusPill;
            public TextBlock StatusText;
            public string Summary;
        }

        private readonly List<ClientHeaderBinding> clientHeaderBindings = new List<ClientHeaderBinding>();
        private readonly HashSet<int> startingPorts = new HashSet<int>();
        private bool isUpdatingLiveStatus = false;
        private bool isRepairingPorts;

        // UI Controls
        private Border statusIconCircle;
        private Button updateButton;
        private UpdateReleaseInfo availableUpdate;
        private string promptedUpdateTag;
        private string updateProgressLabel;
        private string updateProgressIcon;
        private TextBlock txtActiveBadge;
        private TextBlock txtActiveDetails;
        private StackPanel cardsPanel;
        private ScrollViewer cardsScroll;
        private TextBlock txtToast;
        private TextBox txtSearch;
        private TextBlock txtSearchSummary;
        private Button btnToggleAllClients;

        public MainWindow()
        {
            InitializePaths();
            AppleTheme.SetDarkMode(AppleTheme.LoadThemePreference(Path.GetDirectoryName(configFile)));
            InitializeWindow();
            BuildWindowLayout();
            InstallerExtractor.CleanupRogueGlobalInstall(versionsDir);
            ScanAllVersions();
            LoadClients();
            SyncRegistryWithActiveClients();
            RefreshUI();
            StartStatusTimer();
            Loaded += OnWindowLoaded;
            Closed += (s, e) => statusTimer.Stop();
        }

        private void StartStatusTimer()
        {
            statusTimer = new DispatcherTimer();
            statusTimer.Interval = TimeSpan.FromSeconds(1.0);
            statusTimer.Tick += async (s, e) =>
            {
                await UpdateAllLiveStatusesAsync();
            };
            statusTimer.Start();
        }

        private async System.Threading.Tasks.Task UpdateAllLiveStatusesAsync()
        {
            if (isUpdatingLiveStatus) return;
            isUpdatingLiveStatus = true;
            try
            {
                SyncRegistryWithActiveClients();
                var activePorts = await System.Threading.Tasks.Task.Run(() => PortProcessHelper.GetWebAgentPorts());
                lastActivePorts = activePorts ?? new List<PortProcessHelper.PortOwnerInfo>();
                UpdateStatusBannerWithPorts(activePorts);
                UpdateEnvironmentCardsWithPorts(activePorts);
            }
            catch { }
            finally
            {
                isUpdatingLiveStatus = false;
            }
        }

        private void InitializePaths()
        {
            localRoot = PathHelper.GetDataRoot();
            exeDir = PathHelper.GetExeDir();

            versionsDir = PathHelper.GetVersionsDir();
            configFile = PathHelper.GetConfigFile();
            toolsDir = Path.Combine(localRoot, "tools");

            if (!Directory.Exists(versionsDir)) Directory.CreateDirectory(versionsDir);
            if (!Directory.Exists(Path.Combine(localRoot, "config"))) Directory.CreateDirectory(Path.Combine(localRoot, "config"));
            if (!Directory.Exists(toolsDir)) Directory.CreateDirectory(toolsDir);

            string portableCfg = Path.Combine(exeDir, "config", "clientes.json");
            if (!File.Exists(configFile) && File.Exists(portableCfg) &&
                !string.Equals(portableCfg, configFile, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Copy(portableCfg, configFile); } catch { }
            }

            PathHelper.EnsureEmbeddedTools(toolsDir);
            PathHelper.GetPermanentExePath();
        }

        private void InitializeWindow()
        {
            Title = "TOTVS WebAgent Manager";
            Width = 920;
            Height = 720;
            MinWidth = 760;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = AppleTheme.InterfaceFont;

            try
            {
                using (Stream iconStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                {
                    if (iconStream != null)
                    {
                        Icon = BitmapFrame.Create(iconStream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    }
                }
            }
            catch { }
        }

        private Button BuildWindowLayout(string search = "")
        {
            Background = AppleTheme.WindowBackground;
            Foreground = AppleTheme.PrimaryText;

            Grid mainGrid = new Grid();
            mainGrid.Margin = new Thickness(20);
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Status Banner
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Toolbar
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Cards List
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // 1. ENCABEZADO
            Border headerBorder = new Border
            {
                Background = AppleTheme.CardBackground,
                CornerRadius = new CornerRadius(AppleTheme.CardRadius),
                Padding = new Thickness(20, 15, 20, 15),
                Margin = new Thickness(0, 0, 0, 14),
                BorderBrush = AppleTheme.SubtleBorder,
                BorderThickness = new Thickness(1)
            };
            StackPanel headerStack = new StackPanel();
            TextBlock titleTxt = new TextBlock
            {
                Text = "TOTVS Protheus - Gestor de WebAgent",
                FontSize = AppleTheme.Title,
                FontWeight = FontWeights.Bold,
                Foreground = AppleTheme.PrimaryText
            };
            TextBlock subTxt = new TextBlock
            {
                Text = "Clientes, ambientes y agentes de Windows",
                FontSize = 13,
                Foreground = AppleTheme.SecondaryText,
                Margin = new Thickness(0, 3, 0, 0)
            };
            headerStack.Children.Add(WithIcon("layers", titleTxt, AppleTheme.SystemBlue, 22));
            headerStack.Children.Add(subTxt);
            var header = new DockPanel();
            bool dark = AppleTheme.IsDarkMode;
            Button btnTheme = WpfControlHelper.CreateGhostButton(dark ? "Claro" : "Oscuro", dark ? "sun" : "moon");
            btnTheme.ToolTip = "Cambiar entre modo claro y modo oscuro";
            btnTheme.Margin = new Thickness(12, 0, 0, 0);
            btnTheme.VerticalAlignment = VerticalAlignment.Center;
            btnTheme.Click += (s, e) => ToggleTheme();
            DockPanel.SetDock(btnTheme, Dock.Right);
            header.Children.Add(btnTheme);
            header.Children.Add(headerStack);
            headerBorder.Child = header;
            Grid.SetRow(headerBorder, 0);
            mainGrid.Children.Add(headerBorder);

            // 2. BANNER DE ESTADO ACTUAL (TIEMPO REAL EN WINDOWS)
            Border statusBorder = new Border
            {
                Background = AppleTheme.CardBackground,
                CornerRadius = new CornerRadius(AppleTheme.CardRadius),
                Padding = new Thickness(18, 14, 18, 14),
                Margin = new Thickness(0, 0, 0, 14),
                BorderBrush = AppleTheme.SubtleBorder,
                BorderThickness = new Thickness(1)
            };
            Grid statusGrid = new Grid();
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            statusIconCircle = new Border
            {
                Background = AppleTheme.SuccessTintBackground,
                CornerRadius = new CornerRadius(20),
                Width = 40,
                Height = 40,
                Margin = new Thickness(0, 0, 14, 0)
            };
            statusIconCircle.Child = AppleTheme.CreateVectorIcon("check", 19, AppleTheme.SuccessStatusText);
            Grid.SetColumn(statusIconCircle, 0);
            statusGrid.Children.Add(statusIconCircle);

            StackPanel statusInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel line1 = new StackPanel { Orientation = Orientation.Horizontal };
            line1.Children.Add(new TextBlock { Text = "Agentes en Windows: ", FontSize = 13, Foreground = AppleTheme.SecondaryText });
            txtActiveBadge = new TextBlock { Text = "Cargando...", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = AppleTheme.SuccessStatusText };
            line1.Children.Add(txtActiveBadge);
            statusInfo.Children.Add(line1);

            txtActiveDetails = new TextBlock
            {
                Text = "Verificando procesos y puertos en Windows...",
                FontSize = 12,
                Foreground = AppleTheme.SecondaryText,
                Margin = new Thickness(0, 2, 0, 0)
            };
            statusInfo.Children.Add(txtActiveDetails);
            Grid.SetColumn(statusInfo, 1);
            statusGrid.Children.Add(statusInfo);

            Button btnRefresh = WpfControlHelper.CreateSecondaryButton("Actualizar estado", "refresh");
            btnRefresh.Click += (s, e) => { ScanAllVersions(); RefreshUI(); ShowToast("Estado actualizado."); };
            Grid.SetColumn(btnRefresh, 2);
            statusGrid.Children.Add(btnRefresh);

            statusBorder.Child = statusGrid;
            Grid.SetRow(statusBorder, 1);
            mainGrid.Children.Add(statusBorder);

            // 3. BUSCADOR Y BARRA DE BOTONES (TOOLBAR)
            StackPanel toolbarSection = new StackPanel
            {
                Margin = new Thickness(0, 0, 0, 14)
            };

            Border searchBorder = new Border
            {
                Background = AppleTheme.CardBackground,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 10),
                BorderBrush = AppleTheme.SubtleBorder,
                BorderThickness = new Thickness(1)
            };
            Grid searchGrid = new Grid();
            searchGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            searchGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock searchLabel = new TextBlock
            {
                Text = "Buscar:",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = AppleTheme.PrimaryText,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            searchGrid.Children.Add(WithIcon("search", searchLabel, AppleTheme.SecondaryText));

            txtSearch = WpfControlHelper.CreateStyledTextBox(initialText: search);
            txtSearch.MaxLength = 200;
            txtSearch.ToolTip = "Busca por nombre de cliente, ambiente o dirección IP/URL.";
            Grid.SetColumn(txtSearch, 1);
            searchGrid.Children.Add(txtSearch);

            Button btnClearSearch = WpfControlHelper.CreateGhostButton("Limpiar", "close");
            btnClearSearch.Margin = new Thickness(8, 0, 0, 0);
            btnClearSearch.IsEnabled = !string.IsNullOrWhiteSpace(search);
            btnClearSearch.Opacity = btnClearSearch.IsEnabled ? 1.0 : 0.55;
            btnClearSearch.Click += (s, e) =>
            {
                txtSearch.Clear();
                txtSearch.Focus();
            };
            Grid.SetColumn(btnClearSearch, 2);
            searchGrid.Children.Add(btnClearSearch);

            txtSearchSummary = new TextBlock
            {
                Text = "Todos los clientes",
                FontSize = 12,
                Foreground = AppleTheme.SecondaryText,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0)
            };
            StackPanel searchSummaryPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 6, 0, 0)
            };
            searchSummaryPanel.Children.Add(txtSearchSummary);
            btnToggleAllClients = WpfControlHelper.CreateGhostButton("Colapsar todo", "chevron-down");
            btnToggleAllClients.Margin = new Thickness(8, 0, 0, 0);
            btnToggleAllClients.Padding = new Thickness(8, 5, 8, 5);
            btnToggleAllClients.FontSize = 11;
            btnToggleAllClients.Click += (s, e) =>
            {
                var visibleClients = GetVisibleClients();
                bool expand = visibleClients.All(c => collapsedClientKeys.Contains(GetClientKey(c)));
                foreach (var client in visibleClients)
                {
                    if (expand) collapsedClientKeys.Remove(GetClientKey(client));
                    else collapsedClientKeys.Add(GetClientKey(client));
                }
                RefreshUI(false);
            };
            searchSummaryPanel.Children.Add(btnToggleAllClients);
            Grid.SetRow(searchSummaryPanel, 1);
            Grid.SetColumn(searchSummaryPanel, 1);
            Grid.SetColumnSpan(searchSummaryPanel, 3);
            searchGrid.Children.Add(searchSummaryPanel);

            txtSearch.TextChanged += (s, e) =>
            {
                bool hasSearch = !string.IsNullOrWhiteSpace(txtSearch.Text);
                btnClearSearch.IsEnabled = hasSearch;
                btnClearSearch.Opacity = hasSearch ? 1.0 : 0.55;
                RefreshUI(false);
            };

            searchBorder.Child = searchGrid;
            toolbarSection.Children.Add(searchBorder);

            WrapPanel toolbar = new WrapPanel
            {
                Orientation = Orientation.Horizontal
            };

            Button btnNewClient = WpfControlHelper.CreatePrimaryButton("Nuevo Cliente", "plus");
            btnNewClient.Padding = new Thickness(16, 9, 16, 9);
            btnNewClient.Click += (s, e) => OpenClientDialog(null);
            toolbar.Children.Add(btnNewClient);

            Button btnScan = WpfControlHelper.CreateSecondaryButton("Escanear equipo", "search");
            btnScan.Margin = new Thickness(10, 0, 0, 0);
            btnScan.Click += (s, e) => {
                int found = ScanAllVersions();
                RefreshUI();
                AppleDialog.ShowInfo(this, "Se encontraron " + detectedVersions.Count + " versiones de WebAgent listas y protegidas.", "Escaneo Completo");
            };
            toolbar.Children.Add(btnScan);

            Button btnImport = WpfControlHelper.CreateSecondaryButton("Importar Instalador (.exe)", "download");
            btnImport.Margin = new Thickness(10, 0, 0, 0);
            btnImport.Click += (s, e) => ImportInstallerManual();
            toolbar.Children.Add(btnImport);

            Button btnExport = WpfControlHelper.CreateSecondaryButton("Exportar Config (TI)", "external");
            btnExport.Margin = new Thickness(10, 0, 0, 0);
            btnExport.ToolTip = "Exporta todos los clientes y ambientes a un archivo JSON para compartir con el equipo.";
            btnExport.Click += (s, e) => ExportConfiguration();
            toolbar.Children.Add(btnExport);

            Button btnImportCfg = WpfControlHelper.CreateSecondaryButton("Importar Config", "download");
            btnImportCfg.Margin = new Thickness(10, 0, 0, 0);
            btnImportCfg.ToolTip = "Importa un archivo JSON de clientes y ambientes generado por TI o compañeros.";
            btnImportCfg.Click += (s, e) => ImportConfiguration();
            toolbar.Children.Add(btnImportCfg);

            Button btnKillIdle = WpfControlHelper.CreateGhostButton("Limpiar puertos libres", "settings");
            btnKillIdle.Margin = new Thickness(10, 0, 0, 0);
            btnKillIdle.ToolTip = "Cierra procesos en espera sin desconectar los que tienen una pestaña activa.";
            btnKillIdle.Click += (s, e) => {
                int killed = PortProcessHelper.KillUnconnectedWebAgents();
                RefreshUI();
                ShowToast("Se limpiaron " + killed + " procesos inactivos.");
            };
            toolbar.Children.Add(btnKillIdle);

            toolbarSection.Children.Add(toolbar);
            Grid.SetRow(toolbarSection, 2);
            mainGrid.Children.Add(toolbarSection);

            // 4. LISTA DE TARJETAS DE CLIENTES Y AMBIENTES
            cardsScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly,
                Margin = new Thickness(0, 0, 0, 14)
            };
            cardsPanel = new StackPanel { Orientation = Orientation.Vertical };
            cardsScroll.Content = cardsPanel;
            Grid.SetRow(cardsScroll, 3);
            mainGrid.Children.Add(cardsScroll);

            // 5. BARRA INFERIOR (FOOTER)
            Border footerBorder = new Border
            {
                Background = AppleTheme.CardBackground,
                CornerRadius = new CornerRadius(AppleTheme.CardRadius),
                Padding = new Thickness(16, 10, 16, 10),
                BorderBrush = AppleTheme.SubtleBorder,
                BorderThickness = new Thickness(1)
            };
            Grid footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            txtToast = new TextBlock
            {
                Text = "Listo para operar.",
                FontSize = 12,
                Foreground = AppleTheme.SecondaryText,
                VerticalAlignment = VerticalAlignment.Center
            };
            txtToast.TextWrapping = TextWrapping.Wrap;
            txtToast.Margin = new Thickness(0, 0, 12, 0);
            footerGrid.Children.Add(WithIcon("info", txtToast, AppleTheme.SecondaryText));

            StackPanel footerButtons = new StackPanel { Orientation = Orientation.Horizontal };

            Button btnUninstall = WpfControlHelper.CreateGhostButton("Desinstalar", "trash", true);
            btnUninstall.Margin = new Thickness(0, 0, 8, 0);
            btnUninstall.ToolTip = "Desinstala WebAgent Manager y limpia accesos directos, protocolo URL y archivos creados.";
            btnUninstall.Click += (s, e) => ConfirmAndUninstall();
            updateButton = WpfControlHelper.CreateSecondaryButton("Buscar actualizaciones", "refresh");
            updateButton.Margin = new Thickness(0, 0, 8, 0);
            updateButton.Click += OnUpdateClick;
            if (updateProgressLabel == null)
                ResetUpdateButton();
            else
                SetUpdateProgress(updateProgressLabel, updateProgressIcon);
            footerButtons.Children.Add(updateButton);
            footerButtons.Children.Add(btnUninstall);

            Button btnKillAll = WpfControlHelper.CreateGhostButton("Detener todos los agentes", "stop", true);
            btnKillAll.ToolTip = "Finaliza todos los procesos web-agent.exe que se estén ejecutando en Windows.";
            btnKillAll.Click += (s, e) => {
                if (AppleDialog.Confirm(this, "¿Deseas cerrar todos los procesos de WebAgent que se estén ejecutando en Windows?", "Confirmar detención total",
                    "Detener todos", "Cancelar", kind: AppleDialogKind.Warning, isDestructive: true))
                {
                    StopAllWebAgents();
                    RefreshUI();
                    ShowToast("Todos los agentes en Windows fueron detenidos.");
                }
            };
            footerButtons.Children.Add(btnKillAll);

            Grid.SetColumn(footerButtons, 1);
            footerGrid.Children.Add(footerButtons);

            footerBorder.Child = footerGrid;
            Grid.SetRow(footerBorder, 4);
            mainGrid.Children.Add(footerBorder);

            Content = mainGrid;
            return btnTheme;
        }

        private void ToggleTheme()
        {
            string search = txtSearch.Text;
            double scrollOffset = cardsScroll.VerticalOffset;
            AppleTheme.ToggleDarkMode();
            AppleTheme.SaveThemePreference(Path.GetDirectoryName(configFile), AppleTheme.IsDarkMode);
            Button themeButton = BuildWindowLayout(search);
            RefreshUI(false);
            cardsScroll.ScrollToVerticalOffset(scrollOffset);
            themeButton.Focus();

            string message = AppleTheme.IsDarkMode ? "Modo oscuro activado." : "Modo claro activado.";
            ShowToast(message);
            TextBlock toast = txtToast;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                if (toast.Text == message) toast.Text = "";
            };
            timer.Start();
        }

        private async void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnWindowLoaded;
            await CheckForUpdatesAsync(false);
        }

        private async Task CheckForUpdatesAsync(bool manual)
        {
            SetUpdateProgress("Buscando…", "refresh");
            try
            {
                var release = await UpdateService.CheckForUpdatesAsync();
                if (!string.IsNullOrWhiteSpace(release.ErrorMessage))
                {
                    if (manual)
                    {
                        const int maxErrorLength = 200;
                        string error = release.ErrorMessage.Trim();
                        if (error.Length > maxErrorLength)
                        {
                            int end = error.LastIndexOf(' ', maxErrorLength - 1);
                            error = error.Substring(0, end >= maxErrorLength / 2 ? end : maxErrorLength - 1)
                                .TrimEnd() + "…";
                        }
                        ShowToast("No se pudieron buscar actualizaciones: " + error);
                    }
                }
                else if (release.IsUpdateAvailable)
                {
                    availableUpdate = release;
                    ResetUpdateButton();
                    if (!manual && !string.Equals(promptedUpdateTag, release.TagName, StringComparison.OrdinalIgnoreCase))
                    {
                        promptedUpdateTag = release.TagName;
                        if (AppleDialog.Confirm(this, "Hay una nueva versión disponible (" + release.TagName
                            + ") de TOTVS WebAgent Manager.\n\n¿Deseas actualizar ahora? Tu configuración y versiones de WebAgent se conservarán intactas.",
                            "Actualización disponible", "Actualizar ahora", "Más tarde", AppleDialogKind.Question, false))
                            await InstallUpdateAsync(release);
                    }
                }
                else if (manual)
                    ShowToast("Ya tienes la versión más reciente.");
            }
            finally
            {
                ResetUpdateButton();
            }
        }

        private async void OnUpdateClick(object sender, RoutedEventArgs e)
        {
            if (!updateButton.IsEnabled) return;
            var release = availableUpdate;
            if (release == null)
            {
                await CheckForUpdatesAsync(true);
                return;
            }

            if (!AppleDialog.Confirm(this, "Se descargará " + release.TagName
                + ". La aplicación se cerrará y volverá a abrirse al terminar.",
                "Actualizar WebAgent Manager", "Actualizar ahora", "Más tarde", AppleDialogKind.Question, false))
                return;

            await InstallUpdateAsync(release);
        }

        private async Task InstallUpdateAsync(UpdateReleaseInfo release)
        {
            SetUpdateProgress("Descargando…", "download");
            IProgress<int> progress = new Progress<int>(percentage =>
            {
                if (!updateButton.IsEnabled)
                    SetUpdateProgress(percentage == 100 ? "Abriendo instalador…"
                        : "Descargando " + percentage + "%", "download");
            });
            try
            {
                var result = await UpdateService.DownloadAndStartInstallerAsync(release, progress.Report);
                if (result.Success)
                    Application.Current.Shutdown();
                else
                    AppleDialog.ShowWarning(this, "No se pudo instalar la actualización:\n" + result.ErrorMessage,
                        "Actualización");
            }
            finally
            {
                ResetUpdateButton();
            }
        }

        private void ResetUpdateButton()
        {
            updateProgressLabel = null;
            updateProgressIcon = null;
            string label = availableUpdate == null ? "Buscar actualizaciones"
                : "Actualizar (v" + availableUpdate.TagName.TrimStart('v', 'V') + ")";
            SetButtonLabel(updateButton, label, availableUpdate == null ? "refresh" : "download");
            updateButton.IsEnabled = true;
        }

        private void SetUpdateProgress(string label, string icon)
        {
            updateProgressLabel = label;
            updateProgressIcon = icon;
            SetButtonLabel(updateButton, label, icon);
            updateButton.IsEnabled = false;
        }

        private static void SetButtonLabel(Button button, string label, string icon)
        {
            button.Content = WithIcon(icon, new TextBlock { Text = label }, button.Foreground);
            System.Windows.Automation.AutomationProperties.SetName(button, label);
        }

        private static Grid WithIcon(string icon, FrameworkElement content, Brush color, double size = 16)
        {
            var row = new Grid { VerticalAlignment = VerticalAlignment.Center };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var glyph = AppleTheme.CreateVectorIcon(icon, size, color);
            glyph.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(glyph);
            Grid.SetColumn(content, 1);
            row.Children.Add(content);
            return row;
        }


        // ================= ESCANEO Y GESTIÓN DE VERSIONES =================
        public int ScanAllVersions()
        {
            detectedVersions = InstallerExtractor.ScanAllVersions(versionsDir, exeDir, toolsDir);
            return detectedVersions.Count;
        }

        private bool isImportingInstaller = false;

        private async void ImportInstallerManual()
        {
            if (isImportingInstaller)
            {
                ShowToast("Ya hay una importación en curso...");
                return;
            }

            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "Seleccionar Instalador Oficial de WebAgent (.exe)";
            dlg.Filter = "Instaladores WebAgent (*.exe)|*.exe|Todos los archivos (*.*)|*.*";
            if (dlg.ShowDialog() != true) return;

            string installerFile = dlg.FileName;
            string folderName = "";
            Match m = Regex.Match(Path.GetFileName(installerFile), @"web-agent-([0-9.]+)-windows-(x64|x86)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                folderName = "web-agent-" + m.Groups[1].Value + "-" + m.Groups[2].Value.ToLower();
            }
            else
            {
                folderName = "web-agent-importado-" + DateTime.Now.ToString("yyyyMMdd");
            }

            isImportingInstaller = true;
            Cursor = Cursors.Wait;
            ShowToast("Importando instalador " + Path.GetFileName(installerFile) + "...");

            try
            {
                var result = await System.Threading.Tasks.Task.Run(() =>
                    InstallerExtractor.ExtractInstallerDetailed(toolsDir, versionsDir, installerFile, folderName, true));

                SyncRegistryWithActiveClients();

                if (!result.Success && result.MissingSevenZip)
                {
                    string baseErr = !string.IsNullOrWhiteSpace(result.ErrorMessage)
                        ? result.ErrorMessage
                        : "No se encontró 7z.exe ni 7-Zip instalado.";
                    bool install7Zip = AppleDialog.Confirm(this,
                        baseErr + "\n\n¿Deseas intentar instalar 7-Zip oficial ahora mediante Windows (winget) y reintentar la importación?",
                        "Falta 7-Zip para extraer instalador",
                        "Instalar 7-Zip", "Cancelar");

                    if (install7Zip)
                    {
                        ShowToast("Instalando 7-Zip oficial via winget...");
                        bool installed7z = await System.Threading.Tasks.Task.Run(() =>
                        {
                            try
                            {
                                using (var pw = Process.Start(new ProcessStartInfo
                                {
                                    FileName = "winget",
                                    Arguments = "install -e --id 7zip.7zip --silent --accept-source-agreements --accept-package-agreements",
                                    CreateNoWindow = false,
                                    UseShellExecute = true
                                }))
                                {
                                    if (pw == null) return false;
                                    pw.WaitForExit(120000);
                                    return !string.IsNullOrEmpty(PathHelper.Resolve7zExe(toolsDir));
                                }
                            }
                            catch { return false; }
                        });

                        if (installed7z)
                        {
                            ShowToast("Reintentando extracción con 7-Zip...");
                            result = await System.Threading.Tasks.Task.Run(() =>
                                InstallerExtractor.ExtractInstallerDetailed(toolsDir, versionsDir, installerFile, folderName, true));
                            SyncRegistryWithActiveClients();
                        }
                    }
                }

                if (result.Success)
                {
                    ScanAllVersions();
                    RefreshUI();
                    string importedName = !string.IsNullOrEmpty(result.ResolvedFolderName) ? result.ResolvedFolderName : folderName;
                    string extraNote = result.UsedSilentFallback
                        ? "\n(Se importó usando el instalador silencioso nativo porque no se encontró 7z.exe en la PC)."
                        : "";
                    ShowToast("Versión " + importedName + " importada.");
                    AppleDialog.ShowSuccess(this, "La versión " + importedName + " fue importada exitosamente y ya está disponible en tu lista." + extraNote, "Importación Exitosa");
                }
                else
                {
                    string errMsg = !string.IsNullOrWhiteSpace(result.ErrorMessage)
                        ? result.ErrorMessage
                        : "No se pudo extraer el instalador seleccionado. Asegúrate de que sea un archivo de instalación oficial de WebAgent.";
                    ShowToast("Error al importar instalador.");
                    AppleDialog.ShowError(this, errMsg, "Error al importar instalador");
                }
            }
            finally
            {
                Cursor = null;
                isImportingInstaller = false;
            }
        }

        private void ConfirmAndUninstall()
        {
            bool confirm = AppleDialog.Confirm(this,
                "¿Deseas desinstalar WebAgent Manager de esta PC?\n\n" +
                "Se detendrán los procesos web-agent.exe activos y se eliminarán los accesos directos, temporales y el registro del protocolo URL 'web-agent:'.",
                "Desinstalar WebAgent Manager",
                "Desinstalar", "Cancelar", kind: AppleDialogKind.Warning, isDestructive: true);
            if (!confirm) return;

            bool? deleteAll = AppleDialog.Choose(this,
                "¿Deseas eliminar también todos los archivos guardados (tu lista clientes.json y todas las versiones extraídas de WebAgent)?\n\n" +
                "• Borrar todo elimina %LOCALAPPDATA%\\Programs\\WebAgentManager.\n" +
                "• Conservar datos desinstala la app y limpia accesos directos y registro, conservando config\\ y versions\\.",
                "Limpieza de archivos y configuraciones", "Borrar todo", "Conservar datos", "Cancelar");
            if (!deleteAll.HasValue) return;
            try
            {
                if (statusTimer != null) statusTimer.Stop();
                UninstallService.ExecuteCleanUninstall(deleteAll.Value);
                AppleDialog.ShowSuccess(this, "Desinstalación iniciada. La aplicación se cerrará y limpiará los archivos en unos segundos.",
                    "Desinstalación completada");
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                AppleDialog.ShowError(this, "No se pudo completar la desinstalación:\n" + ex.Message, "Error");
            }
        }

        // ================= GESTIÓN DE CLIENTES Y AMBIENTES =================
        private void LoadClients()
        {
            clients = ConfigService.LoadClients(configFile);
        }

        public void SaveClients()
        {
            try
            {
                ConfigService.SaveClients(configFile, clients);
            }
            catch (Exception ex)
            {
                AppleDialog.ShowError(this, "Error al guardar clientes: " + ex.Message, "Error");
            }
        }

        private void ExportConfiguration()
        {
            try
            {
                SaveFileDialog sfd = new SaveFileDialog
                {
                    Title = "Exportar Configuración de Ambientes Protheus (TI)",
                    FileName = "ambientes_protheus_webagent.json",
                    Filter = "Archivo JSON (*.json)|*.json|Todos los archivos (*.*)|*.*",
                    DefaultExt = ".json"
                };
                if (sfd.ShowDialog() == true)
                {
                    ConfigService.ExportConfiguration(clients, sfd.FileName);
                    ShowToast("Configuración exportada correctamente.");
                    AppleDialog.ShowSuccess(this, "Configuración de ambientes exportada exitosamente a:\n" + sfd.FileName + "\n\nEste archivo contiene todos los clientes, ambientes, versiones y puertos.\nPuedes compartirlo con el equipo para que lo importen con 1 clic.", "Exportación Exitosa");
                }
            }
            catch (Exception ex)
            {
                AppleDialog.ShowError(this, "Error al exportar configuración: " + ex.Message, "Error");
            }
        }

        private void ImportConfiguration()
        {
            try
            {
                OpenFileDialog ofd = new OpenFileDialog
                {
                    Title = "Importar Configuración de Ambientes Protheus",
                    Filter = "Archivo JSON (*.json)|*.json|Todos los archivos (*.*)|*.*"
                };
                if (ofd.ShowDialog() == true)
                {
                    int addedClients, addedEnvs, updatedEnvs;
                    ConfigService.ImportConfiguration(ofd.FileName, clients, out addedClients, out addedEnvs, out updatedEnvs);

                    SaveClients();
                    SyncRegistryWithActiveClients();
                    RefreshUI();
                    ShowToast("Configuración importada exitosamente.");
                    AppleDialog.ShowSuccess(this, string.Format("Configuración importada exitosamente:\n- {0} cliente(s) nuevo(s)\n- {1} ambiente(s) nuevo(s)\n- {2} ambiente(s) actualizados\n\nTodos los puertos y versiones ya quedaron listos.", addedClients, addedEnvs, updatedEnvs), "Importación Exitosa");
                }
            }
            catch (Exception ex)
            {
                AppleDialog.ShowError(this, "Error al importar configuración: " + ex.Message, "Error");
            }
        }

        private void SyncRegistryWithActiveClients()
        {
            RegistryService.SyncRegistryWithActiveClients(clients);
        }

        public async void StartEnvironment(EnvironmentItem env)
        {
            string targetFolder = env.VersionFolder;
            string targetExe = SmartRouter.ResolveVersionExecutable(targetFolder);
            if (string.IsNullOrEmpty(targetExe) || !File.Exists(targetExe))
            {
                AppleDialog.ShowWarning(this, "No se encontró el ejecutable de la versión: " + targetFolder + ".\nUsa el botón 'Importar Instalador (.exe)' para agregarla.", "Versión no encontrada");
                return;
            }

            BinaryPatcher.DisableAutoUpdate(targetExe);

            int port = SmartRouter.ResolvePrimaryAgentPort(env);
            if (port <= 0) port = 21021;

            if (!startingPorts.Add(port))
            {
                ShowToast("El puerto " + port + " ya se está iniciando...");
                return;
            }

            try
            {
                var prepResult = await System.Threading.Tasks.Task.Run(() =>
                {
                    // 1. Limpiar cualquier WebAgent rogue (ej: el que inicia por defecto en el puerto 21021 o desde Programs\web-agent)
                    var allRunningPorts = PortProcessHelper.GetWebAgentPorts();
                    foreach (var rogue in allRunningPorts)
                    {
                        if (rogue.Port == 21021 || (!string.IsNullOrEmpty(rogue.ExecutablePath) && rogue.ExecutablePath.IndexOf("Programs\\web-agent\\", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            PortProcessHelper.TryKillProcessByIdSafe(rogue.Pid);
                        }
                    }

                    // 2. Revisar si ya hay algún proceso (web-agent u otra aplicación) escuchando en este puerto
                    var listeners = PortProcessHelper.GetListeningProcessesOnPort(port);
                    bool killedSamePort = false;
                    foreach (var listener in listeners)
                    {
                        if (listener.IsWebAgent)
                        {
                            if (!string.IsNullOrEmpty(listener.ExecutablePath) &&
                                string.Equals(listener.ExecutablePath, targetExe, StringComparison.OrdinalIgnoreCase))
                            {
                                return new { Status = "ALREADY_RUNNING", BlockingProcess = listener, SocketError = 0 };
                            }
                            if (PortProcessHelper.TryKillProcessByIdSafe(listener.Pid))
                            {
                                killedSamePort = true;
                            }
                        }
                    }

                    if (killedSamePort)
                    {
                        PortProcessHelper.WaitForPortFree(port, 2000);
                    }

                    var remaining = PortProcessHelper.GetListeningProcessesOnPort(port);
                    if (remaining.Count > 0)
                    {
                        return new { Status = "PORT_BLOCKED", BlockingProcess = remaining[0], SocketError = 0 };
                    }

                    int bindErr;
                    if (!PortProcessHelper.CanBindLocalPort(port, out bindErr))
                    {
                        return new { Status = "PORT_RESERVED_OS", BlockingProcess = (PortProcessHelper.ListeningPortInfo)null, SocketError = bindErr };
                    }

                    return new { Status = "READY", BlockingProcess = (PortProcessHelper.ListeningPortInfo)null, SocketError = 0 };
                });

                if (prepResult.Status == "ALREADY_RUNNING")
                {
                    ShowToast("El agente ya está en ejecución en el puerto " + port + ".");
                    await UpdateAllLiveStatusesAsync();
                    return;
                }

                if (prepResult.Status == "PORT_RESERVED_OS")
                {
                    if (prepResult.SocketError == 10013)
                    {
                        if (!await OfferPortRepairAsync(port))
                        {
                            await UpdateAllLiveStatusesAsync();
                            return;
                        }
                    }
                    else
                    {
                        AppleDialog.ShowWarning(this, "Windows no permitió abrir el puerto " + port
                            + " (SocketError " + prepResult.SocketError + ").", "Puerto no disponible");
                        await UpdateAllLiveStatusesAsync();
                        return;
                    }
                }

                if (prepResult.Status == "PORT_BLOCKED" && prepResult.BlockingProcess != null)
                {
                    var blk = prepResult.BlockingProcess;
                    string detail = blk.IsWebAgent
                        ? "Ya hay otro proceso web-agent.exe (PID " + blk.Pid + ") ocupando el puerto " + port + " y no se pudo cerrar automáticamente (probablemente se ejecuta como Administrador o en otra sesión)."
                        : "El puerto " + port + " ya está ocupado por el proceso '" + blk.ProcessName + "' (PID " + blk.Pid + ").";
                    AppleDialog.ShowWarning(this, detail + "\n\nCiérralo desde el Administrador de tareas o cambia el puerto del agente en este ambiente para evitar el error 'Could not initialize!'.",
                        "Puerto " + port + " ocupado");
                    await UpdateAllLiveStatusesAsync();
                    return;
                }

                if (SmartRouter.IsPortLaunchLocked(port, targetExe))
                {
                    ShowToast("WebAgent ya se inició hace un instante en el puerto " + port + ".");
                    return;
                }

                SmartRouter.WritePortLaunchLock(port, targetExe);

                Process.Start(new ProcessStartInfo
                {
                    FileName = targetExe,
                    Arguments = "web-agent:?port=" + port,
                    WorkingDirectory = Path.GetDirectoryName(targetExe),
                    UseShellExecute = true
                });
                ShowToast("Iniciando WebAgent en puerto " + port + "...");
            }
            catch (Exception ex)
            {
                AppleDialog.ShowError(this, "Error al iniciar WebAgent: " + ex.Message, "Error");
            }
            finally
            {
                startingPorts.Remove(port);
            }

            await System.Threading.Tasks.Task.Delay(500);
            await UpdateAllLiveStatusesAsync();
        }

        private async Task<bool> OfferPortRepairAsync(int port)
        {
            if (isRepairingPorts)
            {
                ShowToast("Ya hay una reparación de puertos en curso.");
                return false;
            }

            isRepairingPorts = true;
            try
            {
                if (!ConfirmPortRepair(port)) return false;

                ShowToast("Reparando el puerto " + port + "…");
                var result = await Task.Run(() => PortProtectionService.RepairAndProtectPorts(port, configFile));
                if (result.WasCancelled)
                {
                    ShowToast("Se canceló la solicitud de administrador.");
                    return false;
                }
                if (result.CanBindAfterRepair)
                {
                    AppleDialog.ShowSuccess(this, result.Message, "Puerto " + port + " reparado");
                    ShowToast("Puerto " + port + " liberado. Reintentando el inicio…");
                    return true;
                }

                ShowToast("El puerto " + port + " sigue sin estar disponible.");
                AppleDialog.ShowWarning(this, result.Message, "No se pudo liberar el puerto " + port);
                return false;
            }
            finally
            {
                isRepairingPorts = false;
            }
        }

        private bool ConfirmPortRepair(int port)
        {
            return AppleDialog.Confirm(this, "Windows denegó el acceso al puerto " + port
                + " (Error 10013). La reparación ajustará las reservas de puertos y reiniciará WinNAT. "
                + "Windows solicitará permisos de administrador.",
                "Puerto " + port + " reservado por Windows",
                "Liberar y proteger puertos ahora (Admin)", "Cancelar", AppleDialogKind.Warning);
        }

        public async void StopEnvironment(EnvironmentItem env)
        {
            int port = SmartRouter.ResolvePrimaryAgentPort(env);

            if (port > 0)
            {
                var ports = PortProcessHelper.GetWebAgentPorts();
                var existing = ports.FirstOrDefault(p => p.Port == port);
                if (existing != null)
                {
                    bool killed = PortProcessHelper.TryKillProcessByIdSafe(existing.Pid);
                    if (killed)
                        ShowToast("WebAgent en puerto " + port + " detenido.");
                    else
                        AppleDialog.ShowWarning(this, "No se pudo detener WebAgent en puerto " + port + " (PID " + existing.Pid + "). Si se ejecuta como Administrador, ciérralo desde el Administrador de tareas.", "Permisos insuficientes");
                }
            }
            await System.Threading.Tasks.Task.Delay(300);
            await UpdateAllLiveStatusesAsync();
        }

        public async void StopAllWebAgents()
        {
            foreach (var proc in Process.GetProcessesByName("web-agent"))
            {
                try { proc.Kill(); proc.WaitForExit(1000); } catch { }
            }
            ShowToast("Todos los procesos de WebAgent han sido detenidos.");
            await System.Threading.Tasks.Task.Delay(300);
            await UpdateAllLiveStatusesAsync();
        }

        // ================= VISTA Y TARJETAS EN TIEMPO REAL =================
        private void UpdateStatusBannerWithPorts(List<PortProcessHelper.PortOwnerInfo> activePorts)
        {
            if (activePorts == null) activePorts = new List<PortProcessHelper.PortOwnerInfo>();
            var runningEnvsList = new List<string>();

            foreach (var po in activePorts)
            {
                bool matched = false;
                foreach (var c in clients)
                {
                    if (c.Environments == null) continue;
                    foreach (var e in c.Environments)
                    {
                        if (SmartRouter.EnvironmentMatchesPort(e, po.Port))
                        {
                            runningEnvsList.Add(string.Format("{0} > {1} (Port {2})", c.Name, e.Name, po.Port));
                            matched = true;
                            break;
                        }
                    }
                    if (matched) break;
                }
                if (!matched)
                {
                    if (po.Port == 21021)
                    {
                        runningEnvsList.Add("WebAgent Genérico TOTVS (Port 21021)");
                    }
                    else
                    {
                        runningEnvsList.Add("WebAgent activo (Port " + po.Port + ")");
                    }
                }
            }

            if (runningEnvsList.Count > 0)
            {
                bool hasRogue21021 = activePorts.Any(p => p.Port == 21021);
                statusIconCircle.Background = hasRogue21021 ? AppleTheme.WarningTintBackground : AppleTheme.SuccessTintBackground;
                statusIconCircle.Child = AppleTheme.CreateVectorIcon(hasRogue21021 ? "bolt" : "check", 19,
                    hasRogue21021 ? AppleTheme.WarningText : AppleTheme.SuccessStatusText);

                txtActiveBadge.Text = string.Join("  \u2022  ", runningEnvsList.ToArray());
                txtActiveBadge.Foreground = hasRogue21021 ? AppleTheme.WarningText : AppleTheme.SuccessStatusText;

                if (hasRogue21021 && !activePorts.Any(p => p.Port != 21021))
                {
                    txtActiveDetails.Text = "Detectado instalador genérico en puerto 21021. Para entrar a Maprial BIB u otro ambiente, pulsa 'Iniciar' en su tarjeta.";
                }
                else
                {
                    txtActiveDetails.Text = string.Format("Tienes {0} proceso(s) de WebAgent en ejecución real en este equipo.", runningEnvsList.Count);
                }
            }
            else
            {
                statusIconCircle.Background = AppleTheme.SubtleBorder;
                statusIconCircle.Child = AppleTheme.CreateVectorIcon("stop", 19, AppleTheme.SecondaryText);

                txtActiveBadge.Text = "Ninguno (WebAgent en reposo / Detenido)";
                txtActiveBadge.Foreground = AppleTheme.SecondaryText;
                txtActiveDetails.Text = "Los agentes se iniciarán automáticamente al navegar en Protheus o puedes pulsar 'Iniciar' en cualquiera de tus ambientes.";
            }
        }

        private void UpdateEnvironmentCardsWithPorts(List<PortProcessHelper.PortOwnerInfo> activePorts)
        {
            if (activePorts == null) activePorts = new List<PortProcessHelper.PortOwnerInfo>();

            foreach (var b in envBindings)
            {
                int envPort = b.EnvPort;
                PortProcessHelper.PortOwnerInfo po = (envPort > 0) ? activePorts.FirstOrDefault(p => p.Port == envPort) : null;
                bool isRunning = (po != null);
                b.ActiveRail.Background = isRunning ? AppleTheme.ActiveRailBrush : Brushes.Transparent;
                if (b.LastRunning != isRunning)
                {
                    b.LastRunning = isRunning;
                    SetEnvironmentAction(b.ActionBtn, isRunning);
                }

                if (isRunning)
                {

                    b.StatusPill.Background = AppleTheme.SuccessTintBackground;
                    b.StatusTxt.Foreground = AppleTheme.SuccessStatusText;
                    if (po != null && po.HasEstablishedConnection)
                    {
                        b.StatusTxt.Text = "Conectado al Navegador (PID " + po.Pid + ")";
                    }
                    else
                    {
                        b.StatusTxt.Text = "En ejecución (Port " + envPort + " \u2022 PID " + (po != null ? po.Pid.ToString() : "") + ")";
                    }

                }
                else
                {

                    b.StatusPill.Background = AppleTheme.SubtleBorder;
                    b.StatusTxt.Foreground = AppleTheme.SecondaryText;
                    b.StatusTxt.Text = "Detenido";

                }
            }
            foreach (var header in clientHeaderBindings) UpdateClientHeader(header, activePorts);
        }

        private static void SetEnvironmentAction(Button button, bool running)
        {
            button.Tag = running ? "STOP" : "START";
            WpfControlHelper.SetButtonActionState(button, running, running ? "Detener" : "Iniciar", running ? "stop" : "play");
        }

        private static string GetClientKey(ClientItem client)
        {
            return !string.IsNullOrWhiteSpace(client.Id) ? client.Id : "name:" + client.Name;
        }

        private List<ClientItem> GetVisibleClients()
        {
            string search = txtSearch != null ? txtSearch.Text.Trim() : "";
            return clients.Where(c => !string.IsNullOrWhiteSpace(c.Name)
                && UiPresentationHelper.ClientMatchesSearch(c, search)).ToList();
        }

        private void UpdateToggleAllClients()
        {
            if (btnToggleAllClients == null) return;
            var visible = GetVisibleClients();
            bool expand = visible.Count > 0 && visible.All(c => collapsedClientKeys.Contains(GetClientKey(c)));
            SetButtonLabel(btnToggleAllClients, expand ? "Expandir todo" : "Colapsar todo",
                expand ? "chevron-right" : "chevron-down");
            btnToggleAllClients.IsEnabled = visible.Count > 0 && string.IsNullOrWhiteSpace(txtSearch.Text);
            btnToggleAllClients.ToolTip = "Muestra u oculta los ambientes de todos los clientes visibles. Los resultados permanecen visibles durante la búsqueda.";
        }

        private static int GetEnvironmentPort(EnvironmentItem env)
        {
            int port;
            int.TryParse(env.AgentPort, out port);
            if (port <= 0) int.TryParse(SmartRouter.PredictWebAgentPort(env.ServerIp), out port);
            return port;
        }

        private static void UpdateClientHeader(ClientHeaderBinding binding, List<PortProcessHelper.PortOwnerInfo> activePorts)
        {
            int active = binding.Client.Environments == null ? 0 : binding.Client.Environments.Count(env =>
            {
                int port = GetEnvironmentPort(env);
                return port > 0 && activePorts.Any(p => p.Port == port);
            });
            binding.StatusText.Text = (active > 0 ? active + (active == 1 ? " activo · " : " activos · ") : "") + binding.Summary;
            binding.StatusPill.Background = active > 0 ? AppleTheme.SuccessTintBackground : Brushes.Transparent;
            binding.StatusText.Foreground = active > 0 ? AppleTheme.SuccessStatusText : AppleTheme.SecondaryText;
        }

        private void RefreshUI(bool refreshActivePorts = true)
        {
            List<PortProcessHelper.PortOwnerInfo> activePorts = refreshActivePorts
                ? PortProcessHelper.GetWebAgentPorts()
                : lastActivePorts;
            if (activePorts == null) activePorts = new List<PortProcessHelper.PortOwnerInfo>();
            lastActivePorts = activePorts;
            UpdateStatusBannerWithPorts(activePorts);
            cardsPanel.Children.Clear();
            envBindings.Clear();
            clientHeaderBindings.Clear();
            UpdateToggleAllClients();

            string searchText = txtSearch != null ? txtSearch.Text.Trim() : "";

            if (clients.Count == 0)
            {
                if (txtSearchSummary != null) txtSearchSummary.Text = "0 clientes";
                Border emptyState = new Border
                {
                    Background = AppleTheme.CardBackground,
                    CornerRadius = new CornerRadius(AppleTheme.CardRadius),
                    Padding = new Thickness(30),
                    Margin = new Thickness(0, 10, 0, 0),
                    BorderBrush = AppleTheme.SubtleBorder,
                    BorderThickness = new Thickness(1)
                };
                StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                sp.Children.Add(new TextBlock
                {
                    Text = "No tienes ningún cliente registrado todavía.",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = AppleTheme.SecondaryText,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                sp.Children.Add(new TextBlock
                {
                    Text = "Haz clic en 'Nuevo Cliente' para agregar tu primer cliente, o usa 'Importar Config' si TI te compartió un archivo.",
                    FontSize = 13,
                    Foreground = AppleTheme.SecondaryText,
                    Margin = new Thickness(0, 6, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                emptyState.Child = sp;
                cardsPanel.Children.Add(emptyState);
                return;
            }

            int visibleClientCount = 0;
            int visibleEnvironmentCount = 0;

            foreach (var cli in clients)
            {
                if (string.IsNullOrWhiteSpace(cli.Name)) continue;
                if (!UiPresentationHelper.ClientMatchesSearch(cli, searchText)) continue;

                List<EnvironmentItem> visibleEnvironments = UiPresentationHelper.GetVisibleEnvironments(cli, searchText);
                visibleClientCount++;
                visibleEnvironmentCount += visibleEnvironments.Count;
                string clientKey = GetClientKey(cli);
                bool isCollapsed = collapsedClientKeys.Contains(clientKey);
                bool showEnvironments = UiPresentationHelper.ShouldShowEnvironments(isCollapsed, searchText);

                StackPanel cardContent = new StackPanel();
                Border clientCard = WpfControlHelper.CreateCard(cardContent, new Thickness(18, 16, 18, 16));
                clientCard.Margin = new Thickness(2, 2, 4, 14);

                // Cabecera del Cliente
                Grid headerGrid = new Grid();
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                StackPanel titleStack = new StackPanel();
                TextBlock nameTxt = new TextBlock
                {
                    Text = cli.Name,
                    FontSize = 17,
                    FontWeight = FontWeights.Bold,
                    Foreground = AppleTheme.PrimaryText
                };
                titleStack.Children.Add(WithIcon("building", nameTxt, AppleTheme.SystemBlue));

                int countEnv = cli.Environments != null ? cli.Environments.Count : 0;
                string environmentSummary = countEnv + (countEnv == 1 ? " ambiente" : " ambientes");
                if (!string.IsNullOrWhiteSpace(searchText) && visibleEnvironments.Count != countEnv)
                {
                    environmentSummary = visibleEnvironments.Count + " coincidencia(s) de " + countEnv + " ambiente(s)";
                }
                TextBlock subTxt = new TextBlock
                {
                    Text = cli.Description ?? "",
                    FontSize = 12,
                    Foreground = AppleTheme.SecondaryText,
                    Margin = new Thickness(0, 2, 0, 0)
                };
                if (!string.IsNullOrWhiteSpace(cli.Description)) titleStack.Children.Add(subTxt);
                TextBlock headerStatusText = new TextBlock { FontSize = 12 };
                Border headerStatusPill = new Border
                {
                    CornerRadius = new CornerRadius(AppleTheme.BadgeRadius),
                    Padding = new Thickness(6, 2, 6, 2),
                    Margin = new Thickness(0, 3, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Child = headerStatusText
                };
                var headerBinding = new ClientHeaderBinding
                {
                    Client = cli, StatusPill = headerStatusPill, StatusText = headerStatusText,
                    Summary = environmentSummary
                };
                clientHeaderBindings.Add(headerBinding);
                UpdateClientHeader(headerBinding, activePorts);
                titleStack.Children.Add(headerStatusPill);
                Grid.SetColumn(titleStack, 0);
                headerGrid.Children.Add(titleStack);

                StackPanel clientActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                ClientItem curCli = cli;
                string currentClientKey = clientKey;
                Button btnCollapse = WpfControlHelper.CreateGhostButton(
                    showEnvironments ? "Ocultar (" + visibleEnvironments.Count + ")" : "Mostrar (" + countEnv + ")",
                    showEnvironments ? "chevron-down" : "chevron-right");
                btnCollapse.Margin = new Thickness(0, 0, 8, 0);
                btnCollapse.ToolTip = string.IsNullOrWhiteSpace(searchText)
                    ? "Muestra u oculta los ambientes de este cliente."
                    : "Los resultados permanecen visibles mientras hay una búsqueda activa.";
                btnCollapse.IsEnabled = string.IsNullOrWhiteSpace(searchText);
                btnCollapse.Opacity = btnCollapse.IsEnabled ? 1.0 : 0.65;
                btnCollapse.Click += (s, e) =>
                {
                    if (collapsedClientKeys.Contains(currentClientKey))
                        collapsedClientKeys.Remove(currentClientKey);
                    else
                        collapsedClientKeys.Add(currentClientKey);
                    RefreshUI(false);
                };
                clientActions.Children.Add(btnCollapse);

                Button btnAddEnv = WpfControlHelper.CreateSecondaryButton("Agregar Ambiente", "plus");
                btnAddEnv.Margin = new Thickness(0, 0, 8, 0);
                btnAddEnv.Click += (s, e) => OpenEnvironmentDialog(curCli, null);
                clientActions.Children.Add(btnAddEnv);

                Button btnEditCli = WpfControlHelper.CreateIconButton("edit", "Editar cliente");
                btnEditCli.Margin = new Thickness(0, 0, 8, 0);
                btnEditCli.Click += (s, e) => OpenClientDialog(curCli);
                clientActions.Children.Add(btnEditCli);

                Button btnDelCli = WpfControlHelper.CreateIconButton("trash", "Eliminar cliente", true);
                btnDelCli.Click += (s, e) => {
                    if (AppleDialog.Confirm(this, "¿Seguro que deseas eliminar el cliente '" + curCli.Name + "' y todos sus ambientes?", "Confirmar eliminación",
                        "Eliminar", "Cancelar", kind: AppleDialogKind.Warning, isDestructive: true))
                    {
                        if (curCli.Environments != null)
                        {
                            foreach (var env in curCli.Environments) StopEnvironment(env);
                        }
                        clients.Remove(curCli);
                        SaveClients();
                        SyncRegistryWithActiveClients();
                        RefreshUI();
                        ShowToast("Cliente eliminado.");
                    }
                };
                clientActions.Children.Add(btnDelCli);

                Grid.SetColumn(clientActions, 1);
                headerGrid.Children.Add(clientActions);

                cardContent.Children.Add(headerGrid);

                // Lista de Ambientes dentro del Cliente
                StackPanel envsPanel = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };

                if (showEnvironments && visibleEnvironments.Count == 0)
                {
                    Border emptyEnv = new Border
                    {
                        Background = AppleTheme.WindowBackground,
                        CornerRadius = new CornerRadius(AppleTheme.ControlRadius),
                        Padding = new Thickness(14),
                        Margin = new Thickness(0, 4, 0, 0)
                    };
                    emptyEnv.Child = new TextBlock
                    {
                        Text = "Este cliente aún no tiene ambientes configurados. Haz clic en 'Agregar Ambiente' arriba para registrar Producción, Desarrollo, etc.",
                        FontSize = 12,
                        Foreground = AppleTheme.SecondaryText,
                        FontStyle = FontStyles.Italic
                    };
                    envsPanel.Children.Add(emptyEnv);
                }
                else if (showEnvironments)
                {
                    foreach (var env in visibleEnvironments)
                    {
                        int envPort = GetEnvironmentPort(env);

                        PortProcessHelper.PortOwnerInfo po = (envPort > 0) ? activePorts.FirstOrDefault(p => p.Port == envPort) : null;
                        bool isRunning = (po != null);

                        Grid envGrid = new Grid();
                        Border envCard = WpfControlHelper.CreateCard(envGrid, new Thickness(14, 10, 14, 10), AppleTheme.ControlRadius);
                        envCard.Background = AppleTheme.SurfaceSecondary;
                        envCard.Effect = null;
                        envCard.BorderThickness = new Thickness(0);
                        envCard.Margin = new Thickness(0, 0, 0, 8);
                        envGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                        envGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                        envGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                        Border activeRail = new Border
                        {
                            Width = 3,
                            CornerRadius = new CornerRadius(2),
                            Margin = new Thickness(0, 2, 10, 2),
                            Background = isRunning ? AppleTheme.ActiveRailBrush : Brushes.Transparent
                        };
                        envGrid.Children.Add(activeRail);

                        StackPanel envInfo = new StackPanel();

                        // Línea 1: Nombre del ambiente + Badges
                        StackPanel r1 = new StackPanel { Orientation = Orientation.Horizontal };
                        TextBlock envTitle = new TextBlock
                        {
                            Text = env.Name,
                            FontSize = 14,
                            FontWeight = FontWeights.Bold,
                            Foreground = AppleTheme.PrimaryText,
                            Margin = new Thickness(0, 0, 10, 0),
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        r1.Children.Add(WithIcon("server", envTitle, AppleTheme.SecondaryText));

                        Border verBadge = WpfControlHelper.CreateMetadataChip(env.VersionFolder ?? "web-agent");
                        verBadge.Margin = new Thickness(0, 0, 8, 0);
                        verBadge.VerticalAlignment = VerticalAlignment.Center;
                        r1.Children.Add(verBadge);

                        Border portBadge = WpfControlHelper.CreateMetadataChip(
                            "Puerto: " + (envPort > 0 ? envPort.ToString() : "(auto)"), isMonospace: false);
                        portBadge.Margin = new Thickness(0, 0, 8, 0);
                        portBadge.VerticalAlignment = VerticalAlignment.Center;
                        r1.Children.Add(portBadge);

                        envInfo.Children.Add(r1);

                        // Línea 2: Servidor / IP y notas
                        if (!string.IsNullOrWhiteSpace(env.ServerIp) || !string.IsNullOrWhiteSpace(env.Description))
                        {
                            TextBlock r2 = new TextBlock
                            {
                                FontSize = 12,
                                Foreground = AppleTheme.SecondaryText,
                                Margin = new Thickness(0, 3, 0, 0)
                            };

                            if (!string.IsNullOrWhiteSpace(env.ServerIp))
                            {
                                r2.Inlines.Add(new Run("Servidor: "));
                                string browserUrl = UiPresentationHelper.NormalizeBrowserUrl(env.ServerIp);
                                if (!string.IsNullOrEmpty(browserUrl))
                                {
                                    string currentBrowserUrl = browserUrl;
                                    Hyperlink serverLink = new Hyperlink(new Run(env.ServerIp.Trim()))
                                    {
                                        Foreground = AppleTheme.BlueHover,
                                        Cursor = Cursors.Hand,
                                        ToolTip = "Abrir en el navegador predeterminado"
                                    };
                                    serverLink.Click += (s, e) =>
                                    {
                                        try
                                        {
                                            Process.Start(new ProcessStartInfo
                                             {
                                                FileName = currentBrowserUrl,
                                                UseShellExecute = true
                                            });
                                        }
                                        catch (Exception ex)
                                        {
                                            AppleDialog.ShowWarning(this, "No se pudo abrir la dirección en el navegador:\n" + ex.Message, "No se pudo abrir el enlace");
                                        }
                                        e.Handled = true;
                                    };
                                    r2.Inlines.Add(serverLink);
                                }
                                else
                                {
                                    r2.Inlines.Add(new Run(env.ServerIp.Trim()));
                                }
                            }

                            if (!string.IsNullOrWhiteSpace(env.Description))
                            {
                                string separator = !string.IsNullOrWhiteSpace(env.ServerIp) ? "  |  " : "";
                                r2.Inlines.Add(new Run(separator + env.Description));
                            }
                            envInfo.Children.Add(r2);
                        }

                        // Línea 3: Estado Real en Windows
                        StackPanel r3 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
                        Border statusPill = new Border
                        {
                            CornerRadius = new CornerRadius(AppleTheme.BadgeRadius),
                            Padding = new Thickness(8, 2, 8, 2)
                        };
                        TextBlock statusTxt = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold };

                        if (isRunning)
                        {
                            statusPill.Background = AppleTheme.SuccessTintBackground;
                            statusTxt.Foreground = AppleTheme.SuccessStatusText;
                            if (po != null && po.HasEstablishedConnection)
                            {
                                statusTxt.Text = "Conectado al Navegador (PID " + po.Pid + ")";
                            }
                            else
                            {
                                statusTxt.Text = "En ejecución (Port " + envPort + " \u2022 PID " + po.Pid + ")";
                            }
                        }
                        else
                        {
                            statusPill.Background = AppleTheme.SubtleBorder;
                            statusTxt.Foreground = AppleTheme.SecondaryText;
                            statusTxt.Text = "Detenido";
                        }
                        statusPill.Child = statusTxt;
                        r3.Children.Add(statusPill);
                        envInfo.Children.Add(r3);

                        Grid.SetColumn(envInfo, 1);
                        envGrid.Children.Add(envInfo);

                        // Columna de Acciones del Ambiente
                        StackPanel envActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                        EnvironmentItem curEnv = env;
                        Button btnToggle = WpfControlHelper.CreatePrimaryButton(null);
                        btnToggle.Margin = new Thickness(0, 0, 6, 0);
                        SetEnvironmentAction(btnToggle, isRunning);
                        btnToggle.Click += (s, e) =>
                        {
                            if ((string)btnToggle.Tag == "STOP")
                                StopEnvironment(curEnv);
                            else
                                StartEnvironment(curEnv);
                        };
                        envActions.Children.Add(btnToggle);

                        Button btnEditEnv = WpfControlHelper.CreateIconButton("edit", "Editar ambiente");
                        btnEditEnv.Margin = new Thickness(0, 0, 6, 0);
                        btnEditEnv.Click += (s, e) => OpenEnvironmentDialog(curCli, curEnv);
                        envActions.Children.Add(btnEditEnv);

                        Button btnDelEnv = WpfControlHelper.CreateIconButton("trash", "Eliminar ambiente", true);
                        btnDelEnv.Click += (s, e) => {
                            if (AppleDialog.Confirm(this, "¿Seguro que deseas eliminar el ambiente '" + curEnv.Name + "'?", "Confirmar eliminación",
                                "Eliminar", "Cancelar", kind: AppleDialogKind.Warning, isDestructive: true))
                            {
                                StopEnvironment(curEnv);
                                curCli.Environments.Remove(curEnv);
                                SaveClients();
                                SyncRegistryWithActiveClients();
                                RefreshUI();
                                ShowToast("Ambiente eliminado.");
                            }
                        };
                        envActions.Children.Add(btnDelEnv);

                        Grid.SetColumn(envActions, 2);
                        envGrid.Children.Add(envActions);

                        envsPanel.Children.Add(envCard);

                        // Registrar vinculación visual para actualización en vivo
                        envBindings.Add(new EnvVisualBinding
                        {
                            ClientId = cli.Id,
                            EnvId = env.Id,
                            Env = env,
                            StatusPill = statusPill,
                            StatusTxt = statusTxt,
                            ActionBtn = btnToggle,
                            ActiveRail = activeRail,
                            LastRunning = isRunning,
                            EnvPort = envPort
                        });
                    }
                }

                if (showEnvironments) cardContent.Children.Add(envsPanel);
                cardsPanel.Children.Add(clientCard);
            }

            if (txtSearchSummary != null)
            {
                if (string.IsNullOrWhiteSpace(searchText))
                    txtSearchSummary.Text = visibleClientCount + " cliente(s)  •  " + visibleEnvironmentCount + " ambiente(s)";
                else
                    txtSearchSummary.Text = visibleClientCount + " cliente(s)  •  " + visibleEnvironmentCount + " coincidencia(s)";
            }

            if (visibleClientCount == 0)
            {
                Border noResults = new Border
                {
                    Background = AppleTheme.CardBackground,
                    CornerRadius = new CornerRadius(AppleTheme.CardRadius),
                    Padding = new Thickness(30),
                    Margin = new Thickness(0, 10, 0, 0),
                    BorderBrush = AppleTheme.SubtleBorder,
                    BorderThickness = new Thickness(1)
                };
                StackPanel noResultsContent = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                noResultsContent.Children.Add(new TextBlock
                {
                    Text = "No se encontraron clientes ni ambientes.",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = AppleTheme.SecondaryText,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                noResultsContent.Children.Add(new TextBlock
                {
                    Text = "Prueba con otro nombre de cliente, ambiente o dirección IP.",
                    FontSize = 13,
                    Foreground = AppleTheme.SecondaryText,
                    Margin = new Thickness(0, 6, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                noResults.Child = noResultsContent;
                cardsPanel.Children.Add(noResults);
            }
        }

        private void ShowToast(string message)
        {
            txtToast.Text = message;
            txtToast.Foreground = AppleTheme.SuccessStatusText;
        }

        private void OpenClientDialog(ClientItem existingClient)
        {
            ClientDialog.Open(this, existingClient, clients, () =>
            {
                SaveClients();
                SyncRegistryWithActiveClients();
                RefreshUI();
            }, msg => ShowToast(msg));
        }

        private void OpenEnvironmentDialog(ClientItem client, EnvironmentItem existingEnv)
        {
            EnvironmentDialog.Open(this, client, existingEnv, detectedVersions, () =>
            {
                SaveClients();
                SyncRegistryWithActiveClients();
                RefreshUI();
            }, msg => ShowToast(msg));
        }
    }
}

