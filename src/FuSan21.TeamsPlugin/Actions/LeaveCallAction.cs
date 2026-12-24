using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;

namespace FuSan21.TeamsPlugin.Actions;

internal sealed class LeaveCallAction(CallController calls) : CallAction(calls)
{
	private const string AvailableState = "available";
	private static readonly TimeSpan _confirmLimit = TimeSpan.FromSeconds(5);

	public override string Id => "leave-call";

	public override LocalizedText Name => Strings.Actions.LeaveCall.Name();

	public override LocalizedText Description => Strings.Actions.LeaveCall.Description();

	protected override IReadOnlyList<ActionStateDefinition> States { get; } =
		[State(AvailableState, Strings.States.Available(), Colors.Alert), Unavailable()];

	public override string StateOf(TeamsSnapshot snapshot)
		=> snapshot.Status == TeamsStatus.InCall ? AvailableState : UnavailableState;

	public override string IconOf(TeamsSnapshot snapshot) => "phone-off";

	protected override Task<ActionResult> ExecuteAsync(
		IReadOnlyDictionary<string, object> parameters, CancellationToken cancellationToken)
		=> Calls.RunAsync(async (state, call) =>
		{
			// While sharing, Leave only opens a confirmation whose buttons cannot be told apart in every language.
			if (state.Snapshot.IsSharing == true
				&& await ScreenShareAction.StopAsync(Calls, call, cancellationToken).ConfigureAwait(false) is { } failure)
			{
				return failure;
			}

			if (await Calls.PressAsync(call, TeamsControls.Leave, PressKind.Invoke, cancellationToken).ConfigureAwait(false)
				== PressOutcome.Missing)
			{
				return ButtonMissing();
			}

			var left = await Calls
				.ConfirmAsync(next => !next.CallWindows.Contains(call.CurrentWindow), _confirmLimit, cancellationToken)
				.ConfigureAwait(false);
			return left is null ? NotConfirmed() : ActionResult.Success(UnavailableState);
		}, cancellationToken);
}
