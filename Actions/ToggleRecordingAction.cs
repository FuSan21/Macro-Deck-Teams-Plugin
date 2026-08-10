namespace FuSan21.MacroDeck.Teams.Actions
{
    /// <summary>
    /// Recording control was not possible through the retired local API, which could only
    /// report whether recording was on. UI Automation can activate the button itself.
    /// </summary>
    public class ToggleRecordingAction : TeamsActionBase
    {
        public override string Name => "Toggle Recording";

        public override string Description => "Start or stop recording the Microsoft Teams meeting";

        public override string BindableVariable { get; set; } = "teams_is_recording_on";

        protected override string AutomationId => TeamsControls.Record;
    }
}
