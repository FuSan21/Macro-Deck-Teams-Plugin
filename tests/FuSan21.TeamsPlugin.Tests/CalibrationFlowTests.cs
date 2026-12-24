using FuSan21.TeamsPlugin.Settings;
using FuSan21.TeamsPlugin.Teams;
using FuSan21.TeamsPlugin.Tests.Teams;
using MacroDeck.Sdk.ConfigFlow;
using NUnit.Framework;

namespace FuSan21.TeamsPlugin.Tests;

public sealed class CalibrationFlowTests
{
	private FakeTeams _teams = null!;
	private CalibrationFlow _flow = null!;

	[SetUp]
	public void CreateFlow()
	{
		_teams = new FakeTeams { Clock = TimeProvider.System, IsGerman = true };
		_flow = new CalibrationFlow(_teams);
	}

	[Test]
	public async Task Both_steps_together_learn_every_text()
	{
		Assert.That((await SubmitAsync("quiet")).NextStep!.StepId, Is.EqualTo("active"));
		(_teams.IsMuted, _teams.IsCameraOn, _teams.IsHandRaised) = (false, true, true);
		var review = (await SubmitAsync("active")).NextStep!;
		var result = await SubmitAsync(review.StepId);

		Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Complete));
		Assert.That(result.Values!.ToDictionary(pair => pair.Key, pair => pair.Value.Value), Is.EquivalentTo(new Dictionary<string, string>
		{
			["microphone_off"] = "Mikrofon ausschalten",
			["microphone_on"] = "Mikrofon einschalten",
			["camera_off"] = "Kamera einschalten",
			["camera_on"] = "Kamera ausschalten",
			["hand_off"] = "Hand ist unten",
			["hand_on"] = "Hand ist oben"
		}));
		Assert.That(_teams.Presses, Is.Empty, "the user presses, the plugin only reads");
	}

	[Test]
	public async Task A_missing_camera_is_named_but_does_not_block()
	{
		_teams.RemovedButtons.Add(TeamsControls.Camera);
		await SubmitAsync("quiet");
		(_teams.IsMuted, _teams.IsHandRaised) = (false, true);

		var review = (await SubmitAsync("active")).NextStep!;
		Assert.That(review.Values, Has.Count.EqualTo(4), "microphone and hand");
		var result = await SubmitAsync(review.StepId);

		Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Complete));
		Assert.That(result.Values!["camera_on"].Value, Is.Empty);
	}

	[Test]
	public async Task Steps_done_in_the_wrong_order_are_visible_before_anything_is_saved()
	{
		_teams.IsMuted = false;
		await SubmitAsync("quiet");
		_teams.IsMuted = true;
		var result = await SubmitAsync("active");

		Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Step));
		Assert.That(result.NextStep!.Values![0].Value, Is.EqualTo("Mikrofon ausschalten"), "the text shown as 'while muted'");
	}

	[Test]
	public async Task An_unchanged_microphone_is_refused()
	{
		await SubmitAsync("quiet");

		Assert.That((await SubmitAsync("active")).Kind, Is.EqualTo(ConfigFlowResultKind.Error));
	}

	[Test]
	public async Task A_known_wrong_state_is_refused()
	{
		(_teams.IsGerman, _teams.IsMuted) = (false, false);

		Assert.That((await SubmitAsync("quiet")).Kind, Is.EqualTo(ConfigFlowResultKind.Error));
	}

	[Test]
	public async Task Without_a_readable_call_the_step_stays()
	{
		_teams.IsInCall = false;
		Assert.That((await SubmitAsync("quiet")).Kind, Is.EqualTo(ConfigFlowResultKind.Error));

		_teams.Failure = new TeamsAutomationException("broken");
		Assert.That((await SubmitAsync("quiet")).Kind, Is.EqualTo(ConfigFlowResultKind.Error));
	}

	[Test]
	public async Task The_second_step_alone_leads_back_to_the_first()
	{
		Assert.That((await SubmitAsync("active")).NextStep!.StepId, Is.EqualTo("quiet"));
	}

	private Task<ConfigFlowResult> SubmitAsync(string step)
		=> _flow.SubmitAsync(step, new Dictionary<string, object?>(), null!, CancellationToken.None);
}
