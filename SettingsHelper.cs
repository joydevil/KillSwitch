using System;
using Microsoft.Win32;

namespace KillSwitch
{
    public static class SettingsHelper
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "KillSwitchGuard";
        private const string AppReg = @"Software\KillSwitch";

        public static bool IsAutoStartEnabled()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
            return key?.GetValue(AppName) != null;
        }

        public static void SetAutoStart(bool enable, bool startMinimized)
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enable) key.SetValue(AppName, $"\"{exe}\"{(startMinimized ? " --minimized" : "")}");
            else key.DeleteValue(AppName, false);
        }

        public static bool GetStartMinimized()
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppReg);
            return (int)(key.GetValue("StartMinimized", 0) ?? 0) == 1;
        }

        public static void SetStartMinimized(bool val)
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppReg);
            key.SetValue("StartMinimized", val ? 1 : 0);
            if (IsAutoStartEnabled()) SetAutoStart(true, val);
        }

        public static bool GetMinimizeOnClose()
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppReg);
            return (int)(key.GetValue("MinimizeOnClose", 0) ?? 0) == 1;
        }

        public static void SetMinimizeOnClose(bool val)
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppReg);
            key.SetValue("MinimizeOnClose", val ? 1 : 0);
        }

        public static bool GetHipsEnabled()
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppReg);
            return (int)(key.GetValue("HipsEnabled", 1) ?? 1) == 1;
        }

        public static void SetHipsEnabled(bool val)
        {
            using var key = Registry.CurrentUser.CreateSubKey(AppReg);
            key.SetValue("HipsEnabled", val ? 1 : 0);
        }
    }
}
