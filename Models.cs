using System.Collections.Generic;
using System.Drawing;
using System.Text.Json.Serialization;

namespace adbG
{
    public class CustomButton
    {
        public string Label { get; set; } = "";
        public string Command { get; set; } = "";
        public bool IsShellCommand { get; set; } = false;
        public string Tag { get; set; } = "";

        [JsonIgnore]
        public Color Color { get; set; } = Color.SteelBlue;

        public int ColorArgb
        {
            get => Color.ToArgb();
            set => Color = Color.FromArgb(value);
        }
    }

    public class AppConfig
    {
        public string LastIp { get; set; } = "192.168.1.";
        public string LastPort { get; set; } = "5555";
        public string AdbPath { get; set; } = "adb";
        public List<string> History { get; set; } = new();
        public List<CustomButton> CustomButtons { get; set; } = new();
    }
}
