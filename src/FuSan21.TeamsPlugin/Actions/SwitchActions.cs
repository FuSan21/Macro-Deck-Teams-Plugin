using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;

namespace FuSan21.TeamsPlugin.Actions;

/// <summary>On is unmuted.</summary>
internal sealed class MicrophoneAction(CallController calls) : SwitchAction(calls)
{
	public override string Id => "microphone";

	public override LocalizedText Name => Strings.Actions.Microphone.Name();

	public override LocalizedText Description => Strings.Actions.Microphone.Description();

	protected override SwitchSide On { get; } = new(
		"unmute", Strings.Modes.Unmute(), "unmuted", MacroDeckStrings.States.Unmuted(), Colors.Good, "mic");

	protected override SwitchSide Off { get; } = new(
		"mute", Strings.Modes.Mute(), "muted", MacroDeckStrings.States.Muted(), Colors.Alert, "mic-off");

	protected override bool? Read(TeamsSnapshot snapshot) => !snapshot.IsMuted;

	protected override bool HasButton(CallButtons buttons) => buttons.HasFlag(CallButtons.Microphone);

	protected override Task<PressOutcome> PressAsync(
		TeamsState state, TeamsCall call, bool? isOn, CancellationToken cancellationToken)
		=> Calls.PressAsync(call, TeamsControls.Microphone, PressKind.Invoke, cancellationToken);
}

internal sealed class CameraAction(CallController calls) : SwitchAction(calls)
{
	public override string Id => "camera";

	public override LocalizedText Name => Strings.Actions.Camera.Name();

	public override LocalizedText Description => Strings.Actions.Camera.Description();

	protected override SwitchSide On { get; } = new(
		"on", Strings.Modes.TurnOn(), "on", MacroDeckStrings.States.On(), Colors.Good, "video");

	protected override SwitchSide Off { get; } = new(
		"off", Strings.Modes.TurnOff(), "off", MacroDeckStrings.States.Off(), Colors.Alert, "video-off");

	protected override bool? Read(TeamsSnapshot snapshot) => snapshot.IsCameraOn;

	protected override bool HasButton(CallButtons buttons) => buttons.HasFlag(CallButtons.Camera);

	protected override Task<PressOutcome> PressAsync(
		TeamsState state, TeamsCall call, bool? isOn, CancellationToken cancellationToken)
		=> Calls.PressAsync(call, TeamsControls.Camera, PressKind.Invoke, cancellationToken);
}

internal sealed class RaiseHandAction(CallController calls) : SwitchAction(calls)
{
	// Teams silently ignores a hand press that follows the previous one within about 0.4 seconds.
	private static readonly TimeSpan _pressGap = TimeSpan.FromSeconds(1);

	// Written only while the controller runs this action, which it does one at a time.
	private DateTimeOffset _lastPress = DateTimeOffset.MinValue;

	public override string Id => "raise-hand";

	public override LocalizedText Name => Strings.Actions.RaiseHand.Name();

	public override LocalizedText Description => Strings.Actions.RaiseHand.Description();

	protected override SwitchSide On { get; } = new(
		"raise", Strings.Modes.Raise(), "raised", Strings.States.Raised(), Colors.Attention, "hand");

	protected override SwitchSide Off { get; } = new(
		"lower", Strings.Modes.Lower(), "lowered", Strings.States.Lowered(), Colors.Neutral, "hand");

	protected override bool? Read(TeamsSnapshot snapshot) => snapshot.IsHandRaised;

	protected override bool HasButton(CallButtons buttons)
		=> (buttons & (CallButtons.Hand | CallButtons.PinnedHand | CallButtons.Reactions)) != 0;

	protected override async Task<PressOutcome> PressAsync(
		TeamsState state, TeamsCall call, bool? isOn, CancellationToken cancellationToken)
	{
		_lastPress = await Calls.SpaceOutAsync(_lastPress, _pressGap, cancellationToken).ConfigureAwait(false);
		return await PressNowAsync(state, call, isOn, cancellationToken).ConfigureAwait(false);
	}

	private Task<PressOutcome> PressNowAsync(
		TeamsState state, TeamsCall call, bool? isOn, CancellationToken cancellationToken)
	{
		if (state.Snapshot.Buttons.HasFlag(CallButtons.PinnedHand))
		{
			var kind = isOn == true ? PressKind.Collapse : PressKind.Expand;
			return Calls.PressAsync(call, TeamsControls.Hand, kind, cancellationToken);
		}

		return state.Snapshot.Buttons.HasFlag(CallButtons.Hand)
			? Calls.PressAsync(call, TeamsControls.Hand, PressKind.Invoke, cancellationToken)
			: Calls.PressInReactionMenuAsync(call, TeamsControls.Hand, cancellationToken);
	}
}

internal abstract class PanelAction(CallController calls, string controlId, CallButtons button, string icon)
	: SwitchAction(calls)
{
	protected override SwitchSide On { get; } = new(
		"open", Strings.Modes.Open(), "active", MacroDeckStrings.States.Active(), Colors.Good, icon);

	protected override SwitchSide Off { get; } = new(
		"close", Strings.Modes.Close(), "inactive", MacroDeckStrings.States.Inactive(), Colors.Neutral, icon);

	protected override bool HasButton(CallButtons buttons) => buttons.HasFlag(button);

	protected override Task<PressOutcome> PressAsync(
		TeamsState state, TeamsCall call, bool? isOn, CancellationToken cancellationToken)
		=> Calls.PressAsync(call, controlId, isOn == true ? PressKind.Collapse : PressKind.Expand, cancellationToken);
}

internal sealed class ChatPanelAction(CallController calls)
	: PanelAction(calls, TeamsControls.Chat, CallButtons.Chat, "message-square")
{
	public override string Id => "chat-panel";

	public override LocalizedText Name => Strings.Actions.ChatPanel.Name();

	public override LocalizedText Description => Strings.Actions.ChatPanel.Description();

	protected override bool? Read(TeamsSnapshot snapshot) => snapshot.IsChatOpen;
}

internal sealed class PeoplePanelAction(CallController calls)
	: PanelAction(calls, TeamsControls.People, CallButtons.People, "users")
{
	public override string Id => "people-panel";

	public override LocalizedText Name => Strings.Actions.PeoplePanel.Name();

	public override LocalizedText Description => Strings.Actions.PeoplePanel.Description();

	protected override bool? Read(TeamsSnapshot snapshot) => snapshot.IsPeopleOpen;
}
