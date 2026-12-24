using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;

namespace FuSan21.TeamsPlugin.Actions;

/// <param name="Mode">The parameter value that asks for this side.</param>
/// <param name="StateId">The button state that shows it.</param>
internal sealed record SwitchSide(
	string Mode, LocalizedText ModeLabel, string StateId, LocalizedText StateLabel, string Color, string Icon);

/// <summary>A call control with two sides, such as muted and unmuted.</summary>
internal abstract class SwitchAction(CallController calls) : CallAction(calls)
{
	private const string ModeParameter = "mode";
	private const string ToggleMode = "toggle";
	private static readonly TimeSpan _confirmLimit = TimeSpan.FromSeconds(2);

	private IReadOnlyList<ActionParameter>? _parameters;
	private IReadOnlyList<ActionStateDefinition>? _states;

	public override IReadOnlyList<ActionParameter> Parameters => _parameters ??=
	[
		ActionParameter.Choice(ModeParameter,
			[
				new ActionParameterOption { Value = ToggleMode, Label = Strings.Modes.Toggle() },
				new ActionParameterOption { Value = On.Mode, Label = On.ModeLabel },
				new ActionParameterOption { Value = Off.Mode, Label = Off.ModeLabel }
			],
			label: Strings.Modes.Label(),
			defaultValue: ToggleMode,
			required: true)
	];

	protected override IReadOnlyList<ActionStateDefinition> States => _states ??=
		[State(On.StateId, On.StateLabel, On.Color), State(Off.StateId, Off.StateLabel, Off.Color), Unavailable()];

	protected abstract SwitchSide On { get; }

	protected abstract SwitchSide Off { get; }

	/// <summary>The current side, null when unknown.</summary>
	protected abstract bool? Read(TeamsSnapshot snapshot);

	protected abstract bool HasButton(CallButtons buttons);

	/// <summary>Presses the control. Returns the failure, or null when it was pressed.</summary>
	/// <param name="isOn">The current side, null when unknown.</param>
	protected abstract Task<ActionResult?> PressAsync(
		TeamsState state, TeamsCall call, bool? isOn, CancellationToken cancellationToken);

	public override string StateOf(TeamsSnapshot snapshot) => SideOf(snapshot)?.StateId ?? UnavailableState;

	public override string IconOf(TeamsSnapshot snapshot) => (SideOf(snapshot) ?? Off).Icon;

	protected override Task<ActionResult> ExecuteAsync(
		IReadOnlyDictionary<string, object> parameters, CancellationToken cancellationToken)
	{
		var mode = parameters.GetValueOrDefault(ModeParameter)?.ToString();
		if (mode != ToggleMode && mode != On.Mode && mode != Off.Mode)
		{
			return Task.FromResult(ActionResult.Failed(ActionErrorCodes.InvalidParameter, Strings.Errors.InvalidMode()));
		}

		// A toggle keeps the target of its first attempt, so a retry never undoes what has happened meanwhile.
		bool? target = mode == ToggleMode ? null : mode == On.Mode;
		return Calls.RunAsync((state, call) =>
		{
			if (mode == ToggleMode)
			{
				target ??= !Read(state.Snapshot);
			}

			return SwitchAsync(target, mode == ToggleMode, state, call, cancellationToken);
		}, cancellationToken);
	}

	private async Task<ActionResult> SwitchAsync(
		bool? target, bool isToggle, TeamsState state, TeamsCall call, CancellationToken cancellationToken)
	{
		if (!HasButton(state.Snapshot.Buttons))
		{
			return ButtonMissing();
		}

		var current = Read(state.Snapshot);
		// Once a target is set, a toggle that lost sight of the state may not press either.
		if (current is null && (!isToggle || target is not null))
		{
			return ActionResult.Failed(ActionErrorCodes.NotConfigured, Strings.Errors.StateUnknown());
		}

		if (target is { } same && same == current)
		{
			return ActionResult.Success(Side(same).StateId);
		}

		if (await PressAsync(state, call, current, cancellationToken).ConfigureAwait(false) is { } failure)
		{
			return failure;
		}

		if (target is not { } wanted)
		{
			return ActionResult.Accepted(Strings.Errors.PressedWithUnknownState());
		}

		var confirmed = await Calls
			.ConfirmAsync(next => Read(next.Snapshot) == wanted && next.Snapshot.IsControllable, _confirmLimit, cancellationToken)
			.ConfigureAwait(false);
		return confirmed is null ? NotConfirmed() : ActionResult.Success(Side(wanted).StateId);
	}

	private SwitchSide? SideOf(TeamsSnapshot snapshot) => Read(snapshot) is { } isOn ? Side(isOn) : null;

	private SwitchSide Side(bool isOn) => isOn ? On : Off;
}
