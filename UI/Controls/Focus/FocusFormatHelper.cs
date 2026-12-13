using System;
using System.IO;
using System.Windows.Media;

namespace UI.Controls.Focus
{
    public static class FocusFormatHelper
    {
        public static Color ComputeAdaptiveSwitchColor(Color accentColor, bool isDarkTheme)
        {
            RgbToHsl(accentColor, out double h, out double s, out _);

            double targetH = s < 0.12 ? 200.0 : (h + 190.0) % 360.0;
            if (targetH >= 50.0 && targetH <= 85.0)
            {
                targetH = 32.0;
            }
            else if (targetH > 85.0 && targetH <= 120.0)
            {
                targetH = 172.0;
            }

            double targetS = isDarkTheme ? 0.78 : 0.80;
            double targetL = isDarkTheme ? 0.66 : 0.38;
            return HslToRgb(targetH, targetS, targetL);
        }

        public static SolidColorBrush CreateAdaptiveSwitchBrush(Color accentColor, bool isDarkTheme)
        {
            var brush = new SolidColorBrush(ComputeAdaptiveSwitchColor(accentColor, isDarkTheme));
            brush.Freeze();
            return brush;
        }

        private static void RgbToHsl(Color c, out double h, out double s, out double l)
        {
            double r = c.R / 255.0;
            double g = c.G / 255.0;
            double b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            l = (max + min) / 2.0;

            if (Math.Abs(max - min) < 1e-6)
            {
                h = 0.0;
                s = 0.0;
                return;
            }

            double d = max - min;
            s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);

            if (max == r)
            {
                h = ((g - b) / d + (g < b ? 6.0 : 0.0)) * 60.0;
            }
            else if (max == g)
            {
                h = ((b - r) / d + 2.0) * 60.0;
            }
            else
            {
                h = ((r - g) / d + 4.0) * 60.0;
            }
        }

        private static Color HslToRgb(double h, double s, double l)
        {
            double c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
            double hp = h / 60.0;
            double x = c * (1.0 - Math.Abs(hp % 2.0 - 1.0));
            double m = l - c / 2.0;

            double r1, g1, b1;
            if (hp < 1.0) { r1 = c; g1 = x; b1 = 0; }
            else if (hp < 2.0) { r1 = x; g1 = c; b1 = 0; }
            else if (hp < 3.0) { r1 = 0; g1 = c; b1 = x; }
            else if (hp < 4.0) { r1 = 0; g1 = x; b1 = c; }
            else if (hp < 5.0) { r1 = x; g1 = 0; b1 = c; }
            else { r1 = c; g1 = 0; b1 = x; }

            byte r = (byte)Math.Max(0, Math.Min(255, Math.Round((r1 + m) * 255.0)));
            byte g = (byte)Math.Max(0, Math.Min(255, Math.Round((g1 + m) * 255.0)));
            byte b = (byte)Math.Max(0, Math.Min(255, Math.Round((b1 + m) * 255.0)));
            return Color.FromRgb(r, g, b);
        }
        public static string FormatShortDuration(int seconds)
        {
            if (seconds <= 0)
            {
                return "0s";
            }
            if (seconds < 60)
            {
                return $"{seconds}s";
            }
            if (seconds < 3600)
            {
                int mins = Math.Max(1, (int)Math.Round(seconds / 60.0));
                if (mins >= 60)
                {
                    return "1h";
                }
                return $"{mins}m";
            }

            int h = seconds / 3600;
            int m = (int)Math.Round((seconds % 3600) / 60.0);
            if (m >= 60)
            {
                h++;
                m = 0;
            }
            return m > 0 ? $"{h}h{m}m" : $"{h}h";
        }

        public static string FormatLaneSubtitle(int totalSeconds, int maxStreakSeconds, bool isOther)
        {
            string totalText = FormatShortDuration(totalSeconds);
            if (isOther || maxStreakSeconds <= 0)
            {
                return totalText;
            }
            return $"{totalText}, max {FormatShortDuration(maxStreakSeconds)}";
        }

        public static bool HasValidIconFile(string iconFile)
        {
            if (string.IsNullOrWhiteSpace(iconFile))
            {
                return false;
            }
            if (iconFile.IndexOf("pack:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            string fullPath = iconFile.IndexOf(":", StringComparison.Ordinal) >= 0
                ? iconFile
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, iconFile);
            return File.Exists(fullPath);
        }
    }
}
