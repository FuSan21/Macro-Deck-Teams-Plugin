using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;

namespace FuSan21.TeamsPlugin.Actions;

internal sealed class ReactionAction(CallController calls) : CallAction(calls)
{
	private const string ReactionParameter = "reaction";
	private const string AvailableState = "available";

	private static readonly Dictionary<string, string> _buttons = new()
	{
		["like"] = "like-button",
		["love"] = "heart-button",
		["applause"] = "applause-button",
		["laugh"] = "laugh-button",
		["surprised"] = "surprised-button"
	};

	public override string Id => "reaction";

	public override LocalizedText Name => Strings.Actions.Reaction.Name();

	public override LocalizedText Description => Strings.Actions.Reaction.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		ActionParameter.Choice(ReactionParameter,
			[
				new ActionParameterOption { Value = "like", Label = Strings.Actions.Reaction.Like() },
				new ActionParameterOption { Value = "love", Label = Strings.Actions.Reaction.Love() },
				new ActionParameterOption { Value = "applause", Label = Strings.Actions.Reaction.Applause() },
				new ActionParameterOption { Value = "laugh", Label = Strings.Actions.Reaction.Laugh() },
				new ActionParameterOption { Value = "surprised", Label = Strings.Actions.Reaction.Surprised() }
			],
			label: Strings.Actions.Reaction.Label(),
			defaultValue: "like",
			required: true)
	];

	protected override IReadOnlyList<ActionStateDefinition> States { get; } =
		[State(AvailableState, Strings.States.Available(), Colors.Neutral), Unavailable()];

	public override string StateOf(TeamsSnapshot snapshot)
		=> snapshot.Status == TeamsStatus.InCall && snapshot.Buttons.HasFlag(CallButtons.Reactions)
			? AvailableState
			: UnavailableState;

	public override string IconOf(TeamsSnapshot snapshot) => "smile";

	protected override Task<ActionResult> ExecuteAsync(
		IReadOnlyDictionary<string, object> parameters, CancellationToken cancellationToken)
	{
		if (parameters.GetValueOrDefault(ReactionParameter)?.ToString() is not { } reaction
			|| !_buttons.TryGetValue(reaction, out var buttonId))
		{
			return Task.FromResult(ActionResult.Failed(ActionErrorCodes.InvalidParameter, Strings.Errors.InvalidReaction()));
		}

		// Teams shows a reaction to the others only, so there is nothing to read back.
		return Calls.RunAsync(async (_, call) =>
			await Calls.PressInReactionMenuAsync(call, buttonId, cancellationToken).ConfigureAwait(false) == PressOutcome.Pressed
				? ActionResult.Accepted()
				: ButtonMissing(), cancellationToken);
	}
}
