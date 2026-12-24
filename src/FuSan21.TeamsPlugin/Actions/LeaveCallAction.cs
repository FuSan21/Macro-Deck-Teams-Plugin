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
		=> Calls.RunAsync(async (_, call) =>
		{
			if (await Calls.LeaveAsync(call, cancellationToken).ConfigureAwait(false) is { } failure)
			{
				return failure;
			}

			var left = await Calls
				.ConfirmAsync(next => HasLeft(call, next), _confirmLimit, cancellationToken)
				.ConfigureAwait(false);
			return left is null ? NotConfirmed() : ActionResult.Success(UnavailableState);
		}, cancellationToken);

	/// <summary>A missing Leave button is not enough: an unreadable or covered window looks the same.</summary>
	private static bool HasLeft(TeamsCall left, TeamsState now)
		=> now.Call is null
			|| (now.Snapshot.IsControllable
				&& left.MainWindow is { } window
				&& now.Call.MainWindow is { } followed
				&& followed != window);
}
