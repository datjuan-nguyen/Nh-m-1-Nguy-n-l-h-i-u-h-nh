using LibreHardwareMonitor.Hardware;
using Microsoft.VisualBasic.Devices;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace task
{
    public class SystemMonitorService : IDisposable
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS lpIoCounters);

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        private class SensorStats
        {
            public float Min = float.MaxValue;
            public float Max = float.MinValue;
            public double Sum = 0;
            public int Count = 0;
        }

        private readonly LibreHardwareMonitor.Hardware.Computer _computer;
        private readonly Dictionary<string, SensorStats> _statsHistory = new();
        private Dictionary<int, TimeSpan> _lastCpuTimes = new();
        private readonly ConcurrentDictionary<int, ulong> _lastIoBytes = new();
        private readonly ConcurrentDictionary<string, Image> _iconCache = new();
        private readonly Image _defaultIcon = SystemIcons.Application.ToBitmap();
        private DateTime _lastCheck = DateTime.Now;
        private long _lastNetBytes = 0;

        public SystemMonitorService()
        {
            _computer = new LibreHardwareMonitor.Hardware.Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true,
                IsStorageEnabled = true,
                IsNetworkEnabled = true,
                IsMotherboardEnabled = true
            };
            try { _computer.Open(); } catch { }
            _lastNetBytes = GetNetworkBytes();
        }

        public void ResetMinMax() => _statsHistory.Clear();

        public List<SensorRow> CollectHardwareSensors()
        {
            var rows = new List<SensorRow>();

            foreach (IHardware hw in _computer.Hardware)
            {
                hw.Update();
                foreach (IHardware sub in hw.SubHardware) sub.Update();

                var allSensors = hw.Sensors.Concat(hw.SubHardware.SelectMany(s => s.Sensors))
                    .Where(s => s.Value.HasValue)
                    .OrderBy(s => s.SensorType)
                    .ThenBy(s => s.Name)
                    .ToList();

                if (allSensors.Count == 0) continue;

                rows.Add(new SensorRow
                {
                    IsGroupHeader = true,
                    Category = hw.HardwareType.ToString().ToUpper(),
                    SensorName = $"[{hw.HardwareType}] {hw.Name}"
                });

                foreach (ISensor sensor in allSensors)
                {
                    float val = sensor.Value!.Value;
                    string key = $"{hw.Identifier}_{sensor.Identifier}";

                    if (!_statsHistory.TryGetValue(key, out var st))
                    {
                        st = new SensorStats();
                        _statsHistory[key] = st;
                    }

                    if (val < st.Min) st.Min = val;
                    if (val > st.Max) st.Max = val;
                    st.Sum += val;
                    st.Count++;

                    string unit = GetSensorUnit(sensor.SensorType);
                    float scale = GetSensorMaxScale(sensor.SensorType, st.Max);

                    rows.Add(new SensorRow
                    {
                        IsGroupHeader = false,
                        Category = sensor.SensorType.ToString(),
                        SensorName = $"    {sensor.Name}",
                        Current = $"{val:0.0} {unit}",
                        Min = $"{st.Min:0.0} {unit}",
                        Max = $"{st.Max:0.0} {unit}",
                        Average = $"{(st.Sum / st.Count):0.0} {unit}",
                        RawValue = val,
                        MaxScale = scale
                    });
                }
            }

            return rows;
        }

        public (List<ProcessInfo> Processes, float TotalDiskKBs, float NetKBs) CollectProcesses()
        {
            DateTime now = DateTime.Now;
            double seconds = Math.Max((now - _lastCheck).TotalSeconds, 0.5);

            var currentCpu = new Dictionary<int, TimeSpan>();
            var results = new List<ProcessInfo>();
            double sumDisk = 0;

            foreach (Process proc in Process.GetProcesses())
            {
                try
                {
                    int pid = proc.Id;
                    string name = proc.ProcessName;

                    TimeSpan cpuTime = proc.TotalProcessorTime;
                    currentCpu[pid] = cpuTime;
                    double cpuPct = 0;
                    if (_lastCpuTimes.TryGetValue(pid, out TimeSpan prevTime))
                    {
                        double usedMs = (cpuTime - prevTime).TotalMilliseconds;
                        cpuPct = Math.Max(0, (usedMs / (seconds * 1000 * Environment.ProcessorCount)) * 100);
                    }

                    double ramMb = proc.WorkingSet64 / (1024.0 * 1024.0);
                    double diskKBs = CalculateDiskKBs(proc, seconds);
                    sumDisk += diskKBs;

                    string path = "System / Protected Process";
                    string priority = "Normal";
                    string uptime = "--";
                    try
                    {
                        path = proc.MainModule?.FileName ?? path;
                        priority = proc.PriorityClass.ToString();
                        TimeSpan runTime = now - proc.StartTime;
                        uptime = $"{(int)runTime.TotalHours:00}:{runTime.Minutes:00}:{runTime.Seconds:00}";
                    }
                    catch { }

                    results.Add(new ProcessInfo
                    {
                        Pid = pid,
                        Name = name,
                        Icon = GetAppIcon(path, name),
                        Cpu = Math.Round(cpuPct, 1),
                        RamMB = Math.Round(ramMb, 1),
                        DiskKBs = Math.Round(diskKBs, 1),
                        Threads = proc.Threads.Count,
                        Priority = priority,
                        Uptime = uptime,
                        FilePath = path
                    });
                }
                catch { }
            }

            _lastCpuTimes = currentCpu;
            _lastCheck = now;

            long netNow = GetNetworkBytes();
            float netKBs = _lastNetBytes > 0 ? (float)((netNow - _lastNetBytes) / 1024.0 / seconds) : 0;
            _lastNetBytes = netNow;

            return (results, (float)sumDisk, Math.Max(0, netKBs));
        }

        private static string GetSensorUnit(SensorType type) => type switch
        {
            SensorType.Temperature => "°C",
            SensorType.Clock => "MHz",
            SensorType.Load => "%",
            SensorType.Power => "W",
            SensorType.Voltage => "V",
            SensorType.Fan => "RPM",
            SensorType.Data => "GB",
            SensorType.SmallData => "MB",
            SensorType.Throughput => "KB/s",
            _ => ""
        };

        private static float GetSensorMaxScale(SensorType type, float observedMax) => type switch
        {
            SensorType.Temperature => 105f,
            SensorType.Load => 100f,
            SensorType.Clock => Math.Max(5500f, observedMax * 1.1f),
            SensorType.Power => Math.Max(150f, observedMax * 1.2f),
            _ => Math.Max(100f, observedMax * 1.2f)
        };

        private double CalculateDiskKBs(Process p, double seconds)
        {
            try
            {
                if (GetProcessIoCounters(p.Handle, out IO_COUNTERS io))
                {
                    ulong total = io.ReadTransferCount + io.WriteTransferCount;
                    if (_lastIoBytes.TryGetValue(p.Id, out ulong prev))
                    {
                        _lastIoBytes[p.Id] = total;
                        return total >= prev ? (total - prev) / 1024.0 / seconds : 0;
                    }
                    _lastIoBytes[p.Id] = total;
                }
            }
            catch { }
            return 0;
        }

        private Image GetAppIcon(string path, string name)
        {
            if (_iconCache.TryGetValue(name, out Image? img)) return img;
            try
            {
                if (File.Exists(path))
                {
                    using Icon? ico = Icon.ExtractAssociatedIcon(path);
                    if (ico != null)
                    {
                        Image bmp = ico.ToBitmap();
                        _iconCache[name] = bmp;
                        return bmp;
                    }
                }
            }
            catch { }
            _iconCache[name] = _defaultIcon;
            return _defaultIcon;
        }

        private static long GetNetworkBytes()
        {
            long sum = 0;
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                {
                    var stats = ni.GetIPv4Statistics();
                    sum += stats.BytesReceived + stats.BytesSent;
                }
            }
            return sum;
        }

        public void Dispose()
        {
            try { _computer.Close(); } catch { }
        }
    }
}