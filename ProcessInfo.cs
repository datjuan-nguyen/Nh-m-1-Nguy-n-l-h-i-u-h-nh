using System.Drawing;

namespace task
{
    public class SensorRow
    {
        public string Category { get; set; } = "";
        public string SensorName { get; set; } = "";
        public string Current { get; set; } = "";
        public string Min { get; set; } = "";
        public string Max { get; set; } = "";
        public string Average { get; set; } = "";
        public float RawValue { get; set; }
        public float MaxScale { get; set; } = 100f;
        public bool IsGroupHeader { get; set; }
    }

    public class ProcessInfo
    {
        public Image? Icon { get; set; }
        public int Pid { get; set; }
        public string Name { get; set; } = "";
        public double Cpu { get; set; }
        public double RamMB { get; set; }
        public double DiskKBs { get; set; }
        public int Threads { get; set; }
        public string Priority { get; set; } = "";
        public string Uptime { get; set; } = "";
        public string FilePath { get; set; } = "";
    }
}