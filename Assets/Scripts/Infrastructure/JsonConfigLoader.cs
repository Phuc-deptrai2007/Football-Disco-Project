using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Infrastructure
{
    public static class JsonConfigLoader
    {
        public static AppConfigData LoadAppConfig()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Data", "config.json");
            if (!File.Exists(path))
                return new AppConfigData();

            try
            {
                string raw = File.ReadAllText(path);
                var cfg = JsonUtility.FromJson<AppConfigData>(raw);
                if (cfg == null) throw new ConfigLoadException("config.json", "Parsed null object.");
                if (cfg.fixedTimeStep <= 0f || cfg.fixedTimeStep > 0.25f)
                    cfg.fixedTimeStep = 0.0166667f;
                return cfg;
            }
            catch (GameException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ConfigLoadException("config.json", ex.Message, ex);
            }
        }

        public static ArenaDatabase LoadArenas(string dataSubFolder = "Data")
        {
            string path = Path.Combine(Application.streamingAssetsPath, dataSubFolder, "arenas.json");
            if (!File.Exists(path))
                throw new ConfigLoadException("arenas.json", $"Missing file at {path}");

            try
            {
                var db = JsonUtility.FromJson<ArenaDatabase>(File.ReadAllText(path));
                if (db == null || db.arenas == null || db.arenas.Count == 0)
                    throw new ConfigLoadException("arenas.json", "Arena list is empty.");
                return db;
            }
            catch (GameException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ConfigLoadException("arenas.json", ex.Message, ex);
            }
        }

        public static BalancingDatabase LoadBalancing(string dataSubFolder = "Data")
        {
            string path = Path.Combine(Application.streamingAssetsPath, dataSubFolder, "balancing.json");
            if (!File.Exists(path))
                throw new ConfigLoadException("balancing.json", $"Missing file at {path}");

            try
            {
                var db = JsonUtility.FromJson<BalancingDatabase>(File.ReadAllText(path));
                if (db == null) throw new ConfigLoadException("balancing.json", "Null balancing database.");
                return db;
            }
            catch (GameException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new ConfigLoadException("balancing.json", ex.Message, ex);
            }
        }

        public static List<SimulationPreset> LoadPresets(string presetsSubFolder = "Presets")
        {
            var list = new List<SimulationPreset>();
            string dir = Path.Combine(Application.streamingAssetsPath, presetsSubFolder);
            if (!Directory.Exists(dir)) return list;

            string[] files = Directory.GetFiles(dir, "*.json");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                try
                {
                    var preset = JsonUtility.FromJson<SimulationPreset>(File.ReadAllText(file));
                    if (preset != null && !string.IsNullOrEmpty(preset.presetId))
                        list.Add(preset);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Preset] Bỏ qua tệp lỗi '{Path.GetFileName(file)}': {ex.Message}");
                }
            }
            return list;
        }
    }
}
