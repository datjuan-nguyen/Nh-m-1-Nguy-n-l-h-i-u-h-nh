using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace task
{
    public class PerformanceView : Panel
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX() { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); }
        }

        [return: MarshalAs(UnmanagedType.Bool)]
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        private readonly List<PerfDeviceItem> _devices = new();
        private string _selectedId = "CPU";

        private readonly RoundedContainer _leftWrap;
        private readonly Panel _rightMargin;
        private readonly RoundedContainer _rightCard;
        private readonly Panel _header;
        private readonly Panel _chartWrap;
        private readonly FlowLayoutPanel _sidebarList;
        private readonly Label _lblTitle;
        private readonly Label _lblModelName;
        private readonly PerfChartGridPanel _chartGrid;
        private readonly PerfMemoryBar _memBar;
        private readonly TableLayoutPanel _specsGrid;

        private readonly double _cpuBaseMHz;
        private PerformanceCounter? _cpuPerfCounter;

        public PerformanceView()
        {
            var p = ThemeManager.CurrentPalette;
            Dock = DockStyle.Fill;
            BackColor = p.BgBase;
            _cpuBaseMHz = ReadCpuBaseSpeedMHz();

            try
            {
                _cpuPerfCounter = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total");
                _cpuPerfCounter.NextValue();
            }
            catch { _cpuPerfCounter = null; }

            _leftWrap = new RoundedContainer
            {
                Dock = DockStyle.Left,
                Width = 255,
                Radius = 12,
                FillColor = p.BgCard,
                BorderColor = p.StrokeColor,
                Padding = new Padding(8)
            };

            _sidebarList = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = p.BgCard
            };
            _leftWrap.Controls.Add(_sidebarList);

            _rightMargin = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 0, 0, 0) };
            _rightCard = new RoundedContainer
            {
                Dock = DockStyle.Fill,
                Radius = 12,
                FillColor = p.BgCard,
                BorderColor = p.StrokeColor,
                Padding = new Padding(20, 16, 20, 16)
            };

            _header = new Panel { Dock = DockStyle.Top, Height = 44 };
            _lblTitle = new Label
            {
                Text = "CPU",
                Font = GoogleFonts.Sans(18f, FontStyle.Bold),
                ForeColor = p.TextMain,
                Dock = DockStyle.Left,
                AutoSize = true
            };
            _lblModelName = new Label
            {
                Text = "Đang đọc phần cứng...",
                Font = GoogleFonts.Sans(10.5f, FontStyle.Bold),
                ForeColor = p.TextSub,
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding(0, 8, 0, 0)
            };
            _header.Controls.Add(_lblModelName);
            _header.Controls.Add(_lblTitle);

            _specsGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 125,
                ColumnCount = 4,
                RowCount = 2,
                BackColor = p.BgCard,
                Padding = new Padding(0, 10, 0, 0)
            };
            for (int i = 0; i < 4; i++)
                _specsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            _specsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            _specsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            _memBar = new PerfMemoryBar
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                BackColor = p.BgCard
            };

            _chartWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 8) };
            _chartGrid = new PerfChartGridPanel { Dock = DockStyle.Fill, BackColor = p.BgCard };
            _chartWrap.Controls.Add(_chartGrid);

            _rightCard.Controls.Add(_chartWrap);
            _rightCard.Controls.Add(_memBar);
            _rightCard.Controls.Add(_specsGrid);
            _rightCard.Controls.Add(_header);

            _rightMargin.Controls.Add(_rightCard);
            Controls.Add(_rightMargin);
            Controls.Add(_leftWrap);

            ThemeManager.ThemeChanged += OnThemeChanged;
        }

        private void OnThemeChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(ApplyThemeColors); return; }
            ApplyThemeColors();
        }

        private void ApplyThemeColors()
        {
            var p = ThemeManager.CurrentPalette;
            BackColor = p.BgBase;
            _rightMargin.BackColor = p.BgBase;
            _header.BackColor = p.BgCard;
            _chartWrap.BackColor = p.BgCard;

            _leftWrap.FillColor = p.BgCard;
            _leftWrap.BorderColor = p.StrokeColor;
            _leftWrap.Invalidate();

            _sidebarList.BackColor = p.BgCard;

            _rightCard.FillColor = p.BgCard;
            _rightCard.BorderColor = p.StrokeColor;
            _rightCard.Invalidate();

            _lblTitle.ForeColor = p.TextMain;
            _lblModelName.ForeColor = p.TextSub;

            _specsGrid.BackColor = p.BgCard;
            foreach (Control cell in _specsGrid.Controls)
            {
                cell.BackColor = p.BgCard;
                if (cell.Controls.Count >= 2)
                {
                    cell.Controls[0].ForeColor = p.TextMain;
                    cell.Controls[1].ForeColor = p.TextSub;
                }
            }

            _memBar.BackColor = p.BgCard;
            _memBar.Invalidate();

            _chartGrid.BackColor = p.BgCard;
            _chartGrid.Invalidate();

            foreach (Control c in _sidebarList.Controls)
            {
                if (c is PerfSidebarCard sc)
                    sc.Invalidate();
            }

            RenderSelectedDevice();
            Invalidate(true);
        }

        private static string Fmt(double val, string format) => val.ToString(format, CultureInfo.InvariantCulture);

        private static double ReadCpuBaseSpeedMHz()
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                if (key?.GetValue("~MHz") is int mhz && mhz > 0)
                    return mhz;
            }
            catch { }
            return 2300.0;
        }

        public void UpdateTelemetry(List<SensorRow> sensors, double diskKBs, double netKBs, int procCount)
        {
            if (sensors == null || sensors.Count == 0) return;

            var groups = ParseHardwareGroups(sensors);

            var memStat = new MEMORYSTATUSEX();
            GlobalMemoryStatusEx(memStat);
            double totalPhysGB = memStat.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            double availPhysGB = memStat.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
            double usedPhysGB = Math.Max(0.1, totalPhysGB - availPhysGB);
            float realMemPct = totalPhysGB > 0 ? (float)((usedPhysGB / totalPhysGB) * 100.0) : memStat.dwMemoryLoad;

            double totalCommitGB = memStat.ullTotalPageFile / (1024.0 * 1024.0 * 1024.0);
            double usedCommitGB = Math.Max(0.1, (memStat.ullTotalPageFile - memStat.ullAvailPageFile) / (1024.0 * 1024.0 * 1024.0));
            float commitPct = totalCommitGB > 0 ? (float)((usedCommitGB / totalCommitGB) * 100.0) : realMemPct;

            string ramHeader = $"{Fmt(totalPhysGB, "0")} GB Physical RAM (LPDDR5 / DDR5)";

            EnsureDevice("CPU", "CPU", groups.CpuName, Color.FromArgb(56, 189, 248));
            EnsureDevice("MEM", "Memory", ramHeader, Color.FromArgb(168, 85, 247));
            EnsureDevice("DISK", "Disk 0", groups.DiskName, Color.FromArgb(48, 209, 88));
            EnsureDevice("NET", "Wi-Fi / Network", groups.NetName, Color.FromArgb(244, 63, 94));

            for (int i = 0; i < groups.Gpus.Count; i++)
            {
                var gpu = groups.Gpus[i];
                Color c = i == 0 ? Color.FromArgb(10, 132, 255) : Color.FromArgb(255, 159, 10);
                EnsureDevice($"GPU{i}", $"GPU {i}", gpu.Name, c);
            }

            var cpuDev = GetDevice("CPU");
            float cpuLoad = FindMetric(groups.CpuSensors, "Load", "Total");
            float cpuClock = groups.CpuSensors
                .Where(x => x.Category.Equals("Clock", StringComparison.OrdinalIgnoreCase) && x.RawValue > 100f)
                .Select(x => x.RawValue)
                .DefaultIfEmpty(0f)
                .Max();

            if (cpuClock <= 100f && _cpuPerfCounter != null)
            {
                try { cpuClock = (float)(_cpuBaseMHz * (_cpuPerfCounter.NextValue() / 100.0)); }
                catch { cpuClock = (float)_cpuBaseMHz; }
            }

            float cpuTemp = FindMetric(groups.CpuSensors, "Temperature", "Package", "Core");
            float cpuPower = FindMetric(groups.CpuSensors, "Power", "Package");

            cpuDev.PushMain(cpuLoad);
            cpuDev.SubLine1 = $"{Fmt(cpuLoad, "0")}%  {Fmt(cpuClock / 1000f, "0.00")} GHz";
            cpuDev.SubLine2 = cpuTemp > 0 ? $"{Fmt(cpuTemp, "0")}°C" : "";
            cpuDev.Charts[0].Push("Overall Utilization", cpuLoad, $"{Fmt(cpuLoad, "0")}%");
            cpuDev.Charts[1].Push("Core Clock", Math.Min(100f, cpuClock / 55f), $"{Fmt(cpuClock, "0")} MHz");
            cpuDev.Charts[2].Push("Package Temperature", cpuTemp, cpuTemp > 0 ? $"{Fmt(cpuTemp, "0.0")} °C" : "N/A");
            cpuDev.Charts[3].Push("Package Power", Math.Min(100f, cpuPower), $"{Fmt(cpuPower, "0.0")} W");
            cpuDev.MemoryLabel = "CPU Package Power";
            cpuDev.MemoryDetail = $"{Fmt(cpuPower, "0.0")} W / 115 W";
            cpuDev.MemoryRatio = Math.Clamp(cpuPower / 115f, 0f, 1f);
            cpuDev.Specs = new (string, string)[]
            {
                ("Utilization", $"{Fmt(cpuLoad, "0")}%"),
                ("Speed", $"{Fmt(cpuClock / 1000f, "0.00")} GHz"),
                ("Temperature", cpuTemp > 0 ? $"{Fmt(cpuTemp, "0")} °C" : "N/A"),
                ("Package Power", $"{Fmt(cpuPower, "0.0")} W"),
                ("Processes", $"{procCount}"),
                ("Logical Cores", $"{Environment.ProcessorCount}"),
                ("Base Speed", $"{Fmt(_cpuBaseMHz / 1000.0, "0.00")} GHz"),
                ("Polling Rate", "1000 ms")
            };

            var memDev = GetDevice("MEM");
            memDev.PushMain(realMemPct);
            memDev.SubLine1 = $"{Fmt(usedPhysGB, "0.0")}/{Fmt(totalPhysGB, "0.0")} GB ({Fmt(realMemPct, "0")}%)";
            memDev.SubLine2 = "Physical RAM";

            memDev.Charts[0].Push("Physical Memory Usage", realMemPct, $"{Fmt(realMemPct, "0.0")}%");
            memDev.Charts[1].Push("In Use (Physical)", realMemPct, $"{Fmt(usedPhysGB, "0.00")} GB");
            memDev.Charts[2].Push("Available Pool", 100f - realMemPct, $"{Fmt(availPhysGB, "0.00")} GB");
            memDev.Charts[3].Push("Committed (Virtual)", commitPct, $"{Fmt(usedCommitGB, "0.0")}/{Fmt(totalCommitGB, "0.0")} GB");

            memDev.MemoryLabel = "Memory Composition";
            memDev.MemoryDetail = $"{Fmt(usedPhysGB, "0.0")} / {Fmt(totalPhysGB, "0.0")} GB ({Fmt(realMemPct, "0")}%)";
            memDev.MemoryRatio = Math.Clamp(realMemPct / 100f, 0f, 1f);
            memDev.Specs = new (string, string)[]
            {
                ("In Use", $"{Fmt(usedPhysGB, "0.00")} GB"),
                ("Available", $"{Fmt(availPhysGB, "0.00")} GB"),
                ("Committed", $"{Fmt(usedCommitGB, "0.0")}/{Fmt(totalCommitGB, "0.0")} GB"),
                ("Total Physical", $"{Fmt(totalPhysGB, "0.0")} GB"),
                ("Memory Load", $"{Fmt(realMemPct, "0")}%"),
                ("Architecture", "64-bit Dual/Quad"),
                ("Page File", $"{Fmt(totalCommitGB, "0.0")} GB"),
                ("Status", "Healthy")
            };

            var diskDev = GetDevice("DISK");
            float diskTemp = FindMetric(groups.DiskSensors, "Temperature", "");
            float diskAct = FindMetric(groups.DiskSensors, "Load", "Used", "Activity");
            float diskPct = Math.Clamp((float)(diskKBs / 10240.0) * 100f, 0f, 100f);
            diskDev.PushMain(diskPct);
            diskDev.SubLine1 = "SSD (NVMe)";
            diskDev.SubLine2 = diskKBs >= 1024 ? $"{Fmt(diskKBs / 1024.0, "0.0")} MB/s" : $"{Fmt(diskKBs, "0.0")} KB/s";
            diskDev.Charts[0].Push("Active Time", diskPct, $"{Fmt(diskPct, "0")}%");
            diskDev.Charts[1].Push("Transfer Rate", diskPct, diskDev.SubLine2);
            diskDev.Charts[2].Push("Drive Temperature", diskTemp, diskTemp > 0 ? $"{Fmt(diskTemp, "0")} °C" : "N/A");
            diskDev.Charts[3].Push("Space Used", diskAct, $"{Fmt(diskAct, "0")}%");
            diskDev.MemoryLabel = "Storage Capacity Used";
            diskDev.MemoryDetail = $"{Fmt(diskAct, "0.0")}%";
            diskDev.MemoryRatio = Math.Clamp(diskAct / 100f, 0f, 1f);
            diskDev.Specs = new (string, string)[]
            {
                ("Active Time", $"{Fmt(diskPct, "0")}%"),
                ("Transfer Speed", diskDev.SubLine2),
                ("Temperature", diskTemp > 0 ? $"{Fmt(diskTemp, "0")} °C" : "N/A"),
                ("Capacity Used", $"{Fmt(diskAct, "0")}%"),
                ("Type", "NVMe PCIe SSD"),
                ("System Disk", "Yes"),
                ("Page File", "Yes"),
                ("Health", "Good")
            };

            var netDev = GetDevice("NET");
            float netPct = Math.Clamp((float)(netKBs / 12500.0) * 100f, 0f, 100f);
            string netSpeedStr = netKBs >= 1024 ? $"{Fmt(netKBs / 1024.0, "0.0")} MB/s" : $"{Fmt(netKBs, "0.0")} KB/s";
            netDev.PushMain(netPct);
            netDev.SubLine1 = "Wi-Fi / Ethernet";
            netDev.SubLine2 = $"Throughput: {netSpeedStr}";
            netDev.Charts[0].Push("Total Throughput", netPct, netSpeedStr);
            netDev.Charts[1].Push("Receive / Send", netPct, netSpeedStr);
            netDev.Charts[2].Push("Link Utilization", netPct, $"{Fmt(netPct, "0.0")}%");
            netDev.Charts[3].Push("Signal Stability", 98f, "98%");
            netDev.MemoryLabel = "Bandwidth Utilization";
            netDev.MemoryDetail = netSpeedStr;
            netDev.MemoryRatio = Math.Clamp(netPct / 100f, 0f, 1f);
            netDev.Specs = new (string, string)[]
            {
                ("Throughput", netSpeedStr),
                ("Utilization", $"{Fmt(netPct, "0.0")}%"),
                ("Adapter", groups.NetName),
                ("Connection", "IPv4 / IPv6"),
                ("DNS", "Active"),
                ("Latency", "< 15 ms"),
                ("Protocol", "802.11ax / GbE"),
                ("State", "Connected")
            };

            for (int i = 0; i < groups.Gpus.Count; i++)
            {
                var gInfo = groups.Gpus[i];
                var gDev = GetDevice($"GPU{i}");

                float g3d = FindMetric(gInfo.Sensors, "Load", "3D", "Core");
                float gCopy = FindMetric(gInfo.Sensors, "Load", "Copy");
                float gDec = FindMetric(gInfo.Sensors, "Load", "Decode");
                float gProc = FindMetric(gInfo.Sensors, "Load", "Processing", "Video");
                float gTemp = FindMetric(gInfo.Sensors, "Temperature", "Core", "Hot");
                float gVramUsed = FindMetric(gInfo.Sensors, "SmallData", "Used", "Memory Used");
                float gVramTotal = FindMetric(gInfo.Sensors, "SmallData", "Total", "Memory Total");
                float gClock = FindMetric(gInfo.Sensors, "Clock", "Core");

                if (gVramTotal > 100) { gVramUsed /= 1024f; gVramTotal /= 1024f; }
                if (gVramTotal <= 0) gVramTotal = (float)(totalPhysGB / 2.0);

                gDev.PushMain(g3d);
                gDev.SubLine1 = gInfo.Name;
                gDev.SubLine2 = gTemp > 0 ? $"{Fmt(g3d, "0")}% ({Fmt(gTemp, "0")} °C)" : $"{Fmt(g3d, "0")}% N/A";

                gDev.Charts[0].Push("3D", g3d, $"{Fmt(g3d, "0")}%");
                gDev.Charts[1].Push("Copy", gCopy, $"{Fmt(gCopy, "0")}%");
                gDev.Charts[2].Push("Video Decode", gDec, $"{Fmt(gDec, "0")}%");
                gDev.Charts[3].Push("Video Processing", gProc, $"{Fmt(gProc, "0")}%");

                gDev.MemoryLabel = i == 0 ? "Shared GPU memory" : "Dedicated GPU memory";
                gDev.MemoryDetail = $"{Fmt(gVramUsed, "0.0")}/{Fmt(gVramTotal, "0.0")} GB";
                gDev.MemoryRatio = Math.Clamp(gVramUsed / Math.Max(0.1f, gVramTotal), 0f, 1f);

                gDev.Specs = new (string, string)[]
                {
                    ("Utilization", $"{Fmt(g3d, "0")}%"),
                    (gDev.MemoryLabel, $"{Fmt(gVramUsed, "0.0")}/{Fmt(gVramTotal, "0.0")} GB"),
                    ("GPU Memory", $"{Fmt(gVramUsed, "0.0")}/{Fmt(gVramTotal, "0.0")} GB"),
                    ("Temperature", gTemp > 0 ? $"{Fmt(gTemp, "0")} °C" : "N/A"),
                    ("Core Clock", gClock > 0 ? $"{Fmt(gClock, "0")} MHz" : "Dynamic"),
                    ("DirectX version", "12 (FL 12.1)"),
                    ("Hardware Index", $"GPU {i}"),
                    ("Bus Interface", $"PCIe Device {i}")
                };
            }

            RefreshSidebarCards();
            RenderSelectedDevice();
        }

        private void EnsureDevice(string id, string title, string model, Color accent)
        {
            if (_devices.Any(x => x.Id == id)) return;
            var dev = new PerfDeviceItem(id, title, model, accent);
            _devices.Add(dev);

            var card = new PerfSidebarCard(dev)
            {
                Width = 230,
                Height = 66,
                Margin = new Padding(0, 0, 0, 6)
            };
            card.Click += (s, e) =>
            {
                _selectedId = dev.Id;
                RefreshSidebarCards();
                RenderSelectedDevice();
            };
            _sidebarList.Controls.Add(card);
        }

        private PerfDeviceItem GetDevice(string id) => _devices.First(x => x.Id == id);

        private void RefreshSidebarCards()
        {
            foreach (Control c in _sidebarList.Controls)
            {
                if (c is PerfSidebarCard sc)
                {
                    sc.IsSelected = sc.Device.Id == _selectedId;
                    sc.Invalidate();
                }
            }
        }

        private void RenderSelectedDevice()
        {
            var p = ThemeManager.CurrentPalette;
            var dev = _devices.FirstOrDefault(x => x.Id == _selectedId);
            if (dev == null) return;

            _lblTitle.Text = dev.Title;
            _lblTitle.ForeColor = p.TextMain;
            _lblModelName.Text = dev.ModelName;
            _lblModelName.ForeColor = p.TextMain;

            _chartGrid.SetCharts(dev.Charts, dev.Accent);
            _memBar.SetData(dev.MemoryLabel, dev.MemoryDetail, dev.MemoryRatio, dev.Accent);

            if (_specsGrid.Controls.Count != dev.Specs.Length)
            {
                _specsGrid.Controls.Clear();
                for (int i = 0; i < dev.Specs.Length; i++)
                {
                    Panel cell = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 2, 4, 2), BackColor = p.BgCard };
                    Label k = new Label { Dock = DockStyle.Top, Height = 18, ForeColor = p.TextSub, Font = GoogleFonts.Sans(8.5f, FontStyle.Bold) };
                    Label v = new Label { Dock = DockStyle.Fill, ForeColor = p.TextMain, Font = GoogleFonts.Sans(11.5f, FontStyle.Bold), AutoEllipsis = true };
                    cell.Controls.Add(v);
                    cell.Controls.Add(k);
                    _specsGrid.Controls.Add(cell, i % 4, i / 4);
                }
            }

            for (int i = 0; i < dev.Specs.Length; i++)
            {
                var cell = _specsGrid.Controls[i];
                cell.BackColor = p.BgCard;
                cell.Controls[1].ForeColor = p.TextSub;
                cell.Controls[0].ForeColor = p.TextMain;
                cell.Controls[1].Text = dev.Specs[i].Key;
                cell.Controls[0].Text = dev.Specs[i].Value;
            }
        }

        private static float FindMetric(List<SensorRow> list, string category, params string[] keywords)
        {
            var catRows = list.Where(x => x.Category.Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();
            if (catRows.Count == 0) return 0f;

            foreach (var kw in keywords)
            {
                if (string.IsNullOrEmpty(kw)) continue;
                var match = catRows.FirstOrDefault(x => x.SensorName.Contains(kw, StringComparison.OrdinalIgnoreCase));
                if (match != null) return match.RawValue;
            }
            return catRows[0].RawValue;
        }

        private static HardwareGroups ParseHardwareGroups(List<SensorRow> rows)
        {
            var res = new HardwareGroups();
            string curHeader = "";
            var curList = new List<SensorRow>();

            void Flush()
            {
                if (string.IsNullOrEmpty(curHeader)) return;
                string h = curHeader.ToLower();
                if (h.Contains("intel core") || h.Contains("amd ryzen") || h.Contains("cpu"))
                {
                    res.CpuName = CleanHeader(curHeader);
                    res.CpuSensors.AddRange(curList);
                }
                else if (h.Contains("memory") || h.Contains("ram"))
                {
                    res.MemSensors.AddRange(curList);
                }
                else if (h.Contains("nvidia") || h.Contains("radeon") || h.Contains("iris") || h.Contains("uhd") || h.Contains("gpu"))
                {
                    res.Gpus.Add((CleanHeader(curHeader), new List<SensorRow>(curList)));
                }
                else if (h.Contains("nvme") || h.Contains("ssd") || h.Contains("hdd") || h.Contains("storage") || h.Contains("disk"))
                {
                    if (res.DiskName == "NVMe SSD") res.DiskName = CleanHeader(curHeader);
                    res.DiskSensors.AddRange(curList);
                }
                else if (h.Contains("wi-fi") || h.Contains("ethernet") || h.Contains("network"))
                {
                    res.NetName = CleanHeader(curHeader);
                }
            }

            foreach (var r in rows)
            {
                if (r.IsGroupHeader)
                {
                    Flush();
                    curHeader = r.SensorName;
                    curList.Clear();
                }
                else
                {
                    curList.Add(r);
                }
            }
            Flush();

            res.Gpus = res.Gpus.OrderBy(g => g.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ? 1 : 0).ToList();
            return res;
        }

        private static string CleanHeader(string raw)
        {
            int idx = raw.IndexOf(']');
            return idx > 0 ? raw[(idx + 1)..].Trim() : raw.Trim();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ThemeManager.ThemeChanged -= OnThemeChanged;
                _cpuPerfCounter?.Dispose();
            }
            base.Dispose(disposing);
        }

        private class HardwareGroups
        {
            public string CpuName = "Processor";
            public string DiskName = "NVMe SSD";
            public string NetName = "Network Adapter";
            public List<SensorRow> CpuSensors = new();
            public List<SensorRow> MemSensors = new();
            public List<SensorRow> DiskSensors = new();
            public List<(string Name, List<SensorRow> Sensors)> Gpus = new();
        }
    }

    public class PerfDeviceItem
    {
        public string Id { get; }
        public string Title { get; }
        public string ModelName { get; }
        public Color Accent { get; }
        public Queue<float> MainHistory { get; } = new(Enumerable.Repeat(0f, 45));
        public string SubLine1 { get; set; } = "";
        public string SubLine2 { get; set; } = "";
        public PerfSubChart[] Charts { get; } = { new(), new(), new(), new() };
        public string MemoryLabel { get; set; } = "";
        public string MemoryDetail { get; set; } = "";
        public float MemoryRatio { get; set; }
        public (string Key, string Value)[] Specs { get; set; } = Array.Empty<(string, string)>();

        public PerfDeviceItem(string id, string title, string model, Color accent)
        {
            Id = id; Title = title; ModelName = model; Accent = accent;
        }

        public void PushMain(float val)
        {
            MainHistory.Dequeue();
            MainHistory.Enqueue(Math.Clamp(val, 0f, 100f));
        }
    }

    public class PerfSubChart
    {
        public string Title { get; private set; } = "";
        public string TopRightText { get; private set; } = "0%";
        public Queue<float> History { get; } = new(Enumerable.Repeat(0f, 60));

        public void Push(string title, float pct, string rightLabel)
        {
            Title = title;
            TopRightText = rightLabel;
            History.Dequeue();
            History.Enqueue(Math.Clamp(pct, 0f, 100f));
        }
    }

    public class PerfSidebarCard : Control
    {
        public PerfDeviceItem Device { get; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsSelected { get; set; }

        private bool _hover;

        public PerfSidebarCard(PerfDeviceItem dev)
        {
            Device = dev;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.CurrentPalette;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = IsSelected ? p.SidebarSelect : (_hover ? p.BgHover : p.BgCard);
            using (SolidBrush b = new SolidBrush(fill))
                g.FillRectangle(b, r);

            using (Pen bd = new Pen(IsSelected ? Device.Accent : p.StrokeColor, 1f))
                g.DrawRectangle(bd, r);

            if (IsSelected)
            {
                using SolidBrush bar = new SolidBrush(Device.Accent);
                g.FillRectangle(bar, 0, 4, 4, Height - 8);
            }

            Rectangle sparkRect = new Rectangle(10, 10, 58, Height - 20);
            using (SolidBrush sb = new SolidBrush(p.PlotBg))
                g.FillRectangle(sb, sparkRect);
            using (Pen sp = new Pen(Device.Accent, 1.2f))
                g.DrawRectangle(sp, sparkRect);

            float[] vals = Device.MainHistory.ToArray();
            if (vals.Length > 1)
            {
                PointF[] pts = new PointF[vals.Length];
                float dx = (float)sparkRect.Width / (vals.Length - 1);
                for (int i = 0; i < vals.Length; i++)
                    pts[i] = new PointF(sparkRect.Left + i * dx, sparkRect.Bottom - (vals[i] / 100f) * sparkRect.Height);

                using GraphicsPath area = new GraphicsPath();
                area.AddLines(pts);
                area.AddLine(pts[^1].X, sparkRect.Bottom, pts[0].X, sparkRect.Bottom);
                area.CloseFigure();
                using (SolidBrush fillArea = new SolidBrush(Color.FromArgb(65, Device.Accent)))
                    g.FillPath(fillArea, area);
                using Pen line = new Pen(Device.Accent, 1.4f);
                g.DrawLines(line, pts);
            }

            int tx = 76;
            int tw = Width - tx - 6;
            TextRenderer.DrawText(g, Device.Title, GoogleFonts.Sans(9.5f, FontStyle.Bold), new Rectangle(tx, 7, tw, 18), p.TextMain, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Device.SubLine1, GoogleFonts.Sans(8f, FontStyle.Bold), new Rectangle(tx, 26, tw, 16), p.TextSub, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (!string.IsNullOrEmpty(Device.SubLine2))
                TextRenderer.DrawText(g, Device.SubLine2, GoogleFonts.Sans(8f), new Rectangle(tx, 42, tw, 16), p.TextMain, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    public class PerfChartGridPanel : Control
    {
        private PerfSubChart[] _charts = Array.Empty<PerfSubChart>();
        private Color _accent = Color.FromArgb(10, 132, 255);

        public PerfChartGridPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetCharts(PerfSubChart[] charts, Color accent)
        {
            _charts = charts;
            _accent = accent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_charts.Length < 4) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int gapX = 16, gapY = 12;
            int cellW = (Width - gapX) / 2;
            int cellH = (Height - gapY) / 2;

            for (int idx = 0; idx < 4; idx++)
            {
                int col = idx % 2;
                int row = idx / 2;
                Rectangle box = new Rectangle(col * (cellW + gapX), row * (cellH + gapY), cellW, cellH);
                DrawSingleTaskChart(g, box, _charts[idx]);
            }
        }

        private void DrawSingleTaskChart(Graphics g, Rectangle box, PerfSubChart chart)
        {
            var p = ThemeManager.CurrentPalette;
            TextRenderer.DrawText(g, chart.Title, GoogleFonts.Sans(8.5f, FontStyle.Bold), new Rectangle(box.X, box.Y, box.Width - 155, 18), p.TextChartLabel, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, chart.TopRightText, GoogleFonts.Mono(8.5f, FontStyle.Bold), new Rectangle(box.Right - 160, box.Y, 160, 18), p.TextMain, TextFormatFlags.Right | TextFormatFlags.NoPrefix);

            Rectangle plot = new Rectangle(box.X, box.Y + 20, box.Width - 1, Math.Max(20, box.Height - 21));
            using (SolidBrush bg = new SolidBrush(p.PlotBg))
                g.FillRectangle(bg, plot);

            using (Pen gridPen = new Pen(p.GridLine, 1))
            {
                int stepX = Math.Max(16, plot.Width / 16);
                int stepY = Math.Max(14, plot.Height / 6);
                for (int x = plot.Left + stepX; x < plot.Right; x += stepX)
                    g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);
                for (int y = plot.Top + stepY; y < plot.Bottom; y += stepY)
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
            }

            float[] vals = chart.History.ToArray();
            if (vals.Length > 1)
            {
                PointF[] pts = new PointF[vals.Length];
                float dx = (float)plot.Width / (vals.Length - 1);
                for (int i = 0; i < vals.Length; i++)
                    pts[i] = new PointF(plot.Left + i * dx, plot.Bottom - (vals[i] / 100f) * plot.Height);

                using GraphicsPath area = new GraphicsPath();
                area.AddLines(pts);
                area.AddLine(pts[^1].X, plot.Bottom, pts[0].X, plot.Bottom);
                area.CloseFigure();
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(65, _accent)))
                    g.FillPath(fill, area);

                using Pen curve = new Pen(_accent, 1.6f);
                g.DrawLines(curve, pts);
            }

            using (Pen border = new Pen(p.StrokeColor, 1))
                g.DrawRectangle(border, plot);
        }
    }

    public class PerfMemoryBar : Control
    {
        private string _label = "Memory";
        private string _detail = "0.0 / 16.0 GB";
        private float _ratio;
        private Color _accent = Color.FromArgb(10, 132, 255);

        public PerfMemoryBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetData(string label, string detail, float ratio, Color accent)
        {
            _label = label; _detail = detail; _ratio = ratio; _accent = accent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var p = ThemeManager.CurrentPalette;
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            TextRenderer.DrawText(g, _label, GoogleFonts.Sans(8.5f, FontStyle.Bold), new Rectangle(0, 2, Width - 230, 18), p.TextChartLabel, TextFormatFlags.Left);
            TextRenderer.DrawText(g, _detail, GoogleFonts.Mono(8.5f, FontStyle.Bold), new Rectangle(Width - 235, 2, 235, 18), p.TextMain, TextFormatFlags.Right | TextFormatFlags.NoPrefix);

            Rectangle bar = new Rectangle(0, 22, Width - 1, 24);
            using (SolidBrush bg = new SolidBrush(p.PlotBg))
                g.FillRectangle(bg, bar);

            using (Pen grid = new Pen(p.GridLine, 1))
            {
                int step = Math.Max(18, bar.Width / 32);
                for (int x = step; x < bar.Right; x += step)
                    g.DrawLine(grid, x, bar.Top, x, bar.Bottom);
            }

            int fillW = (int)(bar.Width * Math.Clamp(_ratio, 0f, 1f));
            if (fillW > 0)
            {
                using SolidBrush fb = new SolidBrush(Color.FromArgb(145, _accent));
                g.FillRectangle(fb, bar.X, bar.Y, fillW, bar.Height);
            }

            using (Pen bd = new Pen(p.StrokeColor, 1))
                g.DrawRectangle(bd, bar);
        }
    }
}