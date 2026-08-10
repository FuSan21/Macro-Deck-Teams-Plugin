namespace FuSan21.MacroDeck.Teams.Actions
{
    public class ToggleRosterAction : TeamsActionBase
    {
        public override string Name => "Toggle People Panel";

        public override string Description => "Open or close the participant list in Microsoft Teams";

        protected override string AutomationId => TeamsControls.Roster;
    }
}
