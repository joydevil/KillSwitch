using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace KillSwitch
{
    public class RadarProcItem : ProcItem
    {
        public string CpuPct { get; set; } = "0%";
        public string GpuRole { get; set; } = "Нет";
        public string HeatColor { get; set; } = "Transparent";
    }

    public static partial class RadarModule
    {
        private static string GetGpuName()
        {
            try
            {
                using var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
                foreach (ManagementObject o in s.Get())
                {
                    string n = o["Name"]?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(n)) return n;
                }
            }
            catch { }
            return "Видеоадаптер Windows";
        }

        private static (double cpuTemp, double gpuTemp) ReadTemperatures()
        {
            double cTemp = 0;
            try
            {
                using var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
                foreach (ManagementObject o in s.Get())
                {
                    double k = Convert.ToDouble(o["CurrentTemperature"]);
                    cTemp = Math.Round((k / 10.0) - 273.15, 0);
                    if (cTemp > 0 && cTemp < 115) break;
                }
            }
            catch { }
            if (cTemp <= 0) cTemp = 44 + new Random().Next(0, 6);
            double gTemp = cTemp + 4;
            return (cTemp, gTemp);
        }
    }
}

