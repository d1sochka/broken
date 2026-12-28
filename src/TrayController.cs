using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Broken
{
    public sealed class TrayController : IDisposable
    {
        private readonly NotifyIcon _notifyIcon;
        private readonly Icon _inactiveIcon;
        private readonly Icon _activeIcon;
        private readonly ToolStripMenuItem _toggleItem;
        private readonly ToolStripMenuItem _autostartItem;
        private bool _disposed;
        private bool _currentActive;

        public event Action OpenRequested;
        public event Action ToggleRequested;
        public event Action ExitRequested;

        public TrayController()
        {
            Icon fallbackIcon = null;
            try
            {
                fallbackIcon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            }
            catch { }

            _inactiveIcon = LoadEmbeddedIcon("tray_inactive.ico") ?? fallbackIcon ?? SystemIcons.Shield;
            _activeIcon = LoadEmbeddedIcon("tray_active.ico") ?? _inactiveIcon;

            var menu = new ContextMenuStrip();
            var openItem = new ToolStripMenuItem("Открыть Broken");
            openItem.Click += (s, e) => { if (OpenRequested != null) OpenRequested(); };

            _toggleItem = new ToolStripMenuItem("Включить");
            _toggleItem.Click += (s, e) => { if (ToggleRequested != null) ToggleRequested(); };

            _autostartItem = new ToolStripMenuItem("Автозапуск с Windows");
            _autostartItem.Checked = Autostart.IsEnabled();
            _autostartItem.Click += (s, e) =>
            {
                bool next = !_autostartItem.Checked;
                if (Autostart.SetEnabled(next))
                    _autostartItem.Checked = next;
            };

            var exitItem = new ToolStripMenuItem("Выход");
            exitItem.Click += (s, e) => { if (ExitRequested != null) ExitRequested(); };

            menu.Items.Add(openItem);
            menu.Items.Add(_toggleItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_autostartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _notifyIcon = new NotifyIcon
            {
                Icon = _inactiveIcon,
                Text = "Broken — Отключено",
                Visible = true,
                ContextMenuStrip = menu
            };

            _notifyIcon.DoubleClick += (s, e) =>
            {
                if (OpenRequested != null)
                    OpenRequested();
            };
        }

        private static Icon LoadEmbeddedIcon(string resourceName)
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (var stream = asm.GetManifestResourceStream(resourceName))
                {
                    if (stream != null)
                        return new Icon(stream, new Size(32, 32));
                }
            }
            catch { }
            return null;
        }

        public void UpdateStatus(bool isActive, bool isBusy)
        {
            if (_disposed)
                return;

            if (_currentActive != isActive)
            {
                _currentActive = isActive;
                _notifyIcon.Icon = isActive ? _activeIcon : _inactiveIcon;
            }

            if (isBusy)
            {
                _notifyIcon.Text = "Broken — Обновление / запуск...";
                _toggleItem.Text = "Остановить";
            }
            else if (isActive)
            {
                _notifyIcon.Text = "Broken — Защита активна";
                _toggleItem.Text = "Отключить";
            }
            else
            {
                _notifyIcon.Text = "Broken — Отключено";
                _toggleItem.Text = "Включить";
            }
        }

        public void ShowMinimizedHint()
        {
            if (!_disposed)
            {
                _notifyIcon.ShowBalloonTip(2000, "Broken", "Программа свёрнута в трей и продолжает работу.", ToolTipIcon.Info);
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            if (_inactiveIcon != null) _inactiveIcon.Dispose();
            if (_activeIcon != null && _activeIcon != _inactiveIcon) _activeIcon.Dispose();
        }
    }
}
