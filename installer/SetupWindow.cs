using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("Broken Setup")]
[assembly: AssemblyDescription("Установщик Broken для Windows")]
[assembly: AssemblyProduct("Broken Setup")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace BrokenSetup
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0].Equals("/uninstall", StringComparison.OrdinalIgnoreCase))
            {
                RunUninstall();
                return;
            }

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.Run(new SetupWindow());
        }

        private static void RunUninstall()
        {
            var res = MessageBox.Show(
                "Удалить приложение Broken с компьютера?",
                "Удаление Broken",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res != MessageBoxResult.Yes)
                return;

            try
            {
                foreach (var name in new[] { "Broken", "winws2", "winws", "tg-ws-proxy" })
                {
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try { p.Kill(); p.WaitForExit(1500); } catch { } finally { p.Dispose(); }
                    }
                }

                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Broken.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Broken");
                if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);

                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Broken", false))
                    {
                        string installDir = key != null ? key.GetValue("InstallLocation") as string : null;
                        if (!string.IsNullOrEmpty(installDir) && Directory.Exists(installDir))
                        {
                            // Schedule self-delete if running from installDir, else delete directly
                            string self = Assembly.GetExecutingAssembly().Location;
                            if (self.StartsWith(installDir, StringComparison.OrdinalIgnoreCase))
                            {
                                Process.Start(new ProcessStartInfo
                                {
                                    FileName = "cmd.exe",
                                    Arguments = "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + installDir + "\"",
                                    CreateNoWindow = true,
                                    UseShellExecute = false
                                });
                            }
                            else
                            {
                                Directory.Delete(installDir, true);
                            }
                        }
                    }
                    Registry.CurrentUser.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Broken", false);
                }
                catch { }

                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "schtasks.exe",
                        Arguments = "/Delete /F /TN \"BrokenBypassAutostart\"",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
                catch { }

                MessageBox.Show("Broken успешно удалён.", "Удаление завершено", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка при удалении: " + ex.Message, "Broken Setup", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public sealed class SetupWindow : Window
    {
        private static readonly Color BgColor = (Color)ColorConverter.ConvertFromString("#040507");
        private static readonly Color CardBgColor = (Color)ColorConverter.ConvertFromString("#0C0E12");
        private static readonly Color BorderColor = (Color)ColorConverter.ConvertFromString("#1B1F27");
        private static readonly Color TextPrimary = (Color)ColorConverter.ConvertFromString("#F1F4F8");
        private static readonly Color TextSecondary = (Color)ColorConverter.ConvertFromString("#828B99");
        private static readonly Color AccentCyan = (Color)ColorConverter.ConvertFromString("#2DCDFF");

        private TextBox _pathBox;
        private CheckBox _desktopCheck;
        private CheckBox _startMenuCheck;
        private CheckBox _launchCheck;
        private TextBlock _statusText;
        private Button _installBtn;

        public SetupWindow()
        {
            Title = "Установка Broken";
            Width = 440;
            Height = 350;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            FontFamily = new FontFamily("Segoe UI");

            BuildUi();
        }

        private void BuildUi()
        {
            var root = new Border
            {
                Background = new SolidColorBrush(BgColor),
                BorderBrush = new SolidColorBrush(BorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                ClipToBounds = true
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header
            var header = new Grid { Background = Brushes.Transparent, Margin = new Thickness(18, 0, 12, 0) };
            header.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };

            var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brand.Children.Add(Broken.LogoControl.CreateWordmark(19, TextPrimary));
            brand.Children.Add(new TextBlock
            {
                Text = "· Установщик",
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 13,
                Margin = new Thickness(8, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            header.Children.Add(brand);

            var closeBtn = new Button
            {
                Content = "✕",
                Width = 32,
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(TextSecondary),
                Cursor = Cursors.Hand
            };
            closeBtn.Click += (s, e) => Close();
            header.Children.Add(closeBtn);
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // Body
            var body = new StackPanel { Margin = new Thickness(22, 6, 22, 10) };
            body.Children.Add(new TextBlock
            {
                Text = "Папка установки",
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 6)
            });

            var pathRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string defaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Broken");
            _pathBox = new TextBox
            {
                Text = defaultDir,
                Height = 32,
                Padding = new Thickness(9, 6, 9, 6),
                FontSize = 12,
                Foreground = new SolidColorBrush(TextPrimary),
                Background = new SolidColorBrush(CardBgColor),
                BorderBrush = new SolidColorBrush(BorderColor),
                BorderThickness = new Thickness(1),
                CaretBrush = new SolidColorBrush(AccentCyan)
            };
            Grid.SetColumn(_pathBox, 0);
            pathRow.Children.Add(_pathBox);

            var browseBtn = MakeBtn("Обзор...", false, (s, e) =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dlg.SelectedPath = _pathBox.Text;
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string sel = dlg.SelectedPath;
                        if (!sel.EndsWith("Broken", StringComparison.OrdinalIgnoreCase))
                            sel = Path.Combine(sel, "Broken");
                        _pathBox.Text = sel;
                    }
                }
            });
            browseBtn.Height = 32;
            browseBtn.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(browseBtn, 1);
            pathRow.Children.Add(browseBtn);
            body.Children.Add(pathRow);

            var optsCard = new Border
            {
                Background = new SolidColorBrush(CardBgColor),
                BorderBrush = new SolidColorBrush(BorderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 12, 14, 12)
            };
            var opts = new StackPanel();
            _desktopCheck = MakeCheck("Создать ярлык на Рабочем столе", true);
            _startMenuCheck = MakeCheck("Добавить в меню «Пуск»", true);
            _launchCheck = MakeCheck("Запустить Broken после установки", true);
            _launchCheck.Margin = new Thickness(0);

            opts.Children.Add(_desktopCheck);
            opts.Children.Add(_startMenuCheck);
            opts.Children.Add(_launchCheck);
            optsCard.Child = opts;
            body.Children.Add(optsCard);

            Grid.SetRow(body, 1);
            grid.Children.Add(body);

            // Footer
            var footer = new Grid { Margin = new Thickness(22, 8, 22, 20) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _statusText = new TextBlock
            {
                Text = "Готов к установке",
                Foreground = new SolidColorBrush(TextSecondary),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_statusText, 0);
            footer.Children.Add(_statusText);

            _installBtn = MakeBtn("Установить", true, async (s, e) => await InstallAsync());
            _installBtn.Height = 36;
            _installBtn.Padding = new Thickness(20, 0, 20, 0);
            Grid.SetColumn(_installBtn, 1);
            footer.Children.Add(_installBtn);

            Grid.SetRow(footer, 2);
            grid.Children.Add(footer);

            root.Child = grid;
            Content = root;
        }

        private async Task InstallAsync()
        {
            _installBtn.IsEnabled = false;
            string installDir = _pathBox.Text.Trim();
            bool createDesktop = _desktopCheck.IsChecked == true;
            bool createStart = _startMenuCheck.IsChecked == true;
            bool launchAfter = _launchCheck.IsChecked == true;

            try
            {
                _statusText.Text = "Установка Broken...";
                _statusText.Foreground = new SolidColorBrush(AccentCyan);

                await Task.Run(() =>
                {
                    foreach (var name in new[] { "Broken", "winws2", "winws", "tg-ws-proxy" })
                    {
                        foreach (var p in Process.GetProcessesByName(name))
                        {
                            try { p.Kill(); p.WaitForExit(1500); } catch { } finally { p.Dispose(); }
                        }
                    }

                    Directory.CreateDirectory(installDir);
                    string targetExe = Path.Combine(installDir, "Broken.exe");
                    ExtractResource("Broken.exe", targetExe);

                    // Copy setup itself as uninstaller
                    string uninstallerPath = Path.Combine(installDir, "Uninstall.exe");
                    string selfPath = Assembly.GetExecutingAssembly().Location;
                    if (!string.Equals(selfPath, uninstallerPath, StringComparison.OrdinalIgnoreCase))
                        File.Copy(selfPath, uninstallerPath, true);

                    if (createDesktop)
                    {
                        string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Broken.lnk");
                        CreateShortcut(desktopLnk, targetExe, installDir, "Broken — обход блокировок");
                    }

                    if (createStart)
                    {
                        string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Broken");
                        Directory.CreateDirectory(startDir);
                        CreateShortcut(Path.Combine(startDir, "Broken.lnk"), targetExe, installDir, "Broken — обход блокировок");
                        CreateShortcut(Path.Combine(startDir, "Удалить Broken.lnk"), uninstallerPath, installDir, "Удалить Broken", "/uninstall");
                    }

                    using (var key = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Broken"))
                    {
                        key.SetValue("DisplayName", "Broken");
                        key.SetValue("DisplayVersion", "1.0.0");
                        key.SetValue("Publisher", "d1sochka");
                        key.SetValue("DisplayIcon", targetExe);
                        key.SetValue("InstallLocation", installDir);
                        key.SetValue("UninstallString", "\"" + uninstallerPath + "\" /uninstall");
                        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    }
                });

                _statusText.Text = "Установка завершена!";
                if (launchAfter)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = Path.Combine(installDir, "Broken.exe"),
                        WorkingDirectory = installDir,
                        UseShellExecute = true
                    });
                }
                Close();
            }
            catch (Exception ex)
            {
                _statusText.Text = "Ошибка: " + ex.Message;
                _statusText.Foreground = new SolidColorBrush(Colors.IndianRed);
                _installBtn.IsEnabled = true;
            }
        }

        private static void ExtractResource(string resName, string destPath)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream(resName))
            {
                if (s == null)
                    throw new InvalidOperationException("Встроенный файл " + resName + " не найден.");
                using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write))
                {
                    s.CopyTo(fs);
                }
            }
        }

        private static void CreateShortcut(string lnkPath, string targetPath, string workDir, string description, string args = "")
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            Type scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
            if (!string.IsNullOrEmpty(args))
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { args });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }

        private static CheckBox MakeCheck(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Foreground = new SolidColorBrush(TextPrimary),
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };
        }

        private static Button MakeBtn(string text, bool primary, RoutedEventHandler onClick)
        {
            var btn = new Button
            {
                Content = text,
                Padding = new Thickness(14, 0, 14, 0),
                Foreground = new SolidColorBrush(primary ? Color.FromRgb(4, 5, 7) : TextPrimary),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };

            var t = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.BackgroundProperty, new SolidColorBrush(primary ? AccentCyan : Color.FromRgb(20, 23, 30)));
            bd.SetValue(Border.BorderBrushProperty, new SolidColorBrush(primary ? AccentCyan : BorderColor));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            t.VisualTree = bd;

            btn.Template = t;
            btn.Click += onClick;
            return btn;
        }
    }
}
