namespace FuSan21.MacroDeck.Teams.Actions
{
    public class ToggleMuteAction : TeamsActionBase
    {
        public override string Name => "Toggle Mute";

        public override string Description => "Mute or unmute your microphone in Microsoft Teams";

        public override string BindableVariable { get; set; } = "teams_is_muted";

        protected override string AutomationId => TeamsControls.Microphone;
    }
}
