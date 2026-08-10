namespace FuSan21.MacroDeck.Teams.Actions
{
    public class LeaveCallAction : TeamsActionBase
    {
        public override string Name => "Leave Call";

        public override string Description => "Leave the current Microsoft Teams call";

        protected override string AutomationId => TeamsControls.Leave;
    }
}
