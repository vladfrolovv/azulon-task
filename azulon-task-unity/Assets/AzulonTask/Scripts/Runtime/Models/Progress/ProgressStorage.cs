using System;
using System.IO;
using UnityEngine;

namespace AzulonTask.Progress
{
    public interface IProgressStorage
    {
        ProgressModel Load();
        void Save(ProgressModel data);
        void Delete();
    }

    public sealed class MemoryProgressStorage : IProgressStorage
    {
        private string _json;

        public ProgressModel Load() => string.IsNullOrEmpty(_json) ? new ProgressModel() : JsonUtility.FromJson<ProgressModel>(_json);
        public void Save(ProgressModel data) => _json = JsonUtility.ToJson(data);
        public void Delete() => _json = null;
    }

    public sealed class JsonFileProgressStorage : IProgressStorage
    {
        private readonly string _path;

        public JsonFileProgressStorage(string path = null)
        {
            _path = path ?? Path.Combine(Application.persistentDataPath, "progress.json");
        }

        public ProgressModel Load()
        {
            if (!File.Exists(_path))
                return new ProgressModel();

            try
            {
                return JsonUtility.FromJson<ProgressModel>(File.ReadAllText(_path)) ?? new ProgressModel();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Progress file is broken, starting fresh: {exception.Message}");
                return new ProgressModel();
            }
        }

        public void Save(ProgressModel data) => File.WriteAllText(_path, JsonUtility.ToJson(data, prettyPrint: true));

        public void Delete()
        {
            if (File.Exists(_path))
                File.Delete(_path);
        }
    }
}
