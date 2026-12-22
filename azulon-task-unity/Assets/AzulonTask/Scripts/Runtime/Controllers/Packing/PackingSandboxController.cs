using AzulonTask.App;
using AzulonTask.Game;
using UnityEngine;

namespace AzulonTask.Packing
{
    public sealed class PackingSandboxController : MonoBehaviour
    {
        [SerializeField] private GameController _context;

        private void Start()
        {
            _context.Model.PhaseChanged += OnPhaseChanged;
            OnPhaseChanged(_context.Model.Phase);
        }

        private void OnDestroy()
        {
            if (_context != null && _context.Model != null)
                _context.Model.PhaseChanged -= OnPhaseChanged;
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Arriving)
                _context.Model.BeginPacking();
        }
    }
}
