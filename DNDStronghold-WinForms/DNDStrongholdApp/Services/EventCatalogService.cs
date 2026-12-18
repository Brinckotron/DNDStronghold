using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services
{
    public class EventCatalogService
    {
        private static EventCatalogService? _instance;
        private EventCatalog _catalog = new EventCatalog();
        private string _jsonPath = string.Empty;

        public static JsonSerializerOptions JsonOptions { get; } = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        private EventCatalogService()
        {
            Reload();
        }

        public static EventCatalogService GetInstance()
        {
            _instance ??= new EventCatalogService();
            return _instance;
        }

        public string GetJsonPath() => _jsonPath;

        public EventCatalog GetCatalog()
        {
            Reload();
            return _catalog;
        }

        public EventDefinition? Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            Reload();
            return _catalog.Events.Find(t => t.Id == id);
        }

        public void Reload()
        {
            _jsonPath = ResolveEditableJsonPath();
            if (string.IsNullOrEmpty(_jsonPath) || !File.Exists(_jsonPath))
            {
                _catalog = new EventCatalog();
                return;
            }

            try
            {
                string json = File.ReadAllText(_jsonPath);
                var catalog = JsonSerializer.Deserialize<EventCatalog>(json, JsonOptions) ?? new EventCatalog();
                catalog.Events ??= new List<EventDefinition>();
                catalog.WeeklyChancePercent = Math.Clamp(catalog.WeeklyChancePercent, 0, 100);
                foreach (var ev in catalog.Events)
                    ev.Normalize();
                _catalog = catalog;
            }
            catch
            {
                _catalog = new EventCatalog();
            }
        }

        public void Save(EventCatalog catalog)
        {
            catalog ??= new EventCatalog();
            catalog.Events ??= new List<EventDefinition>();
            catalog.WeeklyChancePercent = Math.Clamp(catalog.WeeklyChancePercent, 0, 100);
            foreach (var ev in catalog.Events)
                ev.Normalize();

            string editable = ResolveEditableJsonPath();
            WriteCatalog(editable, catalog);

            string output = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "EventData.json");
            if (!PathsEqual(editable, output))
                WriteCatalog(output, catalog);

            _jsonPath = editable;
            _catalog = catalog;
        }

        private static void WriteCatalog(string path, EventCatalog catalog)
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            File.WriteAllText(path, JsonSerializer.Serialize(catalog, JsonOptions));
        }

        private static bool PathsEqual(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static string ResolveEditableJsonPath()
        {
            foreach (var path in CandidatePaths())
            {
                if (File.Exists(path) && !IsOutputCopy(path))
                    return path;
            }

            foreach (var path in CandidatePaths())
            {
                if (File.Exists(path))
                    return path;
            }

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "EventData.json");
        }

        private static bool IsOutputCopy(string path)
        {
            string full = Path.GetFullPath(path);
            return full.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || full.Contains("/bin/", StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerable<string> CandidatePaths()
        {
            var paths = new List<string>();
            string? dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                paths.Add(Path.Combine(dir, "Data", "EventData.json"));
                dir = Directory.GetParent(dir)?.FullName;
            }
            paths.Add(Path.Combine(Directory.GetCurrentDirectory(), "Data", "EventData.json"));
            paths.Add(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "Data", "EventData.json"));
            return paths.Distinct(StringComparer.OrdinalIgnoreCase);
        }
    }
}
