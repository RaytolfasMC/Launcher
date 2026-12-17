// Copyright (C) 2026 Raytolfas
// This file is part of Raytolfas Launcher.

using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace RaytolfasLauncher
{
    public partial class TrayMenuWindow : Window
    {
        private readonly Action _onOpen;
        private readonly Action _onLaunch;
        private readonly Action _onModpacks;
        private readonly Action _onExit;
        private bool _isClosing;

        [StructLayout(LayoutKind.Sequential)]
        private struct WinPoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out WinPoint lpPoint);

        public TrayMenuWindow() : this("", () => { }, () => { }, () => { }, () => { }) { }

        public TrayMenuWindow(
            string language,
            Action onOpen,
            Action onLaunch,
            Action onModpacks,
            Action onExit)
        {
            InitializeComponent();
            _onOpen = onOpen;
            _onLaunch = onLaunch;
            _onModpacks = onModpacks;
            _onExit = onExit;

            string lang = LocalizationManager.NormalizeLanguage(language);
            OpenItemBtn.Content = LocalizationManager.Get("tray.open", lang);
            LaunchItemBtn.Content = LocalizationManager.Get("tray.launch", lang);
            ModpacksItemBtn.Content = LocalizationManager.Get("tray.modpacks", lang);
            ExitItemBtn.Content = LocalizationManager.Get("tray.exit", lang);

            Deactivated += (_, _) => CloseSafely();
            Opened += (_, _) => PositionNearCursor();
        }

        private void PositionNearCursor()
        {
            var screen = Screens.Primary;
            if (screen == null)
                return;

            double scale = screen.Scaling > 0 ? screen.Scaling : 1.0;
            int widthPx = (int)Math.Ceiling((Bounds.Width > 0 ? Bounds.Width : 200) * scale);
            int heightPx = (int)Math.Ceiling((Bounds.Height > 0 ? Bounds.Height : 160) * scale);

            var workArea = screen.WorkingArea;
            int x = workArea.Right - widthPx - (int)(12 * scale);
            int y = workArea.Bottom - heightPx - (int)(12 * scale);

            if (OperatingSystem.IsWindows() && GetCursorPos(out var pt))
            {
                x = pt.X - widthPx / 2;
                y = pt.Y - heightPx - (int)(8 * scale);

                if (x + widthPx > workArea.Right)
                    x = workArea.Right - widthPx - (int)(8 * scale);
                if (x < workArea.X)
                    x = workArea.X + (int)(8 * scale);
                if (y < workArea.Y)
                    y = pt.Y + (int)(8 * scale);
                if (y + heightPx > workArea.Bottom)
                    y = workArea.Bottom - heightPx - (int)(8 * scale);
            }

            Position = new PixelPoint(x, y);
        }

        private void CloseSafely()
        {
            if (_isClosing)
                return;

            _isClosing = true;
            Close();
        }

        private void Open_Click(object? sender, RoutedEventArgs e)
        {
            CloseSafely();
            _onOpen();
        }

        private void Launch_Click(object? sender, RoutedEventArgs e)
        {
            CloseSafely();
            _onLaunch();
        }

        private void Modpacks_Click(object? sender, RoutedEventArgs e)
        {
            CloseSafely();
            _onModpacks();
        }

        private void Exit_Click(object? sender, RoutedEventArgs e)
        {
            CloseSafely();
            _onExit();
        }
    }
}
