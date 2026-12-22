using AzulonTask.Economy;
using AzulonTask.Game;
using AzulonTask.World;

namespace AzulonTask.UI
{
    public sealed class UiContext
    {
        public UiContext(GameModel model, GameConfig config, PackingStageView stage, UiTheme theme, UiSoundsView sounds, UiAnimator animator, GameUiController root)
        {
            Model = model;
            Config = config;
            Stage = stage;
            Theme = theme;
            Sounds = sounds;
            Animator = animator;
            Root = root;
        }

        public GameModel Model { get; }
        public GameConfig Config { get; }
        public PayoutSettings Payout => Config.Payout;
        public PackingStageView Stage { get; }
        public UiTheme Theme { get; }
        public UiSoundsView Sounds { get; }
        public UiAnimator Animator { get; }
        public GameUiController Root { get; }
    }
}
