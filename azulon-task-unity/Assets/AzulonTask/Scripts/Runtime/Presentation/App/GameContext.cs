using AzulonTask.Progress;
using AzulonTask.Session;
using UnityEngine;

namespace AzulonTask.App
{
    /// <summary>
    /// The scene's entry point. Creates the <see cref="GameSession"/> from the config and hands it to every view.
    /// Views reference this component and read <see cref="Session"/> in Start (it exists after Awake).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameContext : MonoBehaviour
    {
        [SerializeField] private GameConfig _config;
        [SerializeField, Tooltip("Off = progress lives only in memory, every Play starts fresh.")]
        private bool _saveProgress = true;
        [SerializeField, Tooltip("0 = a new random seed every run.")]
        private int _seed;

        public GameSession Session { get; private set; }
        public GameConfig Config => _config;

        private void Awake()
        {
            IProgressStorage storage = _saveProgress ? new JsonFileProgressStorage() : new MemoryProgressStorage();
            var seed = _seed != 0 ? _seed : System.Environment.TickCount;
            Session = new GameSession(_config, storage, seed);
        }

        private void Start()
        {
            Session.StartHouse();
        }
    }
}
