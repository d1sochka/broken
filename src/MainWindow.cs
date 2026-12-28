using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Broken
{
    public sealed class MainWindow : Window
    {
        // Flat minimalist palette (defaults to OLED Night, updated by ApplyThemePalette)
        private static Color BgColor = (Color)ColorConverter.ConvertFromString("#040507");
        private static Color CardBgColor = (Color)ColorConverter.ConvertFromString("#0C0E12");
        private static Color CardBorderColor = (Color)ColorConverter.ConvertFromString("#1B1F27");
        private static Color TextPrimary = (Color)ColorConverter.ConvertFromString("#F1F4F8");
        private static Color TextSecondary = (Color)ColorConverter.ConvertFromString("#828B99");
        private static Color AccentCyan = (Color)ColorConverter.ConvertFromString("#2DCDFF");
        private static Color SwitchOffBg = (Color)ColorConverter.ConvertFromString("#22262F");
        private static Color ControlBgColor = (Color)ColorConverter.ConvertFromString("#14171E");
        private static Color ControlHoverColor = (Color)ColorConverter.ConvertFromString("#1D222C");
        private static Color NavBgColor = (Color)ColorConverter.ConvertFromString("#07080B");

        private int _currentTab;

        private readonly AppSettings _settings;
        private readonly ServiceManager _services;
        private readonly TrayController _tray;

        private OrbButton _orbButton;
        private TextBlock _mainStatusText;
        private TextBlock _tgStatusText;
        private TextBlock _zapretStatusText;
        private ToggleSwitch _tgSwitch;
        private ToggleSwitch _zapretSwitch;
        private ComboBox _presetBox;

        private Grid _homePage;
        private Grid _speedPage;
        private ScrollViewer _settingsPage;
        private Border _navHomeBtn;
        private Border _navSpeedBtn;
        private Border _navSettingsBtn;
        private Path _navHomeIcon;
        private Path _navSpeedIcon;
        private Path _navSettingsIcon;
        private TextBlock _navHomeText;
        private TextBlock _navSpeedText;
        private TextBlock _navSettingsText;
        private StackPanel _scanResultsStack;
        private TextBlock _scanStatusText;
        private SpeedOrbButton _stratOrbBtn;
        private TextBlock _statCheckedValue;
        private TextBlock _statWorkingValue;
        private TextBlock _statBestValue;
        private Border _bestStratBanner;
        private TextBlock _bestStratTitle;
        private string _bestStratPreset;
        private CancellationTokenSource _scanCts;

        private Grid _netSpeedSubPage;
        private Grid _zapretScanSubPage;
        private Border _subNetBtn;
        private Border _subStratBtn;
        private TextBlock _subNetText;
        private TextBlock _subStratText;
        private TextBlock _netPingValue;
        private TextBlock _netDownValue;
        private TextBlock _netUpValue;
        private TextBlock _netSpeedStatus;
        private SpeedOrbButton _speedOrbBtn;
        private SpeedGraph _speedGraph;
        private CancellationTokenSource _netSpeedCts;
        private TextBlock _versionsText;
        private TextBlock _appUpdateText;
        private Button _appUpdateBtn;
        private ToggleSwitch _autostartSwitch;
        private ToggleSwitch _autoUpdateSwitch;
        private ToggleSwitch _traySwitch;
        private ComboBox _gameFilterBox;
        private ComboBox _ipsetModeBox;
        private ComboBox _ytWsBox;

        private bool _suppressEvents;
        private bool _forceExit;
        private bool _trayHintShown;

        public MainWindow()
        {
            _settings = AppSettings.Load();
            _services = new ServiceManager();
            _services.StateChanged += OnServicesStateChanged;
            _tray = new TrayController();
            _tray.OpenRequested += RestoreFromTray;
            _tray.ToggleRequested += () => Dispatcher.BeginInvoke(new Action(() => OnOrbClicked(this, new RoutedEventArgs())));
            _tray.ExitRequested += () => Dispatcher.BeginInvoke(new Action(ForceExit));

            Title = "Broken";
            Width = 420;
            Height = 640;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = new FontFamily("Segoe UI");

            ApplyThemePalette(_settings.Theme);
            Resources.Add(typeof(ScrollBar), BuildDarkScrollBarStyle());

            BuildUi();
            SwitchTab(0);
            SyncUiFromState();

            Loaded += async (s, e) =>
            {
                Opacity = 0;
                BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
                if (_settings.AutoUpdateOnStart)
                    await CheckStartupUpdatesAsync();
            };

            Closing += (s, e) =>
            {
                bool active = _orbButton.IsActive || _orbButton.IsBusy;
                if (!_forceExit && _settings.MinimizeToTray && active)
                {
                    e.Cancel = true;
                    Hide();
                    if (!_trayHintShown)
                    {
                        _trayHintShown = true;
                        _tray.ShowMinimizedHint();
                    }
                    return;
                }

                _tray.Dispose();
                _services.Dispose();
            };
        }

        private void BuildUi()
        {
            var root = new Border
            {
                Background = new SolidColorBrush(BgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                ClipToBounds = true
            };

            var mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(54) }); // Header
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Content pages
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) }); // Bottom Nav

            // 1. Header
            var header = new Grid
            {
                Background = Brushes.Transparent,
                Margin = new Thickness(18, 0, 12, 0)
            };
            header.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                    DragMove();
            };

            var brandStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            brandStack.Children.Add(new LogoControl(26));
            var wordmark = LogoControl.CreateWordmark(20, TextPrimary);
            wordmark.Margin = new Thickness(9, 0, 0, 2);
            brandStack.Children.Add(wordmark);
            header.Children.Add(brandStack);

            var winControls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            winControls.Children.Add(MakeTitleButton("↻", async (s, e) => await CheckStartupUpdatesAsync(true)));
            winControls.Children.Add(MakeTitleButton("—", (s, e) => WindowState = WindowState.Minimized));
            winControls.Children.Add(MakeTitleButton("✕", (s, e) => Close()));
            header.Children.Add(winControls);

            Grid.SetRow(header, 0);
            mainGrid.Children.Add(header);

            // 2. Pages Container
            var pagesHost = new Grid();
            Grid.SetRow(pagesHost, 1);

            _homePage = BuildHomePage();
            _speedPage = BuildSpeedPage();
            _settingsPage = BuildSettingsPage();

            pagesHost.Children.Add(_homePage);
            pagesHost.Children.Add(_speedPage);
            pagesHost.Children.Add(_settingsPage);
            mainGrid.Children.Add(pagesHost);

            // 3. Bottom Navigation Bar
            var navBar = BuildBottomNavBar();
            Grid.SetRow(navBar, 2);
            mainGrid.Children.Add(navBar);

            root.Child = mainGrid;
            Content = root;
        }

        private Grid BuildHomePage()
        {
            var home = new Grid();
            home.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            home.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var centerPanel = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            };

            _orbButton = new OrbButton
            {
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _orbButton.Click += OnOrbClicked;
            centerPanel.Children.Add(_orbButton);

            _mainStatusText = new TextBlock
            {
                Text = "Отключено",
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 12, 0, 0)
            };
            centerPanel.Children.Add(_mainStatusText);

            Grid.SetRow(centerPanel, 0);
            home.Children.Add(centerPanel);

            var cardsStack = new StackPanel
            {
                Margin = new Thickness(20, 0, 20, 16)
            };

            _tgStatusText = new TextBlock
            {
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _tgSwitch = new ToggleSwitch { IsOn = _settings.EnableTgWsProxy };
            _tgSwitch.Toggled += OnTgSwitchToggled;

            var openTgBtn = MakeActionButton("Подключить", (s, e) =>
            {
                try
                {
                    Process.Start(ServiceManager.GetTelegramProxyUrl(_settings.TgProxySecret));
                }
                catch { }
            });
            openTgBtn.Margin = new Thickness(0, 0, 12, 0);
            openTgBtn.ToolTip = "Открыть настройки прокси в Telegram Desktop";

            cardsStack.Children.Add(BuildServiceCard(
                ServiceIcons.CreateTelegramIcon(34),
                "TG-WS-PROXY",
                _tgStatusText,
                openTgBtn,
                _tgSwitch,
                new Thickness(0, 0, 0, 10)));

            _zapretStatusText = new TextBlock
            {
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            _presetBox = CreatePresetComboBox();
            _presetBox.Width = 98;
            _presetBox.Margin = new Thickness(0, 0, 6, 0);

            var testZapBtn = MakeActionButton("Тест", async (s, e) =>
            {
                _zapretStatusText.Text = "Проверка соединения...";
                string result = await _services.CheckZapretHealthAsync();
                _zapretStatusText.Text = result;
            });
            testZapBtn.Height = 28;
            testZapBtn.Padding = new Thickness(8, 0, 8, 0);
            testZapBtn.Margin = new Thickness(0, 0, 10, 0);
            testZapBtn.ToolTip = "Проверить статус Zapret и доступность Discord";

            var zapControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            zapControls.Children.Add(_presetBox);
            zapControls.Children.Add(testZapBtn);

            _zapretSwitch = new ToggleSwitch { IsOn = _settings.EnableZapret };
            _zapretSwitch.Toggled += OnZapretSwitchToggled;

            cardsStack.Children.Add(BuildServiceCard(
                ServiceIcons.CreateDiscordIcon(34),
                "zapret-discord-youtube",
                _zapretStatusText,
                zapControls,
                _zapretSwitch,
                new Thickness(0)));

            Grid.SetRow(cardsStack, 1);
            home.Children.Add(cardsStack);

            return home;
        }

        private Grid BuildSpeedPage()
        {
            var page = new Grid
            {
                Margin = new Thickness(20, 8, 20, 14),
                Visibility = Visibility.Collapsed
            };
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Sub-tabs
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Sub-pages

            // Sub-navigation segmented bar
            var subNavBorder = new Border
            {
                Background = new SolidColorBrush(CardBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 0, 14)
            };
            var subNavGrid = new Grid();
            subNavGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            subNavGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _subNetBtn = BuildSubTab("Скорость сети", out _subNetText, () => SwitchSpeedSubTab(0));
            Grid.SetColumn(_subNetBtn, 0);
            subNavGrid.Children.Add(_subNetBtn);

            _subStratBtn = BuildSubTab("Стратегии Zapret", out _subStratText, () => SwitchSpeedSubTab(1));
            Grid.SetColumn(_subStratBtn, 1);
            subNavGrid.Children.Add(_subStratBtn);

            subNavBorder.Child = subNavGrid;
            Grid.SetRow(subNavBorder, 0);
            page.Children.Add(subNavBorder);

            var subHost = new Grid();
            Grid.SetRow(subHost, 1);

            _netSpeedSubPage = BuildNetSpeedSubPage();
            _zapretScanSubPage = BuildZapretScanSubPage();
            subHost.Children.Add(_netSpeedSubPage);
            subHost.Children.Add(_zapretScanSubPage);
            page.Children.Add(subHost);

            SwitchSpeedSubTab(0);
            return page;
        }

        private static Border BuildSubTab(string title, out TextBlock textOut, Action onClick)
        {
            var bd = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(0, 7, 0, 7),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };
            textOut = new TextBlock
            {
                Text = title,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = new SolidColorBrush(TextSecondary)
            };
            bd.Child = textOut;
            bd.MouseLeftButtonUp += (s, e) => onClick();
            return bd;
        }

        private void SwitchSpeedSubTab(int index)
        {
            bool changed = (index == 0 && _netSpeedSubPage.Visibility != Visibility.Visible) ||
                           (index == 1 && _zapretScanSubPage.Visibility != Visibility.Visible);

            _netSpeedSubPage.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
            _zapretScanSubPage.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;

            _subNetBtn.Background = index == 0 ? FrozenBrush(ControlBgColor) : Brushes.Transparent;
            _subNetText.Foreground = FrozenBrush(index == 0 ? AccentCyan : TextSecondary);

            _subStratBtn.Background = index == 1 ? FrozenBrush(ControlBgColor) : Brushes.Transparent;
            _subStratText.Foreground = FrozenBrush(index == 1 ? AccentCyan : TextSecondary);

            if (changed && IsLoaded)
                AnimatePageTransition(index == 0 ? (UIElement)_netSpeedSubPage : _zapretScanSubPage);
        }

        private Grid BuildNetSpeedSubPage()
        {
            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Orb + status
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3 metrics
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Live graph

            // 1. Dotted Sphere Start Button + Status
            var orbStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            };
            _speedOrbBtn = new SpeedOrbButton
            {
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _speedOrbBtn.Click += async (s, e) => await ToggleNetSpeedTestAsync();
            orbStack.Children.Add(_speedOrbBtn);

            _netSpeedStatus = new TextBlock
            {
                Text = "Нажмите на сферу для замера",
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };
            orbStack.Children.Add(_netSpeedStatus);
            Grid.SetRow(orbStack, 0);
            page.Children.Add(orbStack);

            // 2. Compact 3-column metrics: Загрузка / Отдача / Пинг
            var metricsGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            metricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            metricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            metricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            metricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            metricsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dlCard = BuildMetricCard("ЗАГРУЗКА", "Мбит/с", out _netDownValue);
            Grid.SetColumn(dlCard, 0);
            metricsGrid.Children.Add(dlCard);

            var ulCard = BuildMetricCard("ОТДАЧА", "Мбит/с", out _netUpValue);
            Grid.SetColumn(ulCard, 2);
            metricsGrid.Children.Add(ulCard);

            var pingCard = BuildMetricCard("ПИНГ", "мс", out _netPingValue);
            Grid.SetColumn(pingCard, 4);
            metricsGrid.Children.Add(pingCard);

            Grid.SetRow(metricsGrid, 1);
            page.Children.Add(metricsGrid);

            // 3. Real-time Speed Graph Card
            var graphCard = new Border
            {
                Background = new SolidColorBrush(CardBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 12, 8)
            };
            var graphStack = new Grid();
            graphStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            graphStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var legend = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            legend.Children.Add(new TextBlock { Text = "● Загрузка", Foreground = new SolidColorBrush(AccentCyan), FontSize = 10.5, Margin = new Thickness(0, 0, 12, 0) });
            legend.Children.Add(new TextBlock { Text = "● Отдача", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2DFF54")), FontSize = 10.5 });
            Grid.SetRow(legend, 0);
            graphStack.Children.Add(legend);

            _speedGraph = new SpeedGraph
            {
                DownloadColor = AccentCyan,
                GridColor = CardBorderColor,
                LabelColor = TextSecondary
            };
            Grid.SetRow(_speedGraph, 1);
            graphStack.Children.Add(_speedGraph);

            graphCard.Child = graphStack;
            Grid.SetRow(graphCard, 2);
            page.Children.Add(graphCard);

            return page;
        }

        private static Border BuildMetricCard(string label, string unit, out TextBlock valueOut)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(CardBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 10, 10, 10)
            };

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            });

            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            valueOut = new TextBlock
            {
                Text = "—",
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 19,
                FontWeight = FontWeights.SemiBold
            };
            row.Children.Add(valueOut);
            row.Children.Add(new TextBlock
            {
                Text = unit,
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 10.5,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(4, 0, 0, 3)
            });
            stack.Children.Add(row);

            card.Child = stack;
            return card;
        }

        private async Task ToggleNetSpeedTestAsync()
        {
            if (_netSpeedCts != null)
            {
                _netSpeedCts.Cancel();
                _netSpeedStatus.Text = "Остановка...";
                return;
            }

            _netSpeedCts = new CancellationTokenSource();
            _speedOrbBtn.IsRunning = true;
            _speedGraph.Reset();
            _netPingValue.Text = "—";
            _netDownValue.Text = "—";
            _netUpValue.Text = "—";

            try
            {
                await SpeedTester.RunAsync(p =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _netSpeedStatus.Text = p.Phase;
                        if (p.PingMs >= 0) _netPingValue.Text = p.PingMs.ToString();
                        if (p.DownloadMbps > 0) _netDownValue.Text = p.DownloadMbps.ToString("0.0");
                        if (p.UploadMbps > 0) _netUpValue.Text = p.UploadMbps.ToString("0.0");
                        if (p.IsDownloadSample) _speedGraph.AddDownloadSample(p.SampleMbps);
                        if (p.IsUploadSample) _speedGraph.AddUploadSample(p.SampleMbps);
                    }));
                }, _netSpeedCts.Token);
            }
            catch (OperationCanceledException)
            {
                _netSpeedStatus.Text = "Тест остановлен";
            }
            catch (Exception ex)
            {
                _netSpeedStatus.Text = "Ошибка: " + (ex.Message.Length > 45 ? ex.Message.Substring(0, 45) + "..." : ex.Message);
            }
            finally
            {
                _netSpeedCts.Dispose();
                _netSpeedCts = null;
                _speedOrbBtn.IsRunning = false;
            }
        }

        private Grid BuildZapretScanSubPage()
        {
            var page = new Grid();
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Orb + status
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3 stats
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Best strategy banner
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Results list

            // 1. Same SpeedOrbButton as Internet Speed Test
            var orbStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _stratOrbBtn = new SpeedOrbButton
            {
                Width = 120,
                Height = 120,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _stratOrbBtn.Click += async (s, e) => await ToggleScanAllAsync();
            orbStack.Children.Add(_stratOrbBtn);

            _scanStatusText = new TextBlock
            {
                Text = "Нажмите на сферу для сканирования",
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            };
            orbStack.Children.Add(_scanStatusText);
            Grid.SetRow(orbStack, 0);
            page.Children.Add(orbStack);

            // 2. Strategy Scan Stats (Проверено / Рабочих / Лучшая)
            var statsGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var c1 = BuildMetricCard("ПРОВЕРЕНО", "", out _statCheckedValue);
            Grid.SetColumn(c1, 0);
            statsGrid.Children.Add(c1);

            var c2 = BuildMetricCard("РАБОЧИХ", "", out _statWorkingValue);
            Grid.SetColumn(c2, 2);
            statsGrid.Children.Add(c2);

            var c3 = BuildMetricCard("ЛУЧШАЯ", "мс", out _statBestValue);
            Grid.SetColumn(c3, 4);
            statsGrid.Children.Add(c3);

            Grid.SetRow(statsGrid, 1);
            page.Children.Add(statsGrid);

            // 3. Highlighted Best Strategy Banner at the top
            _bestStratBanner = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(32, AccentCyan.R, AccentCyan.G, AccentCyan.B)),
                BorderBrush = new SolidColorBrush(AccentCyan),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 8),
                Visibility = Visibility.Collapsed
            };
            var bannerGrid = new Grid();
            bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bannerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var bLeft = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            bLeft.Children.Add(new TextBlock
            {
                Text = "САМАЯ БЫСТРАЯ СТРАТЕГИЯ",
                Foreground = new SolidColorBrush(AccentCyan),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            });
            _bestStratTitle = new TextBlock
            {
                Text = "",
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 2, 0, 0)
            };
            bLeft.Children.Add(_bestStratTitle);
            Grid.SetColumn(bLeft, 0);
            bannerGrid.Children.Add(bLeft);

            var applyBestBtn = MakeActionButton("Применить", async (s, e) =>
            {
                if (!string.IsNullOrEmpty(_bestStratPreset))
                {
                    _settings.ZapretPreset = _bestStratPreset;
                    _settings.Save();
                    RefreshPresetItems(_presetBox);
                    SwitchTab(0);
                    _services.StopZapret();
                    await _services.StartZapretAsync(_bestStratPreset);
                }
            });
            Grid.SetColumn(applyBestBtn, 1);
            bannerGrid.Children.Add(applyBestBtn);
            _bestStratBanner.Child = bannerGrid;

            Grid.SetRow(_bestStratBanner, 2);
            page.Children.Add(_bestStratBanner);

            // 4. Scrollable results list
            var sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 6, 0)
            };
            _scanResultsStack = new StackPanel();
            sv.Content = _scanResultsStack;
            Grid.SetRow(sv, 3);
            page.Children.Add(sv);

            PopulateInitialScanList();
            return page;
        }

        private void PopulateInitialScanList()
        {
            _scanResultsStack.Children.Clear();
            var presets = _services.GetZapretPresets();
            if (_statCheckedValue != null) _statCheckedValue.Text = "0/" + presets.Count;
            if (_statWorkingValue != null) _statWorkingValue.Text = "0";
            if (_statBestValue != null) _statBestValue.Text = "—";
            if (_bestStratBanner != null) _bestStratBanner.Visibility = Visibility.Collapsed;

            foreach (var preset in presets)
            {
                bool isCurrent = preset.Equals(_settings.ZapretPreset, StringComparison.OrdinalIgnoreCase);
                _scanResultsStack.Children.Add(BuildScanRow(
                    preset,
                    isCurrent ? "Выбрана сейчас" : "Не проверено",
                    isCurrent ? AccentCyan : TextSecondary,
                    true,
                    false));
            }
        }

        private async Task ToggleScanAllAsync()
        {
            if (_scanCts != null)
            {
                _scanCts.Cancel();
                _scanStatusText.Text = "Остановка...";
                return;
            }

            _scanCts = new CancellationTokenSource();
            _stratOrbBtn.IsRunning = true;
            _scanResultsStack.Children.Clear();
            _bestStratBanner.Visibility = Visibility.Collapsed;
            _bestStratPreset = null;

            int checkedCount = 0;
            int workingCount = 0;
            int totalCount = _services.GetZapretPresets().Count;
            long bestMs = long.MaxValue;

            _statCheckedValue.Text = "0/" + totalCount;
            _statWorkingValue.Text = "0";
            _statBestValue.Text = "—";

            try
            {
                await _services.ScanAllZapretPresetsAsync(
                    (idx, total, name) =>
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _scanStatusText.Text = string.Format("Тест {0}/{1}: {2}", idx, total, System.IO.Path.GetFileNameWithoutExtension(name));
                        }));
                    },
                    res =>
                    {
                        checkedCount++;
                        if (res.Success) workingCount++;

                        bool isNewBest = res.Success && res.LatencyMs < bestMs;
                        if (isNewBest)
                        {
                            bestMs = res.LatencyMs;
                            _bestStratPreset = res.PresetName;
                        }

                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _statCheckedValue.Text = checkedCount + "/" + totalCount;
                            _statWorkingValue.Text = workingCount.ToString();

                            if (isNewBest)
                            {
                                _statBestValue.Text = bestMs.ToString();
                                _bestStratTitle.Text = System.IO.Path.GetFileNameWithoutExtension(_bestStratPreset) + " · " + bestMs + " мс";
                                if (_bestStratBanner.Visibility != Visibility.Visible)
                                {
                                    _bestStratBanner.Visibility = Visibility.Visible;
                                    AnimateAppear(_bestStratBanner);
                                }
                            }

                            string info = res.Success ? (res.LatencyMs + " мс · Работает") : "Не отвечает";
                            Color col = res.Success
                                ? (Color)ColorConverter.ConvertFromString("#2DFF54")
                                : (Color)ColorConverter.ConvertFromString("#6E7684");

                            var row = BuildScanRow(res.PresetName, info, col, res.Success, true);
                            _scanResultsStack.Children.Add(row);
                            AnimateAppear(row);
                        }));
                    },
                    _scanCts.Token);
            }
            catch (OperationCanceledException) { }
            finally
            {
                _scanCts.Dispose();
                _scanCts = null;
                _stratOrbBtn.IsRunning = false;

                if (!string.IsNullOrEmpty(_bestStratPreset))
                    _scanStatusText.Text = "Сканирование завершено · Лучшая: " + System.IO.Path.GetFileNameWithoutExtension(_bestStratPreset);
                else
                    _scanStatusText.Text = "Сканирование завершено";
            }
        }

        private static void AnimateAppear(UIElement element)
        {
            var trans = new TranslateTransform(0, 10);
            element.RenderTransform = trans;
            element.Opacity = 0;

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var slide = new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(240))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            element.BeginAnimation(UIElement.OpacityProperty, fade);
            trans.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        private Border BuildScanRow(string presetName, string statusInfo, Color statusColor, bool canApply, bool animate)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(CardBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 7)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new TextBlock
            {
                Text = System.IO.Path.GetFileNameWithoutExtension(presetName),
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            });
            left.Children.Add(new TextBlock
            {
                Text = statusInfo,
                Foreground = new SolidColorBrush(statusColor),
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            var applyBtn = MakeActionButton("Выбрать", async (s, e) =>
            {
                _settings.ZapretPreset = presetName;
                _settings.Save();
                RefreshPresetItems(_presetBox);
                SwitchTab(0);
                _services.StopZapret();
                await _services.StartZapretAsync(presetName);
            });
            applyBtn.IsEnabled = canApply;
            applyBtn.Opacity = canApply ? 1.0 : 0.45;
            Grid.SetColumn(applyBtn, 1);
            grid.Children.Add(applyBtn);

            card.Child = grid;
            return card;
        }

        private ScrollViewer BuildSettingsPage()
        {
            var sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Visibility = Visibility.Collapsed
            };

            var stack = new StackPanel
            {
                Margin = new Thickness(20, 10, 20, 16)
            };

            stack.Children.Add(new TextBlock
            {
                Text = "Настройки",
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(2, 0, 0, 12)
            });

            // Section 1: Оформление
            stack.Children.Add(MakeSectionHeader("ОФОРМЛЕНИЕ"));
            var themeBox = CreateThemeComboBox();
            stack.Children.Add(BuildSettingRow(
                "Тема приложения",
                "Цветовая схема интерфейса",
                themeBox,
                new Thickness(0, 0, 0, 14)));

            // Section 2: Общие
            stack.Children.Add(MakeSectionHeader("ОБЩИЕ"));
            _autostartSwitch = new ToggleSwitch { IsOn = Autostart.IsEnabled() };
            _autostartSwitch.Toggled += (s, e) =>
            {
                bool ok = Autostart.SetEnabled(_autostartSwitch.IsOn);
                if (!ok)
                    _autostartSwitch.IsOn = Autostart.IsEnabled();
            };
            stack.Children.Add(BuildSettingRow(
                "Автозапуск с Windows",
                "Запускать приложение при входе в систему",
                _autostartSwitch,
                new Thickness(0, 0, 0, 8)));

            _traySwitch = new ToggleSwitch { IsOn = _settings.MinimizeToTray };
            _traySwitch.Toggled += (s, e) =>
            {
                _settings.MinimizeToTray = _traySwitch.IsOn;
                _settings.Save();
            };
            stack.Children.Add(BuildSettingRow(
                "Сворачивать в трей",
                "При закрытии окна, если защита активна",
                _traySwitch,
                new Thickness(0, 0, 0, 14)));

            // Section 3: Обновления
            stack.Children.Add(MakeSectionHeader("ОБНОВЛЕНИЯ"));
            _autoUpdateSwitch = new ToggleSwitch { IsOn = _settings.AutoUpdateOnStart };
            _autoUpdateSwitch.Toggled += (s, e) =>
            {
                _settings.AutoUpdateOnStart = _autoUpdateSwitch.IsOn;
                _settings.Save();
            };
            stack.Children.Add(BuildSettingRow(
                "Обновление при запуске",
                "Проверять новые версии Zapret и TG-WS-PROXY",
                _autoUpdateSwitch,
                new Thickness(0, 0, 0, 8)));

            _versionsText = new TextBlock
            {
                Text = "Загрузка версий...",
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0)
            };

            var updateBtn = MakeActionButton("Обновить", async (s, e) => await CheckStartupUpdatesAsync(true));
            stack.Children.Add(BuildSettingRow(
                "Репозитории модулей",
                _versionsText,
                updateBtn,
                new Thickness(0, 0, 0, 8)));

            _appUpdateText = new TextBlock
            {
                Text = "Версия v" + SelfUpdater.CurrentVersion,
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0)
            };
            _appUpdateBtn = MakeActionButton("Проверить", async (s, e) => await CheckAppSelfUpdateAsync(true));
            stack.Children.Add(BuildSettingRow(
                "Приложение Broken",
                _appUpdateText,
                _appUpdateBtn,
                new Thickness(0, 0, 0, 14)));

            // Section 4: Zapret (matching service.bat)
            stack.Children.Add(MakeSectionHeader("ZAPRET"));

            _gameFilterBox = CreateOptionComboBox(
                new[] { "disabled", "all", "tcp", "udp" },
                _services.GetGameFilterMode(),
                async val =>
                {
                    _services.SetGameFilterMode(val);
                    await RestartZapretIfRunningAsync();
                });
            stack.Children.Add(BuildSettingRow(
                "Game Filter",
                "Фильтр игровых портов (1024-65535)",
                _gameFilterBox,
                new Thickness(0, 0, 0, 8)));

            _ipsetModeBox = CreateOptionComboBox(
                new[] { "none", "loaded", "any" },
                _services.GetIpsetMode(),
                async val =>
                {
                    _services.SetIpsetMode(val);
                    await RestartZapretIfRunningAsync();
                });
            stack.Children.Add(BuildSettingRow(
                "IPSet Filter",
                "Режим списка IP-адресов (ipset-all.txt)",
                _ipsetModeBox,
                new Thickness(0, 0, 0, 8)));

            _ytWsBox = CreateOptionComboBox(
                new[] { "disabled", "ws-disorder", "ws-disorder2", "ws-fake" },
                _services.GetYoutubeWsMode(),
                async val =>
                {
                    _services.SetYoutubeWsMode(val);
                    await RestartZapretIfRunningAsync();
                });
            stack.Children.Add(BuildSettingRow(
                "YouTube WS",
                "Режим обхода googlevideo.com",
                _ytWsBox,
                new Thickness(0, 0, 0, 8)));

            var fakesBtn = MakeActionButton("service.bat", (s, e) => _services.OpenServiceBat());
            stack.Children.Add(BuildSettingRow(
                "Replace Active Fakes",
                "Заменить активные .bin фейки через меню Zapret",
                fakesBtn,
                new Thickness(0, 0, 0, 8)));

            var updIpsetBtn = MakeActionButton("Обновить", async (s, e) =>
            {
                var btn = (Button)s;
                btn.Content = "...";
                bool ok = await _services.UpdateIpsetListAsync();
                btn.Content = ok ? "Готово" : "Ошибка";
                if (ok) await RestartZapretIfRunningAsync();
            });
            stack.Children.Add(BuildSettingRow(
                "Update IPSet List",
                "Скачать свежий ipset-all.txt из репозитория",
                updIpsetBtn,
                new Thickness(0, 0, 0, 8)));

            var updHostsBtn = MakeActionButton("Обновить", async (s, e) =>
            {
                var btn = (Button)s;
                btn.Content = "...";
                string res = await _services.UpdateHostsFileAsync();
                btn.Content = res;
            });
            stack.Children.Add(BuildSettingRow(
                "Update Hosts File",
                "Обновить записи Discord / сервисов в hosts",
                updHostsBtn,
                new Thickness(0, 0, 0, 8)));

            var autoFindBtn = MakeActionButton("Подобрать", async (s, e) =>
            {
                SwitchTab(0);
                string found = await _services.AutoSelectZapretPresetAsync();
                if (!string.IsNullOrEmpty(found))
                {
                    _settings.ZapretPreset = found;
                    _settings.Save();
                    RefreshPresetItems(_presetBox);
                }
            });
            stack.Children.Add(BuildSettingRow(
                "Автоподбор стратегии Zapret",
                "Найти рабочий пресет для Discord и YouTube",
                autoFindBtn,
                new Thickness(0, 0, 0, 8)));

            var folderBtn = MakeActionButton("Открыть", (s, e) =>
            {
                string dir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin");
                System.IO.Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            });
            stack.Children.Add(BuildSettingRow(
                "Папка с модулями",
                "Файлы zapret-discord-youtube и tg-ws-proxy",
                folderBtn,
                new Thickness(0, 0, 0, 14)));

            // Section 5: О проекте
            stack.Children.Add(MakeSectionHeader("О ПРОЕКТЕ"));

            var githubBtn = MakeActionButton("Открыть", (s, e) =>
            {
                try { Process.Start("https://github.com/d1sochka"); } catch { }
            });
            stack.Children.Add(BuildSettingRow(
                "GitHub автора",
                "github.com/d1sochka",
                githubBtn,
                new Thickness(0, 0, 0, 8)));

            var donateBtn = MakeActionButton("На кофе", (s, e) =>
            {
                try { Process.Start("https://www.donationalerts.com/r/d1s0chka"); } catch { }
            });
            stack.Children.Add(BuildSettingRow(
                "Поддержать проект",
                "DonationAlerts · d1s0chka",
                donateBtn,
                new Thickness(0)));

            sv.Content = stack;
            return sv;
        }

        private async Task RestartZapretIfRunningAsync()
        {
            if (_services.ZapretState == ServiceState.Running)
            {
                _services.StopZapret();
                await _services.StartZapretAsync(_settings.ZapretPreset);
            }
        }

        private ComboBox CreateOptionComboBox(string[] options, string current, Action<string> onChanged)
        {
            var cb = new ComboBox
            {
                Width = 122,
                Height = 28,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
                Foreground = new SolidColorBrush(TextPrimary),
                Background = new SolidColorBrush(ControlBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                Style = BuildDarkComboBoxStyle()
            };
            cb.ItemsSource = options;
            cb.SelectedItem = current;
            cb.SelectionChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                var val = cb.SelectedItem as string;
                if (!string.IsNullOrEmpty(val))
                    onChanged(val);
            };
            return cb;
        }

        private static TextBlock MakeSectionHeader(string title)
        {
            return new TextBlock
            {
                Text = title,
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(4, 2, 0, 8)
            };
        }

        private ComboBox CreateThemeComboBox()
        {
            var cb = new ComboBox
            {
                Width = 122,
                Height = 28,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
                Foreground = new SolidColorBrush(TextPrimary),
                Background = new SolidColorBrush(ControlBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                Style = BuildDarkComboBoxStyle()
            };

            var items = new[] { "Тёмная", "Графит", "Ночь OLED", "Светлая" };
            cb.ItemsSource = items;
            cb.SelectedItem = ThemeIdToDisplay(_settings.Theme);

            cb.SelectionChanged += (s, e) =>
            {
                var sel = cb.SelectedItem as string;
                if (string.IsNullOrEmpty(sel))
                    return;
                string newTheme = DisplayToThemeId(sel);
                if (newTheme != _settings.Theme)
                {
                    _settings.Theme = newTheme;
                    _settings.Save();
                    ApplyThemeAndRebuild(newTheme);
                }
            };
            return cb;
        }

        private void ApplyThemeAndRebuild(string themeId)
        {
            ApplyThemePalette(themeId);
            Resources[typeof(ScrollBar)] = BuildDarkScrollBarStyle();
            BuildUi();
            SwitchTab(_currentTab);
            SyncUiFromState();
        }

        private static void ApplyThemePalette(string themeId)
        {
            if (themeId == "graphite")
            {
                BgColor = (Color)ColorConverter.ConvertFromString("#16181D");
                CardBgColor = (Color)ColorConverter.ConvertFromString("#1F2229");
                CardBorderColor = (Color)ColorConverter.ConvertFromString("#2E333D");
                TextPrimary = (Color)ColorConverter.ConvertFromString("#F1F4F8");
                TextSecondary = (Color)ColorConverter.ConvertFromString("#9AA2B1");
                AccentCyan = (Color)ColorConverter.ConvertFromString("#2DCDFF");
                SwitchOffBg = (Color)ColorConverter.ConvertFromString("#353B47");
                ControlBgColor = (Color)ColorConverter.ConvertFromString("#252932");
                ControlHoverColor = (Color)ColorConverter.ConvertFromString("#2E333E");
                NavBgColor = (Color)ColorConverter.ConvertFromString("#13151A");
            }
            else if (themeId == "oled")
            {
                BgColor = (Color)ColorConverter.ConvertFromString("#040507");
                CardBgColor = (Color)ColorConverter.ConvertFromString("#0C0E12");
                CardBorderColor = (Color)ColorConverter.ConvertFromString("#1B1F27");
                TextPrimary = (Color)ColorConverter.ConvertFromString("#F1F4F8");
                TextSecondary = (Color)ColorConverter.ConvertFromString("#828B99");
                AccentCyan = (Color)ColorConverter.ConvertFromString("#2DCDFF");
                SwitchOffBg = (Color)ColorConverter.ConvertFromString("#22262F");
                ControlBgColor = (Color)ColorConverter.ConvertFromString("#14171E");
                ControlHoverColor = (Color)ColorConverter.ConvertFromString("#1D222C");
                NavBgColor = (Color)ColorConverter.ConvertFromString("#07080B");
            }
            else if (themeId == "light")
            {
                BgColor = (Color)ColorConverter.ConvertFromString("#F3F5F8");
                CardBgColor = (Color)ColorConverter.ConvertFromString("#FFFFFF");
                CardBorderColor = (Color)ColorConverter.ConvertFromString("#DCE1E8");
                TextPrimary = (Color)ColorConverter.ConvertFromString("#161A20");
                TextSecondary = (Color)ColorConverter.ConvertFromString("#5E6775");
                AccentCyan = (Color)ColorConverter.ConvertFromString("#0090C5");
                SwitchOffBg = (Color)ColorConverter.ConvertFromString("#CBD2DC");
                ControlBgColor = (Color)ColorConverter.ConvertFromString("#EEF1F5");
                ControlHoverColor = (Color)ColorConverter.ConvertFromString("#E2E7EE");
                NavBgColor = (Color)ColorConverter.ConvertFromString("#FFFFFF");
            }
            else
            {
                BgColor = (Color)ColorConverter.ConvertFromString("#0D0F12");
                CardBgColor = (Color)ColorConverter.ConvertFromString("#14171C");
                CardBorderColor = (Color)ColorConverter.ConvertFromString("#222730");
                TextPrimary = (Color)ColorConverter.ConvertFromString("#F1F4F8");
                TextSecondary = (Color)ColorConverter.ConvertFromString("#8B94A3");
                AccentCyan = (Color)ColorConverter.ConvertFromString("#2DCDFF");
                SwitchOffBg = (Color)ColorConverter.ConvertFromString("#2B303A");
                ControlBgColor = (Color)ColorConverter.ConvertFromString("#1B1F26");
                ControlHoverColor = (Color)ColorConverter.ConvertFromString("#232933");
                NavBgColor = (Color)ColorConverter.ConvertFromString("#101318");
            }
        }

        private static string ThemeIdToDisplay(string id)
        {
            if (id == "graphite") return "Графит";
            if (id == "dark") return "Тёмная";
            if (id == "light") return "Светлая";
            return "Ночь OLED";
        }

        private static string DisplayToThemeId(string name)
        {
            if (name == "Графит") return "graphite";
            if (name == "Ночь OLED") return "oled";
            if (name == "Светлая") return "light";
            return "dark";
        }

        private Border BuildSettingRow(string title, string subtitle, UIElement rightControl, Thickness margin)
        {
            var subBlock = new TextBlock
            {
                Text = subtitle,
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            return BuildSettingRow(title, subBlock, rightControl, margin);
        }

        private Border BuildSettingRow(string title, TextBlock subtitleBlock, UIElement rightControl, Thickness margin)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(CardBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(15, 13, 15, 13),
                Margin = margin
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            left.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold
            });
            left.Children.Add(subtitleBlock);
            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            var right = new ContentPresenter
            {
                Content = rightControl,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            card.Child = grid;
            return card;
        }

        private static Button MakeActionButton(string text, RoutedEventHandler onClick)
        {
            var btn = new Button
            {
                Content = text,
                Height = 28,
                Padding = new Thickness(12, 0, 12, 0),
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Cursor = Cursors.Hand
            };

            var template = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "actBd";
            bd.SetValue(Border.BackgroundProperty, new SolidColorBrush(ControlBgColor));
            bd.SetValue(Border.BorderBrushProperty, new SolidColorBrush(CardBorderColor));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            template.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(ControlHoverColor), "actBd"));
            template.Triggers.Add(hover);

            btn.Template = template;
            btn.Click += onClick;
            return btn;
        }

        private Border BuildBottomNavBar()
        {
            var bar = new Border
            {
                Background = new SolidColorBrush(NavBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 16, 16)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _navHomeBtn = BuildNavItem(
                "Главная",
                "M10 20v-6h4v6h5v-8h3L12 3 2 12h3v8z",
                out _navHomeIcon,
                out _navHomeText,
                () => SwitchTab(0));
            Grid.SetColumn(_navHomeBtn, 0);
            grid.Children.Add(_navHomeBtn);

            _navSpeedBtn = BuildNavItem(
                "Скорость",
                "M13 2.05v2.02c3.95.49 7 3.85 7 7.93 0 3.21-1.92 6-4.72 7.28L13 17v5l5-5-1.22-1.22C18.92 14.32 20 11.79 20 9c0-5.18-3.95-9.45-9-9.95zM11 2.05C5.94 2.55 2 6.81 2 12c0 2.79 1.08 5.32 2.84 7.2L6.26 17.8C4.86 16.29 4 14.25 4 12c0-4.08 3.05-7.44 7-7.93V2.05zM12 7c-2.76 0-5 2.24-5 5 0 1.64.79 3.09 2 4l1.42-1.42C9.56 13.99 9 13.06 9 12c0-1.66 1.34-3 3-3s3 1.34 3 3h2c0-2.76-2.24-5-5-5z",
                out _navSpeedIcon,
                out _navSpeedText,
                () => SwitchTab(1));
            Grid.SetColumn(_navSpeedBtn, 1);
            grid.Children.Add(_navSpeedBtn);

            _navSettingsBtn = BuildNavItem(
                "Настройки",
                "M19.14 12.94c.04-.31.06-.63.06-.94 0-.31-.02-.63-.06-.94l2.03-1.58a.49.49 0 0 0 .12-.61l-1.92-3.32a.49.49 0 0 0-.59-.22l-2.39.96c-.5-.38-1.03-.7-1.62-.94l-.36-2.54a.484.484 0 0 0-.48-.41h-3.84c-.24 0-.43.17-.47.41l-.36 2.54c-.59.24-1.13.57-1.62.94l-2.39-.96c-.22-.08-.47 0-.59.22L2.74 8.87c-.12.21-.08.47.12.61l2.03 1.58c-.05.31-.07.64-.07.94s.02.63.07.94l-2.03 1.58a.49.49 0 0 0-.12.61l1.92 3.32c.12.22.37.29.59.22l2.39-.96c.5.38 1.03.7 1.62.94l.36 2.54c.05.24.24.41.48.41h3.84c.24 0 .44-.17.47-.41l.36-2.54c.59-.24 1.13-.56 1.62-.94l2.39.96c.22.08.47 0 .59-.22l1.92-3.32c.12-.22.07-.47-.12-.61l-2.01-1.58zM12 15.6c-1.98 0-3.6-1.62-3.6-3.6s1.62-3.6 3.6-3.6 3.6 1.62 3.6 3.6-1.62 3.6-3.6 3.6z",
                out _navSettingsIcon,
                out _navSettingsText,
                () => SwitchTab(2));
            Grid.SetColumn(_navSettingsBtn, 2);
            grid.Children.Add(_navSettingsBtn);

            bar.Child = grid;
            return bar;
        }

        private static Border BuildNavItem(string label, string svgPath, out Path iconOut, out TextBlock textOut, Action onClick)
        {
            var container = new Border
            {
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };

            var stack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var canvas = new Canvas { Width = 24, Height = 24 };
            iconOut = new Path
            {
                Data = Geometry.Parse(svgPath),
                Fill = new SolidColorBrush(TextSecondary)
            };
            canvas.Children.Add(iconOut);

            stack.Children.Add(new Viewbox
            {
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                Child = canvas
            });

            textOut = new TextBlock
            {
                Text = label,
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(TextSecondary),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 3, 0, 0)
            };
            stack.Children.Add(textOut);

            container.Child = stack;
            container.MouseLeftButtonUp += (s, e) => onClick();
            return container;
        }

        private static SolidColorBrush FrozenBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static void AnimatePageTransition(UIElement page)
        {
            var trans = new TranslateTransform(0, 8);
            page.RenderTransform = trans;
            page.Opacity = 0;

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var slide = new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            page.BeginAnimation(UIElement.OpacityProperty, fade);
            trans.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        private void SwitchTab(int tabIndex)
        {
            bool changed = _currentTab != tabIndex;
            _currentTab = tabIndex;
            _homePage.Visibility = tabIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            _speedPage.Visibility = tabIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            _settingsPage.Visibility = tabIndex == 2 ? Visibility.Visible : Visibility.Collapsed;

            var activeBrush = FrozenBrush(AccentCyan);
            var inactiveBrush = FrozenBrush(TextSecondary);

            _navHomeIcon.Fill = tabIndex == 0 ? activeBrush : inactiveBrush;
            _navHomeText.Foreground = tabIndex == 0 ? activeBrush : inactiveBrush;

            _navSpeedIcon.Fill = tabIndex == 1 ? activeBrush : inactiveBrush;
            _navSpeedText.Foreground = tabIndex == 1 ? activeBrush : inactiveBrush;

            _navSettingsIcon.Fill = tabIndex == 2 ? activeBrush : inactiveBrush;
            _navSettingsText.Foreground = tabIndex == 2 ? activeBrush : inactiveBrush;

            if (changed && IsLoaded)
            {
                UIElement target = tabIndex == 0 ? (UIElement)_homePage : (tabIndex == 1 ? (UIElement)_speedPage : _settingsPage);
                AnimatePageTransition(target);
            }

            if (tabIndex == 1 && _scanCts == null && _scanResultsStack.Children.Count <= 1)
            {
                PopulateInitialScanList();
            }

            if (tabIndex == 2 && _autostartSwitch != null)
            {
                _suppressEvents = true;
                try
                {
                    if (_gameFilterBox != null) _gameFilterBox.SelectedItem = _services.GetGameFilterMode();
                    if (_ipsetModeBox != null) _ipsetModeBox.SelectedItem = _services.GetIpsetMode();
                    if (_ytWsBox != null) _ytWsBox.SelectedItem = _services.GetYoutubeWsMode();
                }
                finally
                {
                    _suppressEvents = false;
                }

                // Query schtasks off the UI thread so tab switch stays instant
                Task.Run(() => Autostart.IsEnabled()).ContinueWith(t =>
                {
                    if (!t.IsFaulted && _autostartSwitch != null)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _suppressEvents = true;
                            _autostartSwitch.IsOn = t.Result;
                            _suppressEvents = false;
                        }));
                    }
                });
            }
        }

        private Border BuildServiceCard(UIElement icon, string title, TextBlock statusText, UIElement extraRight, ToggleSwitch toggle, Thickness margin)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(CardBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 13, 14, 13),
                Margin = margin
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (icon != null)
            {
                Grid.SetColumn(icon, 0);
                grid.Children.Add(icon);
            }

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            left.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold
            });
            left.Children.Add(statusText);
            Grid.SetColumn(left, 1);
            grid.Children.Add(left);

            var right = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (extraRight != null)
            {
                right.Children.Add(extraRight);
            }
            right.Children.Add(toggle);
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);

            card.Child = grid;
            return card;
        }

        private ComboBox CreatePresetComboBox()
        {
            var cb = new ComboBox
            {
                Width = 112,
                Height = 28,
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(TextPrimary),
                Background = new SolidColorBrush(ControlBgColor),
                BorderBrush = new SolidColorBrush(CardBorderColor),
                BorderThickness = new Thickness(1),
                Style = BuildDarkComboBoxStyle()
            };

            RefreshPresetItems(cb);
            cb.SelectionChanged += async (s, e) =>
            {
                if (_suppressEvents)
                    return;
                var selected = cb.SelectedItem as string;
                if (!string.IsNullOrEmpty(selected))
                {
                    _settings.ZapretPreset = selected;
                    _settings.Save();
                    if (_services.ZapretState == ServiceState.Running)
                    {
                        _services.StopZapret();
                        await _services.StartZapretAsync(_settings.ZapretPreset);
                    }
                }
            };
            return cb;
        }

        private static Style BuildDarkScrollBarStyle()
        {
            const string xaml = @"
                <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                       TargetType='ScrollBar'>
                    <Setter Property='Width' Value='6'/>
                    <Setter Property='MinWidth' Value='6'/>
                    <Setter Property='Background' Value='Transparent'/>
                    <Setter Property='Template'>
                        <Setter.Value>
                            <ControlTemplate TargetType='ScrollBar'>
                                <Grid Background='Transparent' Width='6'>
                                    <Track x:Name='PART_Track' IsDirectionReversed='True'>
                                        <Track.DecreaseRepeatButton>
                                            <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>
                                        </Track.DecreaseRepeatButton>
                                        <Track.IncreaseRepeatButton>
                                            <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>
                                        </Track.IncreaseRepeatButton>
                                        <Track.Thumb>
                                            <Thumb>
                                                <Thumb.Template>
                                                    <ControlTemplate TargetType='Thumb'>
                                                        <Border x:Name='bd' Background='#2B323D' CornerRadius='3'/>
                                                        <ControlTemplate.Triggers>
                                                            <Trigger Property='IsMouseOver' Value='True'>
                                                                <Setter TargetName='bd' Property='Background' Value='#3E4857'/>
                                                            </Trigger>
                                                        </ControlTemplate.Triggers>
                                                    </ControlTemplate>
                                                </Thumb.Template>
                                            </Thumb>
                                        </Track.Thumb>
                                    </Track>
                                </Grid>
                            </ControlTemplate>
                        </Setter.Value>
                    </Setter>
                </Style>";
            return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private static Style BuildDarkComboBoxStyle()
        {
            var itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(TextPrimary)));
            itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(CardBgColor)));
            itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));

            var itemTemplate = new ControlTemplate(typeof(ComboBoxItem));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "itemBd";
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            bd.AppendChild(cp);
            itemTemplate.VisualTree = bd;

            var hiTrigger = new Trigger { Property = ComboBoxItem.IsHighlightedProperty, Value = true };
            hiTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(ControlHoverColor), "itemBd"));
            itemTemplate.Triggers.Add(hiTrigger);
            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, itemTemplate));

            var style = new Style(typeof(ComboBox));
            style.Setters.Add(new Setter(ItemsControl.ItemContainerStyleProperty, itemStyle));

            var template = new ControlTemplate(typeof(ComboBox));
            var rootGrid = new FrameworkElementFactory(typeof(Grid));

            var toggleBtn = new FrameworkElementFactory(typeof(ToggleButton));
            toggleBtn.SetValue(ToggleButton.FocusableProperty, false);
            toggleBtn.SetValue(ToggleButton.IsCheckedProperty, new Binding("IsDropDownOpen") { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent), Mode = BindingMode.TwoWay });
            toggleBtn.SetValue(Control.TemplateProperty, BuildComboToggleTemplate());
            rootGrid.AppendChild(toggleBtn);

            var contentSite = new FrameworkElementFactory(typeof(ContentPresenter));
            contentSite.SetValue(ContentPresenter.IsHitTestVisibleProperty, false);
            contentSite.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ComboBox.SelectionBoxItemProperty));
            contentSite.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            contentSite.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            contentSite.SetValue(ContentPresenter.MarginProperty, new Thickness(8, 0, 22, 0));
            rootGrid.AppendChild(contentSite);

            var popup = new FrameworkElementFactory(typeof(Popup));
            popup.Name = "PART_Popup";
            popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
            popup.SetValue(Popup.IsOpenProperty, new TemplateBindingExtension(ComboBox.IsDropDownOpenProperty));
            popup.SetValue(Popup.AllowsTransparencyProperty, true);
            popup.SetValue(Popup.FocusableProperty, false);

            var dropBorder = new FrameworkElementFactory(typeof(Border));
            dropBorder.SetValue(Border.BackgroundProperty, new SolidColorBrush(CardBgColor));
            dropBorder.SetValue(Border.BorderBrushProperty, new SolidColorBrush(CardBorderColor));
            dropBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            dropBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            dropBorder.SetValue(Border.MinWidthProperty, 140.0);
            dropBorder.SetValue(Border.MaxHeightProperty, 220.0);
            dropBorder.SetValue(Border.MarginProperty, new Thickness(0, 4, 0, 0));

            var sv = new FrameworkElementFactory(typeof(ScrollViewer));
            var itemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            sv.AppendChild(itemsPresenter);
            dropBorder.AppendChild(sv);
            popup.AppendChild(dropBorder);
            rootGrid.AppendChild(popup);

            template.VisualTree = rootGrid;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static ControlTemplate BuildComboToggleTemplate()
        {
            var t = new ControlTemplate(typeof(ToggleButton));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "toggleBd";
            bd.SetValue(Border.BackgroundProperty, new SolidColorBrush(ControlBgColor));
            bd.SetValue(Border.BorderBrushProperty, new SolidColorBrush(CardBorderColor));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));

            var arrow = new FrameworkElementFactory(typeof(TextBlock));
            arrow.SetValue(TextBlock.TextProperty, "▾");
            arrow.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(TextSecondary));
            arrow.SetValue(TextBlock.FontSizeProperty, 10.0);
            arrow.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            arrow.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrow.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 7, 0));
            bd.AppendChild(arrow);

            t.VisualTree = bd;
            return t;
        }

        private void RefreshPresetItems(ComboBox cb)
        {
            _suppressEvents = true;
            try
            {
                var presets = _services.GetZapretPresets();
                cb.ItemsSource = presets;
                string target = presets.FirstOrDefault(p => p.Equals(_settings.ZapretPreset, StringComparison.OrdinalIgnoreCase))
                                ?? presets.FirstOrDefault();
                cb.SelectedItem = target;
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private static Button MakeTitleButton(string text, RoutedEventHandler onClick)
        {
            var btn = new Button
            {
                Content = text,
                Width = 32,
                Height = 32,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 13,
                Cursor = Cursors.Hand
            };

            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            template.VisualTree = border;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D2129")), "bd"));
            hoverTrigger.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(TextPrimary)));
            template.Triggers.Add(hoverTrigger);

            btn.Template = template;
            btn.Click += onClick;
            return btn;
        }

        private async void OnOrbClicked(object sender, RoutedEventArgs e)
        {
            bool anyRunningOrBusy =
                _services.TgProxyState == ServiceState.Running ||
                _services.TgProxyState == ServiceState.Starting ||
                _services.TgProxyState == ServiceState.Downloading ||
                _services.ZapretState == ServiceState.Running ||
                _services.ZapretState == ServiceState.Starting ||
                _services.ZapretState == ServiceState.Downloading;

            if (anyRunningOrBusy)
            {
                _services.StopAll();
                return;
            }

            if (!_settings.EnableTgWsProxy && !_settings.EnableZapret)
            {
                _settings.EnableTgWsProxy = true;
                _settings.EnableZapret = true;
                _settings.Save();
                _suppressEvents = true;
                _tgSwitch.IsOn = true;
                _zapretSwitch.IsOn = true;
                _suppressEvents = false;
            }

            var tasks = new System.Collections.Generic.List<Task>();
            if (_settings.EnableTgWsProxy)
                tasks.Add(_services.StartTgProxyAsync(_settings.TgProxySecret));
            if (_settings.EnableZapret)
                tasks.Add(_services.StartZapretAsync(_settings.ZapretPreset));

            await Task.WhenAll(tasks);
            RefreshPresetItems(_presetBox);
        }

        private async void OnTgSwitchToggled(object sender, EventArgs e)
        {
            if (_suppressEvents)
                return;

            _settings.EnableTgWsProxy = _tgSwitch.IsOn;
            _settings.Save();

            if (_orbButton.IsActive || _orbButton.IsBusy)
            {
                if (_settings.EnableTgWsProxy)
                    await _services.StartTgProxyAsync(_settings.TgProxySecret);
                else
                    _services.StopTgProxy();
            }
        }

        private async void OnZapretSwitchToggled(object sender, EventArgs e)
        {
            if (_suppressEvents)
                return;

            _settings.EnableZapret = _zapretSwitch.IsOn;
            _settings.Save();

            if (_orbButton.IsActive || _orbButton.IsBusy)
            {
                if (_settings.EnableZapret)
                {
                    await _services.StartZapretAsync(_settings.ZapretPreset);
                    RefreshPresetItems(_presetBox);
                }
                else
                {
                    _services.StopZapret();
                }
            }
        }

        private async Task CheckStartupUpdatesAsync(bool manual = false)
        {
            var report = await _services.CheckAndUpdateRepositoriesAsync();
            RefreshPresetItems(_presetBox);

            if (report.AnyUpdated && !string.IsNullOrEmpty(report.DetailsText))
            {
                if (_versionsText != null)
                    _versionsText.Text = "Обновлено · " + _services.ZapretVersion + " / " + _services.TgProxyVersion;
                MessageBox.Show(report.DetailsText, "Обновление модулей", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else if (manual && report.AllUpToDate)
            {
                if (_versionsText != null)
                    _versionsText.Text = "Установлены актуальные версии";
                if (_services.ZapretState == ServiceState.Stopped && _services.TgProxyState == ServiceState.Stopped)
                    _mainStatusText.Text = "Установлены актуальные версии";
            }

            if (!manual && _settings.AutoUpdateOnStart)
            {
                await CheckAppSelfUpdateAsync(false);
            }
        }

        private async Task CheckAppSelfUpdateAsync(bool manual)
        {
            if (_appUpdateText != null)
                _appUpdateText.Text = "Проверка GitHub...";
            if (_appUpdateBtn != null)
                _appUpdateBtn.IsEnabled = false;

            var res = await SelfUpdater.CheckForUpdateAsync();
            if (res.HasUpdate)
            {
                if (_appUpdateText != null)
                    _appUpdateText.Text = "Доступна " + res.LatestVersion;

                string prompt = "Доступна новая версия Broken " + res.LatestVersion + ".";
                if (!string.IsNullOrEmpty(res.ReleaseNotes))
                    prompt += "\n\nЧто нового:\n" + res.ReleaseNotes;
                prompt += "\n\nОбновить приложение сейчас?";

                var ans = MessageBox.Show(prompt, "Обновление Broken", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (ans == MessageBoxResult.Yes)
                {
                    if (_appUpdateText != null)
                        _appUpdateText.Text = "Скачивание " + res.LatestVersion + "...";
                    bool started = await SelfUpdater.DownloadAndApplyUpdateAsync(res.DownloadUrl, () =>
                    {
                        _forceExit = true;
                        _tray.Dispose();
                        _services.Dispose();
                    });
                    if (started)
                        Application.Current.Shutdown();
                }
            }
            else
            {
                if (_appUpdateText != null)
                    _appUpdateText.Text = res.Message;
            }

            if (_appUpdateBtn != null)
                _appUpdateBtn.IsEnabled = true;
        }

        private void RestoreFromTray()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                Opacity = 0;
                Show();
                WindowState = WindowState.Normal;
                Activate();
                BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            }));
        }

        private void ForceExit()
        {
            _forceExit = true;
            Close();
        }

        private void OnServicesStateChanged()
        {
            Dispatcher.BeginInvoke(new Action(SyncUiFromState));
        }

        private void SyncUiFromState()
        {
            _tgStatusText.Text = _services.TgProxyStatusText;
            _zapretStatusText.Text = _services.ZapretStatusText;
            if (_versionsText != null)
            {
                string zVer = string.IsNullOrEmpty(_services.ZapretVersion) ? "не скачан" : _services.ZapretVersion;
                string tVer = string.IsNullOrEmpty(_services.TgProxyVersion) ? "не скачан" : _services.TgProxyVersion;
                _versionsText.Text = "Zapret: " + zVer + "  ·  TG-WS-PROXY: " + tVer;
            }

            bool anyBusy =
                _services.IsUpdating ||
                _services.TgProxyState == ServiceState.Downloading ||
                _services.TgProxyState == ServiceState.Starting ||
                _services.ZapretState == ServiceState.Downloading ||
                _services.ZapretState == ServiceState.Starting;

            bool anyRunning =
                _services.TgProxyState == ServiceState.Running ||
                _services.ZapretState == ServiceState.Running;

            _orbButton.IsBusy = anyBusy;
            _orbButton.IsActive = anyRunning;
            _tray.UpdateStatus(anyRunning, anyBusy);

            if (_services.IsUpdating && !anyRunning)
            {
                _mainStatusText.Text = "Обновление репозиториев...";
                _mainStatusText.Foreground = new SolidColorBrush(AccentCyan);
            }
            else if (anyBusy)
            {
                _mainStatusText.Text = "Запуск модулей...";
                _mainStatusText.Foreground = new SolidColorBrush(AccentCyan);
            }
            else if (anyRunning)
            {
                _mainStatusText.Text = "Защита активна";
                _mainStatusText.Foreground = new SolidColorBrush(AccentCyan);
            }
            else
            {
                _mainStatusText.Text = "Отключено";
                _mainStatusText.Foreground = new SolidColorBrush(TextSecondary);
            }
        }

        private sealed class ToggleSwitch : Border
        {
            private readonly Border _track;
            private readonly Ellipse _knob;
            private readonly TranslateTransform _knobTransform;
            private bool _isOn;

            public event EventHandler Toggled;

            public bool IsOn
            {
                get { return _isOn; }
                set
                {
                    if (_isOn != value)
                    {
                        _isOn = value;
                        UpdateVisual(true);
                    }
                }
            }

            public ToggleSwitch()
            {
                Width = 44;
                Height = 24;
                Cursor = Cursors.Hand;
                Background = Brushes.Transparent;

                _track = new Border
                {
                    Width = 44,
                    Height = 24,
                    CornerRadius = new CornerRadius(12),
                    Background = new SolidColorBrush(SwitchOffBg)
                };

                _knobTransform = new TranslateTransform(3, 0);
                _knob = new Ellipse
                {
                    Width = 18,
                    Height = 18,
                    Fill = new SolidColorBrush(Colors.White),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    RenderTransform = _knobTransform
                };

                _track.Child = _knob;
                Child = _track;

                MouseLeftButtonUp += (s, e) =>
                {
                    IsOn = !IsOn;
                    var h = Toggled;
                    if (h != null)
                        h(this, EventArgs.Empty);
                };

                UpdateVisual(false);
            }

            private void UpdateVisual(bool animate)
            {
                Color targetBg = _isOn ? AccentCyan : SwitchOffBg;
                double targetX = _isOn ? 23.0 : 3.0;

                if (animate && IsLoaded)
                {
                    var bgAnim = new ColorAnimation(targetBg, TimeSpan.FromMilliseconds(160));
                    var brush = _track.Background as SolidColorBrush;
                    if (brush == null || brush.IsFrozen)
                    {
                        brush = new SolidColorBrush(_isOn ? SwitchOffBg : AccentCyan);
                        _track.Background = brush;
                    }
                    brush.BeginAnimation(SolidColorBrush.ColorProperty, bgAnim);

                    var xAnim = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(160))
                    {
                        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                    };
                    _knobTransform.BeginAnimation(TranslateTransform.XProperty, xAnim);
                }
                else
                {
                    _track.Background = new SolidColorBrush(targetBg);
                    _knobTransform.X = targetX;
                }
            }
        }
    }
}
