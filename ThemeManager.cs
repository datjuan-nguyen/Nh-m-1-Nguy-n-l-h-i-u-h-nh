using Microsoft.Win32;
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace task
{
    public enum ThemeMode
    {
        Dark,
        Light
    }

    public sealed class ThemePalette
    {
        public bool IsDark { get; }
        public Color BgBase { get; }
        public Color BgHeader { get; }
        public Color BgCard { get; }
        public Color BgGroup { get; }
        public Color BgHover { get; }
        public Color BgSelect { get; }
        public Color SidebarSelect { get; }
        public Color PlotBg { get; }
        public Color GridLine { get; }
        public Color StrokeColor { get; }
        public Color TextMain { get; }
        public Color TextSub { get; }
        public Color TextChartLabel { get; }
        public Color AccentBlue { get; }
        public Color AccentBlueHover { get; }
        public Color AccentGreen { get; }
        public Color AccentOrange { get; }
        public Color AccentRed { get; }

        public ThemePalette(
            bool isDark,
            Color bgBase,
            Color bgHeader,
            Color bgCard,
            Color bgGroup,
            Color bgHover,
            Color bgSelect,
            Color sidebarSelect,
            Color plotBg,
            Color gridLine,
            Color strokeColor,
            Color textMain,
            Color textSub,
            Color textChartLabel,
            Color accentBlue,
            Color accentBlueHover,
            Color accentGreen,
            Color accentOrange,
            Color accentRed)
        {
            IsDark = isDark;
            BgBase = bgBase;
            BgHeader = bgHeader;
            BgCard = bgCard;
            BgGroup = bgGroup;
            BgHover = bgHover;
            BgSelect = bgSelect;
            SidebarSelect = sidebarSelect;
            PlotBg = plotBg;
            GridLine = gridLine;
            StrokeColor = strokeColor;
            TextMain = textMain;
            TextSub = textSub;
            TextChartLabel = textChartLabel;
            AccentBlue = accentBlue;
            AccentBlueHover = accentBlueHover;
            AccentGreen = accentGreen;
            AccentOrange = accentOrange;
            AccentRed = accentRed;
        }
    }

    public static class ThemeManager
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private static readonly string ThemePrefPath = Path.Combine(AppContext.BaseDirectory, "theme_pref.cfg");

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static ThemeMode CurrentMode { get; private set; } = LoadSavedMode();
        public static ThemePalette CurrentPalette { get; private set; } = BuildPalette(CurrentMode == ThemeMode.Dark);

        public static event Action? ThemeChanged;

        public static bool IsSystemDark()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                object? val = key?.GetValue("AppsUseLightTheme");
                if (val is int i) return i == 0;
            }
            catch { }
            return true;
        }

        public static ThemeMode LoadSavedMode()
        {
            try
            {
                if (!File.Exists(ThemePrefPath))
                    return IsSystemDark() ? ThemeMode.Dark : ThemeMode.Light;

                string raw = File.ReadAllText(ThemePrefPath).Trim().ToLowerInvariant();
                return raw == "light" ? ThemeMode.Light : ThemeMode.Dark;
            }
            catch
            {
                return ThemeMode.Dark;
            }
        }

        public static void SaveMode(ThemeMode mode)
        {
            try
            {
                File.WriteAllText(ThemePrefPath, mode == ThemeMode.Light ? "light" : "dark");
            }
            catch { }
        }

        public static void SetMode(ThemeMode mode, bool save = true)
        {
            if (CurrentMode == mode) return;
            CurrentMode = mode;
            if (save) SaveMode(mode);
            CurrentPalette = BuildPalette(mode == ThemeMode.Dark);
            ThemeChanged?.Invoke();
        }

        public static void ToggleMode()
        {
            SetMode(CurrentMode == ThemeMode.Dark ? ThemeMode.Light : ThemeMode.Dark, save: true);
        }

        public static void ApplyTitleBar(Form form, bool isDark)
        {
            try
            {
                if (form.IsDisposed || !form.IsHandleCreated) return;
                int flag = isDark ? 1 : 0;
                _ = DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref flag, sizeof(int));
            }
            catch { }
        }

        private static ThemePalette BuildPalette(bool isDark)
        {
            if (isDark)
            {
                return new ThemePalette(
                    isDark: true,
                    bgBase: Color.FromArgb(22, 23, 27),
                    bgHeader: Color.FromArgb(28, 30, 36),
                    bgCard: Color.FromArgb(31, 33, 40),
                    bgGroup: Color.FromArgb(38, 41, 50),
                    bgHover: Color.FromArgb(46, 50, 61),
                    bgSelect: Color.FromArgb(10, 132, 255),
                    sidebarSelect: Color.FromArgb(42, 46, 58),
                    plotBg: Color.FromArgb(20, 22, 27),
                    gridLine: Color.FromArgb(38, 42, 52),
                    strokeColor: Color.FromArgb(52, 56, 68),
                    textMain: Color.FromArgb(242, 244, 248),
                    textSub: Color.FromArgb(148, 156, 172),
                    textChartLabel: Color.FromArgb(165, 173, 188),
                    accentBlue: Color.FromArgb(10, 132, 255),
                    accentBlueHover: Color.FromArgb(30, 144, 255),
                    accentGreen: Color.FromArgb(48, 209, 88),
                    accentOrange: Color.FromArgb(255, 159, 10),
                    accentRed: Color.FromArgb(255, 69, 58));
            }

            return new ThemePalette(
                isDark: false,
                bgBase: Color.FromArgb(243, 245, 249),
                bgHeader: Color.FromArgb(255, 255, 255),
                bgCard: Color.FromArgb(255, 255, 255),
                bgGroup: Color.FromArgb(236, 240, 247),
                bgHover: Color.FromArgb(224, 230, 240),
                bgSelect: Color.FromArgb(10, 132, 255),
                sidebarSelect: Color.FromArgb(226, 237, 255),
                plotBg: Color.FromArgb(248, 250, 253),
                gridLine: Color.FromArgb(222, 228, 238),
                strokeColor: Color.FromArgb(208, 215, 226),
                textMain: Color.FromArgb(20, 24, 31),
                textSub: Color.FromArgb(82, 92, 108),
                textChartLabel: Color.FromArgb(62, 72, 88),
                accentBlue: Color.FromArgb(10, 132, 255),
                accentBlueHover: Color.FromArgb(0, 114, 235),
                accentGreen: Color.FromArgb(22, 163, 74),
                accentOrange: Color.FromArgb(217, 119, 6),
                accentRed: Color.FromArgb(220, 38, 38));
        }
    }
}