using System;
using System.IO;
using FreePin.Services;
using FreePin.UI;

namespace FreePin.Models
{
    public sealed class AppSettings
    {
        public int Version { get; set; } = 1;
        public bool CacheEnabled { get; set; } = true;
        public int CacheRetentionDays { get; set; } = 7;
        public int CacheMaxCount { get; set; } = 100;
        public string CachePath { get; set; } = string.Empty;

        public bool RememberCaptureStyle { get; set; } = true;
        public string CaptureColor { get; set; } = "#5F7A62";
        public double CaptureThickness { get; set; } = 3;
        public bool PinDoubleClickCloses { get; set; } = true;
        public bool SmartSelectionEnabled { get; set; } = true;
        public bool StartWithWindows { get; set; }
        public double CaptureDimOpacity { get; set; } = 0.45;
        public string ThemeId { get; set; } = "sand";
        public HotkeyBinding ExitHotkey { get; set; } = HotkeyBinding.DefaultExit();

        public string OutputDirectory { get; set; } = string.Empty;
        public bool OutputAskEachTime { get; set; }
        public string OutputFormat { get; set; } = "png";
        public int OutputJpegQuality { get; set; } = 92;

        public HotkeyBinding ScreenshotHotkey { get; set; } = HotkeyBinding.DefaultScreenshot();
        public HotkeyBinding FullscreenHotkey { get; set; } = HotkeyBinding.DefaultFullscreen();
        public HotkeyBinding PinHotkey { get; set; } = HotkeyBinding.DefaultPin();
        public HotkeyBinding CacheHotkey { get; set; } = HotkeyBinding.DefaultCache();

        public bool WelcomeShown { get; set; }

        public static string DefaultOutputDirectory
        {
            get
            {
                string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (string.IsNullOrWhiteSpace(pictures))
                    pictures = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(pictures, "FreePin");
            }
        }

        public void EnsureDefaults()
        {
            if (CacheRetentionDays < 1)
                CacheRetentionDays = 7;
            if (CacheRetentionDays > 3650)
                CacheRetentionDays = 3650;
            if (CacheMaxCount < 1)
                CacheMaxCount = 100;
            if (CacheMaxCount > 1000)
                CacheMaxCount = 1000;
            if (string.IsNullOrWhiteSpace(CachePath))
                CachePath = SettingsService.DefaultCachePath;
            ThemeId = UiTheme.NormalizeId(ThemeId);
            if (string.IsNullOrWhiteSpace(OutputDirectory))
                OutputDirectory = DefaultOutputDirectory;
            string format = (OutputFormat ?? string.Empty).Trim().ToLowerInvariant();
            if (format != "png" && format != "jpg" && format != "bmp")
                format = "png";
            OutputFormat = format;
            if (OutputJpegQuality < 60)
                OutputJpegQuality = 60;
            if (OutputJpegQuality > 100)
                OutputJpegQuality = 100;
            if (string.IsNullOrWhiteSpace(CaptureColor))
                CaptureColor = "#5F7A62";
            if (double.IsNaN(CaptureThickness) || double.IsInfinity(CaptureThickness))
                CaptureThickness = 3;
            if (CaptureThickness < 1)
                CaptureThickness = 1;
            if (CaptureThickness > 30)
                CaptureThickness = 30;
            if (double.IsNaN(CaptureDimOpacity) || double.IsInfinity(CaptureDimOpacity))
                CaptureDimOpacity = 0.45;
            if (CaptureDimOpacity < 0)
                CaptureDimOpacity = 0;
            if (CaptureDimOpacity > 1)
                CaptureDimOpacity = 1;
            if (ExitHotkey == null || ExitHotkey.VirtualKey <= 0)
                ExitHotkey = HotkeyBinding.DefaultExit();
            if (ScreenshotHotkey == null)
                ScreenshotHotkey = HotkeyBinding.DefaultScreenshot();
            if (FullscreenHotkey == null)
                FullscreenHotkey = HotkeyBinding.DefaultFullscreen();
            if (PinHotkey == null)
                PinHotkey = HotkeyBinding.DefaultPin();
            if (CacheHotkey == null)
                CacheHotkey = HotkeyBinding.DefaultCache();
        }

        public AppSettings Clone()
        {
            EnsureDefaults();
            return new AppSettings
            {
                Version = Version,
                CacheEnabled = CacheEnabled,
                CacheRetentionDays = CacheRetentionDays,
                CacheMaxCount = CacheMaxCount,
                CachePath = CachePath,
                RememberCaptureStyle = RememberCaptureStyle,
                CaptureColor = CaptureColor,
                CaptureThickness = CaptureThickness,
                PinDoubleClickCloses = PinDoubleClickCloses,
                SmartSelectionEnabled = SmartSelectionEnabled,
                StartWithWindows = StartWithWindows,
                CaptureDimOpacity = CaptureDimOpacity,
                ThemeId = ThemeId,
                ExitHotkey = ExitHotkey.Clone(),
                OutputDirectory = OutputDirectory,
                OutputAskEachTime = OutputAskEachTime,
                OutputFormat = OutputFormat,
                OutputJpegQuality = OutputJpegQuality,
                ScreenshotHotkey = ScreenshotHotkey.Clone(),
                FullscreenHotkey = FullscreenHotkey.Clone(),
                PinHotkey = PinHotkey.Clone(),
                CacheHotkey = CacheHotkey.Clone(),
                WelcomeShown = WelcomeShown
            };
        }
    }
}
