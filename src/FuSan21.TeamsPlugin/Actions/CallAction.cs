using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;

namespace FuSan21.TeamsPlugin.Actions;

/// <summary>What every Teams action shares: a state and an icon answered from the last reading.</summary>
internal abstract class CallAction(CallController calls)
	: IActionDefinition, IStateProviderActionDefinition, IIconProviderActionDefinition, IActionExecutor
{
	protected const string UnavailableState = "unavailable";
	private const string IconPack = "call";

	public abstract string Id { get; }

	public abstract LocalizedText Name { get; }

	public abstract LocalizedText Description { get; }

	public virtual IReadOnlyList<ActionParameter> Parameters => [];

	public MacroDeckPlatform Platforms => MacroDeckPlatform.Windows;

	public TimeSpan StatePollInterval => TimeSpan.FromSeconds(1);

	protected CallController Calls { get; } = calls;

	protected abstract IReadOnlyList<ActionStateDefinition> States { get; }

	/// <summary>The button state for a snapshot, one of <see cref="States" />.</summary>
	public abstract string StateOf(TeamsSnapshot snapshot);

	public abstract string IconOf(TeamsSnapshot snapshot);

	public IActionExecutor CreateExecutor() => this;

	public Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		=> ExecuteAsync(context.Parameters, context.CancellationToken);

	public Task<ActionStateSnapshot?> GetActionStateAsync(
		IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
		=> Task.FromResult<ActionStateSnapshot?>(new ActionStateSnapshot(States, StateOf(Calls.Snapshot)));

	public Task<ActionIconSnapshot?> GetActionIconAsync(
		IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
	{
		var icon = IconOf(Calls.Snapshot);
		return Task.FromResult<ActionIconSnapshot?>(new ActionIconSnapshot
		{
			Version = icon,
			Reference = ActionIconReference.PluginIcon(IconPack, icon)
		});
	}

	protected abstract Task<ActionResult> ExecuteAsync(
		IReadOnlyDictionary<string, object> parameters, CancellationToken cancellationToken);

	protected static ActionStateDefinition State(string id, LocalizedText label, string color)
		=> new(id, label) { DefaultAppearance = new ActionStateAppearance { BackgroundColor = color, LabelColor = "#ffffff" } };

	protected static ActionStateDefinition Unavailable()
		=> State(UnavailableState, MacroDeckStrings.States.Unavailable(), Colors.Unavailable);

	protected static ActionResult ButtonMissing()
		=> ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.ButtonMissing());

	/// <summary>The failure for a press that did not happen, or null when it did.</summary>
	protected static ActionResult? FailureOf(PressOutcome outcome) => outcome switch
	{
		PressOutcome.Pressed => null,
		PressOutcome.Disabled => ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.ButtonDisabled()),
		_ => ButtonMissing()
	};

	protected static ActionResult NotConfirmed()
		=> ActionResult.Failed(ActionErrorCodes.Timeout, Strings.Errors.NotConfirmed());

	protected static class Colors
	{
		public const string Good = "#2f855a";
		public const string Alert = "#c53030";
		public const string Attention = "#b7791f";
		public const string Neutral = "#2d3748";
		public const string Unavailable = "#4a5568";
	}
}
