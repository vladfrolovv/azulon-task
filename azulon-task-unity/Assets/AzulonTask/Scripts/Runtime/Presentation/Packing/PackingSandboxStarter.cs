using AzulonTask.App;
using AzulonTask.Session;
using UnityEngine;

namespace AzulonTask.Packing
{
    /// <summary>
    /// Sandbox only: the packing sandbox has no world view to drive the van in, so this starts packing as soon as a house begins.
    /// Do not add it to the game scene.
    /// </summary>
    public sealed class PackingSandboxStarter : MonoBehaviour
    {
        [SerializeField] private GameContext _context;

        private void Start()
        {
            _context.Session.PhaseChanged += OnPhaseChanged;
            OnPhaseChanged(_context.Session.Phase);
        }

        private void OnDestroy()
        {
            if (_context != null && _context.Session != null)
                _context.Session.PhaseChanged -= OnPhaseChanged;
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Arriving)
                _context.Session.BeginPacking();
        }
    }
}
