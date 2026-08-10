namespace FuSan21.MacroDeck.Teams.Actions
{
    public class ToggleVideoAction : TeamsActionBase
    {
        public override string Name => "Toggle Camera";

        public override string Description => "Turn your camera on or off in Microsoft Teams";

        public override string BindableVariable { get; set; } = "teams_is_video_on";

        protected override string AutomationId => TeamsControls.Video;
    }
}
