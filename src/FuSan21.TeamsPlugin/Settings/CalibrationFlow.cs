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
	private const string ReviewStepId = "review";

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
				return ConfigFlowResult.Step(ReviewStep(_quiet, active));

			case ReviewStepId when _quiet is not null && _active is not null:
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

	/// <summary>
	/// Shows what was learned. In a language the plugin does not know, only the user can see that the steps were done in
	/// the wrong order.
	/// </summary>
	private static ConfigFlowStep ReviewStep(ButtonTexts quiet, ButtonTexts active)
	{
		var values = new List<ConfigFlowCopyValue>();
		Add(quiet.Microphone, active.Microphone, Strings.Settings.Review.Muted(), Strings.Settings.Review.Unmuted());
		Add(quiet.Camera, active.Camera, Strings.Settings.Review.CameraOff(), Strings.Settings.Review.CameraOn());
		Add(quiet.Hand, active.Hand, Strings.Settings.Review.HandLowered(), Strings.Settings.Review.HandRaised());
		return new ConfigFlowStep
		{
			StepId = ReviewStepId,
			Title = Strings.Settings.Review.Title(),
			Description = values.Count == 6 ? Strings.Settings.Review.Complete() : Strings.Settings.Review.Partial(),
			Values = values,
			Fields = []
		};

		void Add(string? off, string? on, LocalizedText offLabel, LocalizedText onLabel)
		{
			if (ButtonTexts.Differ(off, on))
			{
				values.Add(new ConfigFlowCopyValue { Label = offLabel, Value = off! });
				values.Add(new ConfigFlowCopyValue { Label = onLabel, Value = on! });
			}
		}
	}
}
