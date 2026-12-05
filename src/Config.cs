using System;
using System.IO;
using System.Web.Script.Serialization;

namespace PixelBoardDesktop
{
    public class AppConfig
    {
        public string VoiceMode { get; set; }           // "Multilingual" or "Offline"
        public string VoiceLanguage { get; set; }       // BCP-47 tag e.g. "en-US", "hi-IN", "mr-IN"
        public bool AutoInsertIntoApp { get; set; }
        public bool RamblerCleanupEnabled { get; set; }
        public string OptionalGeminiKey { get; set; }   // Completely optional
        public bool CertificatePromptShown { get; set; }

        public AppConfig()
        {
            VoiceMode = "Multilingual";
            VoiceLanguage = "en-US";
            AutoInsertIntoApp = true;
            RamblerCleanupEnabled = true;
            OptionalGeminiKey = "";
            CertificatePromptShown = false;
        }

        private static string ConfigDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "PixelBoardDesktop"
                );
            }
        }

        private static string ConfigPath
        {
            get { return Path.Combine(ConfigDir, "config.json"); }
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    AppConfig cfg = ser.Deserialize<AppConfig>(json);
                    if (cfg != null)
                    {
                        if (string.IsNullOrEmpty(cfg.VoiceMode)) cfg.VoiceMode = "Multilingual";
                        if (string.IsNullOrEmpty(cfg.VoiceLanguage)) cfg.VoiceLanguage = "en-US";
                        if (cfg.OptionalGeminiKey == null) cfg.OptionalGeminiKey = "";
                        return cfg;
                    }
                }
            }
            catch
            {
            }
            return new AppConfig();
        }

        public void Save()
        {
            try
            {
                if (!Directory.Exists(ConfigDir))
                {
                    Directory.CreateDirectory(ConfigDir);
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                File.WriteAllText(ConfigPath, ser.Serialize(this));
            }
            catch
            {
            }
        }
    }
}
