using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;

namespace FuSan21.TeamsPlugin.Actions;

/// <summary>Stops a share, or opens the Teams picker. What to share stays the user's choice in Teams.</summary>
internal sealed class ScreenShareAction(CallController calls) : CallAction(calls)
{
	private const string ModeParameter = "mode";
	private const string ToggleMode = "toggle";
	private const string StopMode = "stop";
	private const string SharingState = "sharing";
	private const string NotSharingState = "not-sharing";
	private static readonly TimeSpan _confirmLimit = TimeSpan.FromSeconds(3);

	public override string Id => "screen-share";

	public override LocalizedText Name => Strings.Actions.ScreenShare.Name();

	public override LocalizedText Description => Strings.Actions.ScreenShare.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		ActionParameter.Choice(ModeParameter,
			[
				new ActionParameterOption { Value = ToggleMode, Label = Strings.Modes.ShareToggle() },
				new ActionParameterOption { Value = StopMode, Label = Strings.Modes.ShareStop() }
			],
			label: Strings.Modes.Label(),
			defaultValue: ToggleMode,
			required: true)
	];

	protected override IReadOnlyList<ActionStateDefinition> States { get; } =
	[
		State(SharingState, Strings.States.Sharing(), Colors.Alert),
		State(NotSharingState, Strings.States.NotSharing(), Colors.Neutral),
		Unavailable()
	];

	public override string StateOf(TeamsSnapshot snapshot) => snapshot.IsSharing switch
	{
		true => SharingState,
		false => NotSharingState,
		null => UnavailableState
	};

	public override string IconOf(TeamsSnapshot snapshot) => snapshot.IsSharing == true ? "monitor-x" : "monitor-up";

	protected override Task<ActionResult> ExecuteAsync(
		IReadOnlyDictionary<string, object> parameters, CancellationToken cancellationToken)
	{
		var mode = parameters.GetValueOrDefault(ModeParameter)?.ToString();
		if (mode is not (ToggleMode or StopMode))
		{
			return Task.FromResult(ActionResult.Failed(ActionErrorCodes.InvalidParameter, Strings.Errors.InvalidMode()));
		}

		// Settled by the first attempt, so a retry never does the opposite of what the user saw.
		bool? wantsStop = mode == StopMode ? true : null;
		return Calls.RunAsync(async (state, call) =>
		{
			if (state.Snapshot.IsSharing is not { } isSharing)
			{
				return SharingUnknown();
			}

			wantsStop ??= isSharing;
			return (wantsStop.Value, isSharing) switch
			{
				(true, true) => await StopAsync(Calls, call, cancellationToken).ConfigureAwait(false)
					?? ActionResult.Success(NotSharingState),
				(true, false) => ActionResult.Success(NotSharingState),
				(false, true) => ActionResult.Success(SharingState),
				(false, false) => await OpenPickerAsync(state, call, cancellationToken).ConfigureAwait(false)
			};
		}, cancellationToken);
	}

	/// <summary>Stops the running share. Returns the failure, or null when it stopped.</summary>
	public static async Task<ActionResult?> StopAsync(
		CallController calls, TeamsCall call, CancellationToken cancellationToken)
	{
		// The same press opens the picker when nothing is shared, so callers check the state first.
		if (await calls.PressAsync(call, TeamsControls.Share, PressKind.Expand, cancellationToken).ConfigureAwait(false)
			is { } failure)
		{
			return failure;
		}

		var stopped = await calls
			.ConfirmAsync(next => next.Snapshot is { IsControllable: true, IsSharing: false }, _confirmLimit, cancellationToken)
			.ConfigureAwait(false);
		return stopped is null ? NotConfirmed() : null;
	}

	/// <summary>The share button starts and stops, so it is never pressed without knowing which of the two it would do.</summary>
	public static ActionResult SharingUnknown()
		=> ActionResult.Failed(ActionErrorCodes.ProviderError, Strings.Errors.TeamsFailed());

	private async Task<ActionResult> OpenPickerAsync(TeamsState state, TeamsCall call, CancellationToken cancellationToken)
	{
		if (!state.Snapshot.Buttons.HasFlag(CallButtons.Share))
		{
			return ButtonMissing();
		}

		if (state.IsPickerOpen)
		{
			return ActionResult.Success();
		}

		// The compact view still works while a menu is open in the meeting window, but the picker could not open.
		if (state.IsMainWindowCovered)
		{
			return ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.ToolbarCovered());
		}

		// The picker opens inside the meeting window, so it is useless while that is minimized.
		await Calls.ShowAsync(call, cancellationToken).ConfigureAwait(false);
		if (await Calls.PressAsync(call, TeamsControls.Share, PressKind.Expand, cancellationToken).ConfigureAwait(false)
			is { } failure)
		{
			return failure;
		}

		var opened = await Calls
			.ConfirmAsync(next => next.IsPickerOpen || next.IsMainWindowCovered, _confirmLimit, cancellationToken)
			.ConfigureAwait(false);
		return opened is null ? NotConfirmed() : ActionResult.Success();
	}
}
