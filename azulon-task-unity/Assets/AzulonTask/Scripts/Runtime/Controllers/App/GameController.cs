using AzulonTask.Progress;
using AzulonTask.Game;
using UnityEngine;

namespace AzulonTask.App
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameController : MonoBehaviour
    {
        [SerializeField] private GameConfig _config;
        [SerializeField, Tooltip("Off = progress lives only in memory, every Play starts fresh.")]
        private bool _saveProgress = true;
        [SerializeField, Tooltip("0 = a new random seed every run.")]
        private int _seed;

        public GameModel Model { get; private set; }
        public GameConfig Config => _config;

        private void Awake()
        {
            IProgressStorage storage = _saveProgress ? new JsonFileProgressStorage() : new MemoryProgressStorage();
            var seed = _seed != 0 ? _seed : System.Environment.TickCount;
            Model = new GameModel(_config, storage, seed);
        }

        private void Start()
        {
            Model.StartHouse();
        }
    }
}
