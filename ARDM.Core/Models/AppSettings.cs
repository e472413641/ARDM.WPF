namespace ARDM.Core.Models
{
    public class AppSettings
    {
        public string Theme { get; set; } = "Dark";
        public string FontFamily { get; set; } = "Consolas";
        public double ZoomLevel { get; set; } = 1.0;
        public int KeyLoadBatchSize { get; set; } = 500;
        public bool LoadAllKeys { get; set; }
        public double AsideWidth { get; set; } = 280;
        public string Language { get; set; } = "en-US";
        public bool CheckUpdateOnStartup { get; set; } = true;
    }
}
