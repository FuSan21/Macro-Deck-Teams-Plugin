namespace FuSan21.MacroDeck.Teams.Actions
{
    public class ToggleSharingAction : TeamsActionBase
    {
        public override string Name => "Toggle Screen Share";

        public override string Description => "Start or stop sharing your screen in Microsoft Teams";

        public override string BindableVariable { get; set; } = "teams_is_sharing";

        protected override string AutomationId => TeamsControls.Share;
    }
}
