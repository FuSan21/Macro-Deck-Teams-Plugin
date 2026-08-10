namespace FuSan21.MacroDeck.Teams.Actions
{
    public class ToggleChatAction : TeamsActionBase
    {
        public override string Name => "Toggle Chat Panel";

        public override string Description => "Open or close the meeting chat panel in Microsoft Teams";

        protected override string AutomationId => TeamsControls.Chat;
    }
}
