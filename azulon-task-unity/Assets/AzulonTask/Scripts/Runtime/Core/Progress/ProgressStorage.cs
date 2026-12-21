using System;
using System.IO;
using UnityEngine;

namespace AzulonTask.Progress
{
    /// <summary>Where progress is kept. Swap the implementation for tests or another platform.</summary>
    public interface IProgressStorage
    {
        ProgressData Load();
        void Save(ProgressData data);
        void Delete();
    }

    /// <summary>Keeps progress in memory only. Used by tests and by "fresh start" runs.</summary>
    public sealed class MemoryProgressStorage : IProgressStorage
    {
        private string _json;

        public ProgressData Load() => string.IsNullOrEmpty(_json) ? new ProgressData() : JsonUtility.FromJson<ProgressData>(_json);
        public void Save(ProgressData data) => _json = JsonUtility.ToJson(data);
        public void Delete() => _json = null;
    }

    /// <summary>Keeps progress in a JSON file, by default in Application.persistentDataPath.</summary>
    public sealed class JsonFileProgressStorage : IProgressStorage
    {
        private readonly string _path;

        public JsonFileProgressStorage(string path = null)
        {
            _path = path ?? Path.Combine(Application.persistentDataPath, "progress.json");
        }

        public ProgressData Load()
        {
            if (!File.Exists(_path))
                return new ProgressData();

            try
            {
                return JsonUtility.FromJson<ProgressData>(File.ReadAllText(_path)) ?? new ProgressData();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Progress file is broken, starting fresh: {exception.Message}");
                return new ProgressData();
            }
        }

        public void Save(ProgressData data) => File.WriteAllText(_path, JsonUtility.ToJson(data, prettyPrint: true));

        public void Delete()
        {
            if (File.Exists(_path))
                File.Delete(_path);
        }
    }
}
