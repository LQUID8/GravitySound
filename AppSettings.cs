using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace GravitySound
{
    public enum ThemeMode
    {
        Auto = 0,
        Dark = 1,
        Light = 2
    }

    public class AppRoutingRule
    {
        public string AppKey { get; set; }
        public string AppName { get; set; }
        public string TargetDeviceId { get; set; }
        public string TargetDeviceName { get; set; }
    }

    public class AppSettings
    {
        public bool StartWithWindows { get; set; }
        public bool ShowAllDevicesInFlyout { get; set; }
        public bool UseLogarithmicVolume { get; set; }
        public bool ScrollWheelOnTrayChangesVolume { get; set; }
        public bool ShowPeakMeters { get; set; }
        public bool EnableMediaHoverPopup { get; set; }
        public ThemeMode Theme { get; set; }

        // Feature 1: Hide unused devices
        public List<string> HiddenDeviceIds { get; set; }

        // Feature 2: Global hotkeys & quick output switcher
        public bool EnableSwitchHotkey { get; set; }
        public string SwitchHotkeyText { get; set; }
        public string PrimaryOutputDeviceId { get; set; }
        public string SecondaryOutputDeviceId { get; set; }
        public bool EnableMuteHotkey { get; set; }
        public string MuteHotkeyText { get; set; }

        // Feature 3: Remember app output rules
        public bool RememberMovedAppOutputs { get; set; }
        public List<AppRoutingRule> RoutingRules { get; set; }

        public AppSettings()
        {
            StartWithWindows = true;
            ShowAllDevicesInFlyout = true;
            UseLogarithmicVolume = false;
            ScrollWheelOnTrayChangesVolume = true;
            ShowPeakMeters = true;
            EnableMediaHoverPopup = true;
            Theme = ThemeMode.Auto;

            HiddenDeviceIds = new List<string>();
            EnableSwitchHotkey = false;
            SwitchHotkeyText = "Ctrl+Alt+S";
            PrimaryOutputDeviceId = string.Empty;
            SecondaryOutputDeviceId = string.Empty;
            EnableMuteHotkey = false;
            MuteHotkeyText = "Ctrl+Alt+M";

            RememberMovedAppOutputs = true;
            RoutingRules = new List<AppRoutingRule>();
        }

        public bool IsDeviceHidden(string deviceId)
        {
            if (HiddenDeviceIds == null || string.IsNullOrEmpty(deviceId)) return false;
            for (int i = 0; i < HiddenDeviceIds.Count; i++)
            {
                if (string.Equals(HiddenDeviceIds[i], deviceId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public void SetDeviceHidden(string deviceId, bool hidden)
        {
            if (string.IsNullOrEmpty(deviceId)) return;
            if (HiddenDeviceIds == null) HiddenDeviceIds = new List<string>();

            for (int i = HiddenDeviceIds.Count - 1; i >= 0; i--)
            {
                if (string.Equals(HiddenDeviceIds[i], deviceId, StringComparison.OrdinalIgnoreCase))
                {
                    if (!hidden) HiddenDeviceIds.RemoveAt(i);
                    else return;
                }
            }

            if (hidden)
            {
                HiddenDeviceIds.Add(deviceId);
            }
        }

        public AppRoutingRule FindRuleForApp(string appKey)
        {
            if (RoutingRules == null || string.IsNullOrEmpty(appKey)) return null;
            for (int i = 0; i < RoutingRules.Count; i++)
            {
                if (string.Equals(RoutingRules[i].AppKey, appKey, StringComparison.OrdinalIgnoreCase))
                {
                    return RoutingRules[i];
                }
            }
            return null;
        }

        public void SetRoutingRule(string appKey, string appName, string targetDeviceId, string targetDeviceName)
        {
            if (string.IsNullOrEmpty(appKey) || string.IsNullOrEmpty(targetDeviceId)) return;
            if (RoutingRules == null) RoutingRules = new List<AppRoutingRule>();

            AppRoutingRule existing = FindRuleForApp(appKey);
            if (existing != null)
            {
                existing.AppName = appName;
                existing.TargetDeviceId = targetDeviceId;
                existing.TargetDeviceName = targetDeviceName;
            }
            else
            {
                RoutingRules.Add(new AppRoutingRule
                {
                    AppKey = appKey,
                    AppName = appName,
                    TargetDeviceId = targetDeviceId,
                    TargetDeviceName = targetDeviceName
                });
            }
        }

        public bool RemoveRoutingRule(string appKey)
        {
            if (RoutingRules == null || string.IsNullOrEmpty(appKey)) return false;
            for (int i = RoutingRules.Count - 1; i >= 0; i--)
            {
                if (string.Equals(RoutingRules[i].AppKey, appKey, StringComparison.OrdinalIgnoreCase))
                {
                    RoutingRules.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public static string SettingsDirectory
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(appData, "LQUID8"), "GravitySound");
            }
        }

        public static string SettingsFilePath
        {
            get { return Path.Combine(SettingsDirectory, "settings.xml"); }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    XmlSerializer ser = new XmlSerializer(typeof(AppSettings));
                    using (FileStream fs = File.OpenRead(SettingsFilePath))
                    {
                        AppSettings loaded = ser.Deserialize(fs) as AppSettings;
                        if (loaded != null)
                        {
                            if (loaded.HiddenDeviceIds == null) loaded.HiddenDeviceIds = new List<string>();
                            if (loaded.RoutingRules == null) loaded.RoutingRules = new List<AppRoutingRule>();
                            loaded.StartWithWindows = StartupManager.IsEnabled();
                            return loaded;
                        }
                    }
                }
            }
            catch
            {
            }

            AppSettings defaults = new AppSettings();
            defaults.StartWithWindows = StartupManager.IsEnabled();
            return defaults;
        }

        public void Save()
        {
            try
            {
                if (!Directory.Exists(SettingsDirectory))
                {
                    Directory.CreateDirectory(SettingsDirectory);
                }

                XmlSerializer ser = new XmlSerializer(typeof(AppSettings));
                using (FileStream fs = File.Create(SettingsFilePath))
                {
                    ser.Serialize(fs, this);
                }
            }
            catch
            {
            }
        }
    }

    public static class HotkeyParser
    {
        public static bool TryParse(string text, out uint modifiers, out uint vk)
        {
            modifiers = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string[] parts = text.Split('+');
            Keys key = Keys.None;

            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (string.IsNullOrEmpty(p)) continue;

                if (string.Equals(p, "Ctrl", StringComparison.OrdinalIgnoreCase) || string.Equals(p, "Control", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= NativeMethods.MOD_CONTROL;
                }
                else if (string.Equals(p, "Alt", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= NativeMethods.MOD_ALT;
                }
                else if (string.Equals(p, "Shift", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= NativeMethods.MOD_SHIFT;
                }
                else if (string.Equals(p, "Win", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= NativeMethods.MOD_WIN;
                }
                else
                {
                    Keys parsed;
                    if (Enum.TryParse<Keys>(p, true, out parsed) && parsed != Keys.None)
                    {
                        key = parsed;
                    }
                }
            }

            if (key == Keys.None || modifiers == 0)
            {
                return false;
            }

            vk = (uint)key;
            return true;
        }

        public static string Format(KeyEventArgs e)
        {
            if (e == null) return string.Empty;
            Keys k = e.KeyCode;
            if (k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin)
            {
                return string.Empty;
            }

            List<string> parts = new List<string>();
            if (e.Control) parts.Add("Ctrl");
            if (e.Alt) parts.Add("Alt");
            if (e.Shift) parts.Add("Shift");
            if (parts.Count == 0) return string.Empty;

            parts.Add(k.ToString());
            return string.Join("+", parts.ToArray());
        }
    }

    public static class StartupManager
    {
        private const string RUN_KEY_PATH = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string VALUE_NAME = "GravitySound";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RUN_KEY_PATH, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(VALUE_NAME);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enable, string executablePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RUN_KEY_PATH))
                {
                    if (key == null) return false;
                    if (enable)
                    {
                        string path = string.IsNullOrEmpty(executablePath)
                            ? Process.GetCurrentProcess().MainModule.FileName
                            : executablePath;
                        key.SetValue(VALUE_NAME, "\"" + path + "\" --minimized", RegistryValueKind.String);
                    }
                    else
                    {
                        if (key.GetValue(VALUE_NAME) != null)
                        {
                            key.DeleteValue(VALUE_NAME, false);
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
