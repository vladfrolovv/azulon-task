using AzulonTask.Economy;
using AzulonTask.Session;
using AzulonTask.World;

namespace AzulonTask.UI
{
    /// <summary>What every UI view needs, handed out once by <see cref="GameUI"/>.</summary>
    public sealed class UiContext
    {
        public UiContext(GameSession session, GameConfig config, PackingStage stage, UiTheme theme, UiSounds sounds, UiAnimator animator, GameUI root)
        {
            Session = session;
            Config = config;
            Stage = stage;
            Theme = theme;
            Sounds = sounds;
            Animator = animator;
            Root = root;
        }

        public GameSession Session { get; }
        public GameConfig Config { get; }
        /// <summary>Thresholds and bonuses, for markers and notes (never hard-coded in views).</summary>
        public PayoutSettings Payout => Config.Payout;
        /// <summary>May be null (for example in a UI-only scene); views then skip hover and refusal feedback.</summary>
        public PackingStage Stage { get; }
        public UiTheme Theme { get; }
        public UiSounds Sounds { get; }
        public UiAnimator Animator { get; }
        public GameUI Root { get; }
    }
}
