using System;
using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;

namespace KillSwitch
{
    public static class AdminHelper
    {
        public static bool IsRunAsAdmin()
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }

        public static void RestartAsAdmin(string currentTab = "Radar")
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exePath)) return;

            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = $"--tab={currentTab}",
                UseShellExecute = true,
                Verb = "runas"
            };

            try
            {
                Process.Start(startInfo);
                Environment.Exit(0);
            }
            catch { /* Пользователь отменил UAC */ }
        }

        public static void SetAlwaysAdmin(bool enable)
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exePath)) return;

            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
            if (enable) key.SetValue(exePath, "~ RUNASADMIN");
            else key.DeleteValue(exePath, false);
        }
    }
}


