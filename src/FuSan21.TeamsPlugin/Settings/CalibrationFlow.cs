using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Sdk.ConfigFlow;

namespace FuSan21.TeamsPlugin.Settings;

/// <summary>
/// Learns the button texts of a Teams that is not in English. The user presses the buttons and the plugin only
/// reads, straight from Teams, because this flow is also served while the integration is switched off.
/// </summary>
internal sealed class CalibrationFlow(ITeamsAutomation automation) : IConfigFlow
{
	private const string QuietStepId = "quiet";
	private const string ActiveStepId = "active";
	private const string PartialStepId = "partial";

	// The entry's name in Macro Deck. The user can rename it there.
	private const string EntryTitle = "Microsoft Teams";

	private ButtonTexts? _quiet;
	private ButtonTexts? _active;

	public Task<ConfigFlowResult> StartAsync(IConfigFlowContext context, CancellationToken cancellationToken)
		=> Task.FromResult(ConfigFlowResult.Step(QuietStep()));

	public async Task<ConfigFlowResult> SubmitAsync(
		string stepId,
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		switch (stepId)
		{
			case QuietStepId:
				var (quiet, quietError) = await ReadAsync(expectedOn: false, cancellationToken).ConfigureAwait(false);
				if (quiet is null)
				{
					return ConfigFlowResult.Error(QuietStep(), quietError);
				}

				_quiet = quiet;
				return ConfigFlowResult.Step(ActiveStep());

			case ActiveStepId when _quiet is not null:
				var (active, activeError) = await ReadAsync(expectedOn: true, cancellationToken).ConfigureAwait(false);
				if (active is null)
				{
					return ConfigFlowResult.Error(ActiveStep(), activeError);
				}

				if (!ButtonTexts.Differ(_quiet.Microphone, active.Microphone))
				{
					return ConfigFlowResult.Error(ActiveStep(), Strings.Settings.Errors.Unchanged());
				}

				_active = active;
				return PartialStep(_quiet, active) is { } partial ? ConfigFlowResult.Step(partial) : Complete(_quiet, active);

			case PartialStepId when _quiet is not null && _active is not null:
				return Complete(_quiet, _active);

			default:
				return ConfigFlowResult.Step(QuietStep());
		}
	}

	private static ConfigFlowResult Complete(ButtonTexts quiet, ButtonTexts active)
	{
		// Muted is the "on" side of the microphone label pair, so its two steps are swapped.
		var off = quiet with { Microphone = active.Microphone };
		var on = active with { Microphone = quiet.Microphone };
		return ConfigFlowResult.Complete(EntryTitle, LabelStore.ToValues(off, on));
	}

	private async Task<(ButtonTexts? Texts, LocalizedText Error)> ReadAsync(bool expectedOn, CancellationToken cancellationToken)
	{
		TeamsReading reading;
		try
		{
			reading = await automation.ReadAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (TeamsAutomationException)
		{
			return (null, Strings.Errors.TeamsFailed());
		}

		if (TeamsStateReader.PickCallWindow(reading, null) is not { } window
			|| ButtonTexts.Of(window) is not { Microphone: { } microphone } texts)
		{
			return (null, Strings.Settings.Errors.NoCall());
		}

		var english = TeamsLabels.English;
		var isWrong = english.Muted.Read(microphone) == expectedOn
			|| english.Camera.Read(texts.Camera ?? string.Empty) == !expectedOn
			|| english.Hand.Read(texts.Hand ?? string.Empty) == !expectedOn;
		return isWrong ? (null, Strings.Settings.Errors.WrongState()) : (texts, default);
	}

	private static ConfigFlowStep QuietStep() => new()
	{
		StepId = QuietStepId,
		Title = Strings.Settings.Quiet.Title(),
		Description = Strings.Settings.Quiet.Description(),
		Instructions =
		[
			new ConfigFlowInstruction { Text = Strings.Settings.Quiet.Mute() },
			new ConfigFlowInstruction { Text = Strings.Settings.Quiet.Camera() },
			new ConfigFlowInstruction { Text = Strings.Settings.Quiet.Hand() }
		],
		Fields = []
	};

	private static ConfigFlowStep ActiveStep() => new()
	{
		StepId = ActiveStepId,
		Title = Strings.Settings.Active.Title(),
		Description = Strings.Settings.Active.Description(),
		Instructions =
		[
			new ConfigFlowInstruction { Text = Strings.Settings.Active.Unmute() },
			new ConfigFlowInstruction { Text = Strings.Settings.Active.Camera() },
			new ConfigFlowInstruction { Text = Strings.Settings.Active.Hand() }
		],
		Fields = []
	};

	/// <summary>Names what could not be learned, or null when everything was.</summary>
	private static ConfigFlowStep? PartialStep(ButtonTexts quiet, ButtonTexts active)
	{
		LocalizedText? missing = (ButtonTexts.Differ(quiet.Camera, active.Camera), ButtonTexts.Differ(quiet.Hand, active.Hand)) switch
		{
			(true, true) => null,
			(false, true) => Strings.Settings.Partial.Camera(),
			(true, false) => Strings.Settings.Partial.Hand(),
			_ => Strings.Settings.Partial.Both()
		};
		return missing is { } description
			? new ConfigFlowStep
			{
				StepId = PartialStepId,
				Title = Strings.Settings.Partial.Title(),
				Description = description,
				Fields = []
			}
			: null;
	}
}
