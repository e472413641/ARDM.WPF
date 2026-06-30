using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ARDM.Core.Models;
using Newtonsoft.Json;

namespace ARDM.Core.Storage
{
    public class SettingsStorageService
    {
        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore
        };

        private readonly string _basePath;

        public SettingsStorageService()
        {
            _basePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ARDM");
            Directory.CreateDirectory(_basePath);
        }

        public string BasePath => _basePath;

        private string ConnectionsPath => Path.Combine(_basePath, "connections.json");
        private string SettingsPath => Path.Combine(_basePath, "settings.json");
        private string SearchHistoryPath => Path.Combine(_basePath, "search-history.json");
        private string FormattersPath => Path.Combine(_basePath, "custom-formatters.json");

        public List<ConnectionModel> LoadConnections()
        {
            return LoadFile<List<ConnectionModel>>(ConnectionsPath) ?? new List<ConnectionModel>();
        }

        public void SaveConnections(IEnumerable<ConnectionModel> connections)
        {
            SaveFile(ConnectionsPath, connections);
        }

        public AppSettings LoadSettings()
        {
            return LoadFile<AppSettings>(SettingsPath) ?? new AppSettings();
        }

        public void SaveSettings(AppSettings settings)
        {
            SaveFile(SettingsPath, settings);
        }

        public List<string> LoadSearchHistory()
        {
            return LoadFile<List<string>>(SearchHistoryPath) ?? new List<string>();
        }

        public void SaveSearchHistory(IEnumerable<string> history)
        {
            SaveFile(SearchHistoryPath, history);
        }

        public void AddSearchHistory(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern)) return;
            var history = LoadSearchHistory();
            history.RemoveAll(h => string.Equals(h, pattern, StringComparison.OrdinalIgnoreCase));
            history.Insert(0, pattern);
            if (history.Count > 200) history.RemoveRange(200, history.Count - 200);
            SaveSearchHistory(history);
        }

        public List<CustomFormatterModel> LoadCustomFormatters()
        {
            return LoadFile<List<CustomFormatterModel>>(FormattersPath) ?? new List<CustomFormatterModel>();
        }

        public void SaveCustomFormatters(IEnumerable<CustomFormatterModel> formatters)
        {
            SaveFile(FormattersPath, formatters);
        }

        public void ClearCache()
        {
            foreach (var file in Directory.GetFiles(_basePath, "*.json"))
            {
                if (!file.EndsWith("connections.json", StringComparison.OrdinalIgnoreCase))
                    File.Delete(file);
            }
        }

        public string ExportConnectionsToAno(IEnumerable<ConnectionModel> connections)
        {
            var json = JsonConvert.SerializeObject(connections, JsonSettings);
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        }

        public List<ConnectionModel> ImportConnectionsFromAno(string anoContent)
        {
            if (string.IsNullOrWhiteSpace(anoContent)) return new List<ConnectionModel>();
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(anoContent.Trim()));
            return JsonConvert.DeserializeObject<List<ConnectionModel>>(json) ?? new List<ConnectionModel>();
        }

        private T LoadFile<T>(string path) where T : class
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path, Encoding.UTF8);
            return JsonConvert.DeserializeObject<T>(json);
        }

        private void SaveFile<T>(string path, T data)
        {
            var json = JsonConvert.SerializeObject(data, JsonSettings);
            File.WriteAllText(path, json, Encoding.UTF8);
        }
    }
}
