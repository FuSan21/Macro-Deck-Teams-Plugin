namespace FuSan21.MacroDeck.Teams.Actions
{
    public class ToggleHandAction : TeamsActionBase
    {
        public override string Name => "Toggle Raise Hand";

        public override string Description => "Raise or lower your hand in Microsoft Teams";

        public override string BindableVariable { get; set; } = "teams_is_hand_raised";

        protected override string AutomationId => TeamsControls.RaiseHand;
    }
}
