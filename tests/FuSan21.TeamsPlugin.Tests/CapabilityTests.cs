using FuSan21.TeamsPlugin.Issues;
using FuSan21.TeamsPlugin.Teams;
using FuSan21.TeamsPlugin.Tests.Teams;
using MacroDeck.Plugin.Protocol.Capabilities.Variables;
using MacroDeck.Plugin.Testing;
using MacroDeck.Sdk.Issues;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace FuSan21.TeamsPlugin.Tests;

public sealed class CapabilityTests : PluginFixture
{
	[Test]
	public async Task Variables_follow_the_call()
	{
		(Teams.IsMuted, Teams.IsCameraOn, Teams.IsInCall) = (false, true, false);
		await StartAsync();
		await ChangeAsync(teams => teams.IsInCall = true);
		Harness.Clock.Advance(TimeSpan.FromSeconds(65));

		Assert.Multiple(() =>
		{
			Assert.That(Text("status"), Is.EqualTo("in_call"));
			Assert.That(Flag("in-meeting"), Is.True);
			Assert.That(Flag("is-muted"), Is.False);
			Assert.That(Flag("is-video-on"), Is.True);
			Assert.That(Flag("is-hand-raised"), Is.False);
			Assert.That(Flag("is-sharing"), Is.False);
			Assert.That(Value("call-duration").Number, Is.EqualTo(65));
		});
	}

	[Test]
	public async Task Outside_a_call_only_the_status_is_known()
	{
		Teams.IsInCall = false;
		await StartAsync();

		Assert.That(Text("status"), Is.EqualTo("idle"));
		Assert.That(Flag("in-meeting"), Is.False);
		foreach (var id in new[] { "is-muted", "is-video-on", "is-hand-raised", "is-sharing", "call-duration" })
		{
			Assert.That(Value(id).Kind, Is.EqualTo("unavailable"), id);
		}
	}

	[Test]
	public async Task A_change_refreshes_only_the_variables_it_touches()
	{
		await StartAsync();
		await Wait.UntilAsync(() => Harness.Context.Variables.DefinitionRefreshRequests.Count == 1, because: "the first reading");

		await ChangeAsync(teams => teams.IsMuted = false);

		await Wait.UntilAsync(() => Harness.Context.Variables.DefinitionRefreshRequests.Count == 2, because: "the microphone changed");
		Assert.That(Harness.Context.Variables.DefinitionRefreshRequests[1], Is.EqualTo(new[] { "is-muted" }));
	}

	[Test]
	public async Task Events_announce_a_call_with_its_duration()
	{
		Teams.IsInCall = false;
		await StartAsync();
		await ChangeAsync(teams => teams.IsInCall = true);
		await ChangeAsync(_ => { }, seconds: 90);
		await ChangeAsync(teams => teams.IsInCall = false);
		await ChangeAsync(_ => { });

		await Wait.UntilAsync(() => Harness.Context.Events.Published.Count == 2, because: "a call started and ended");
		var published = Harness.Context.Events.Published;
		Assert.That(published.Select(entry => entry.EventId), Is.EqualTo(new[] { "call-started", "call-ended" }));
		Assert.That(published[1].Parameters!.Value.GetProperty("duration").GetDouble(), Is.EqualTo(90));
	}

	[Test]
	public async Task A_failed_reading_during_a_call_changes_nothing()
	{
		Teams.IsMuted = false;
		await StartAsync();
		Teams.Failure = new TeamsAutomationException("broken");

		Assert.That(async () => await Watcher.RefreshAsync(CancellationToken.None), Throws.TypeOf<TeamsAutomationException>());

		Assert.That(Flag("is-muted"), Is.False);
		Assert.That(Harness.Context.Events.Published, Is.Empty);
	}

	[Test]
	public async Task A_window_that_stays_unreadable_is_logged_once()
	{
		await StartAsync();
		Teams.Override = Readings.Of(Readings.UnreadableWindow(Readings.Home));
		await Watcher.StopAsync();

		await Watcher.RefreshAsync(CancellationToken.None);
		Assert.That(Harness.Logs.AtLeast("warning"), Is.Empty, "a closing window is no news");

		for (var read = 0; read < 10; read++)
		{
			await Watcher.RefreshAsync(CancellationToken.None);
		}

		Assert.That(Harness.Logs.Events.Count(line => line.Message.Contains("cannot be read")), Is.EqualTo(1));
	}

	[Test]
	public async Task Polling_survives_a_failure()
	{
		await StartAsync();
		Teams.Failure = new InvalidOperationException("unexpected");
		var reads = Teams.Reads;
		await AdvanceUntilAsync(() => Teams.Reads > reads);

		Teams.Failure = null;
		Teams.IsMuted = false;
		await AdvanceUntilAsync(() => Watcher.Snapshot.IsMuted == false);
	}

	[Test]
	public async Task A_cancelled_action_does_not_lose_the_change_it_saw()
	{
		await StartAsync();
		await Wait.UntilAsync(() => Harness.Context.Variables.DefinitionRefreshRequests.Count == 1, because: "the first reading");
		Teams.IsMuted = false;
		using var cancellation = new CancellationTokenSource();

		await Watcher.RefreshAsync(cancellation.Token);
		await cancellation.CancelAsync();

		await Wait.UntilAsync(() => Harness.Context.Variables.DefinitionRefreshRequests.Count == 2, because: "the change is still announced");
	}

	[Test]
	public async Task Initializing_again_keeps_the_call_and_a_single_loop()
	{
		Teams.IsInCall = false;
		await StartAsync();
		await ChangeAsync(teams => teams.IsInCall = true);
		var start = Watcher.Snapshot.CallStartedAt;
		await Wait.UntilAsync(() => Harness.Context.Events.Published.Count == 1, because: "the call started");

		for (var round = 0; round < 3; round++)
		{
			await StartAsync();
		}

		Assert.That(Watcher.Snapshot.CallStartedAt, Is.EqualTo(start));
		Assert.That(Harness.Context.Events.Published, Has.Count.EqualTo(1));

		await Watcher.StopAsync();
		var reads = Teams.Reads;
		Harness.Clock.Advance(TimeSpan.FromSeconds(30));
		await Task.Delay(50);
		Assert.That(Teams.Reads, Is.EqualTo(reads), "no loop is left after a stop");
	}

	[Test]
	public async Task Saved_calibration_is_used()
	{
		Teams.IsGerman = true;
		var entry = Harness.Context.Config.AddEntry("Microsoft Teams");
		Harness.Context.Config.SeedString(entry, "microphone_off", "Mikrofon ausschalten");
		Harness.Context.Config.SeedString(entry, "microphone_on", "Mikrofon einschalten");

		await StartAsync();

		Assert.That(Flag("is-muted"), Is.True);
	}

	[Test]
	public async Task A_faulty_subscriber_does_not_cost_events_or_variables()
	{
		Teams.IsInCall = false;
		await StartAsync();
		Watcher.Changed += () => throw new InvalidOperationException("faulty subscriber");

		await ChangeAsync(teams => teams.IsInCall = true);

		await Wait.UntilAsync(() => Harness.Context.Events.Published.Count == 1, because: "the call is still announced");
		await Wait.UntilAsync(
			() => Harness.Context.Variables.DefinitionRefreshRequests.Any(ids => ids.Contains("is-muted")),
			because: "the variables are still refreshed");
	}

	[Test]
	public void Issues_appear_only_when_the_user_can_act()
	{
		var hidden = new TeamsSnapshot(TeamsStatus.ControlsHidden);
		var foreign = new TeamsSnapshot(TeamsStatus.InCall) { NeedsCalibration = true };

		Assert.Multiple(() =>
		{
			Assert.That(TeamsIssues.For(new TeamsSnapshot(TeamsStatus.NotRunning)), Is.Empty);
			Assert.That(TeamsIssues.For(new TeamsSnapshot(TeamsStatus.InCall)), Is.Empty);
			Assert.That(TeamsIssues.For(hidden with { IsCovered = true }), Is.Empty);
			Assert.That(TeamsIssues.For(hidden).Single().Id, Is.EqualTo("controls-hidden"));
			Assert.That(TeamsIssues.For(foreign).Single().Id, Is.EqualTo("labels-not-calibrated"));
			Assert.That(TeamsIssues.Resolve("labels-not-calibrated").FollowUp, Is.EqualTo(IssueResolutionFollowUp.StartConfigFlow));
		});
	}

	[Test]
	public void The_plugin_provides_the_agreed_ids()
	{
		var integration = Harness.Services.GetServices<MacroDeck.Sdk.IPluginIntegration>().OfType<PluginIntegration>().Single();

		Assert.Multiple(() =>
		{
			Assert.That(integration.Actions.Select(action => action.Id), Is.EquivalentTo(new[]
			{
				"microphone", "camera", "raise-hand", "screen-share", "chat-panel", "people-panel", "reaction", "leave-call"
			}));
			Assert.That(integration.Variables.Select(variable => variable.Name), Is.EquivalentTo(new[]
			{
				"teams_status", "teams_in_meeting", "teams_is_muted", "teams_is_video_on", "teams_is_hand_raised",
				"teams_is_sharing", "teams_call_duration"
			}));
			Assert.That(integration.EventDefinitions.Select(definition => definition.Id), Is.EquivalentTo(new[] { "call-started", "call-ended" }));
			Assert.That(integration.GetWidgetTypes().Single().Id, Is.EqualTo("call-status"));
			Assert.That(integration.RequiresConfiguration, Is.False);
		});
	}

	private async Task AdvanceUntilAsync(Func<bool> condition)
		=> await Wait.UntilAsync(() =>
		{
			Harness.Clock.Advance(TimeSpan.FromMilliseconds(500));
			return condition();
		}, because: "the loop should keep reading");

	private string? Text(string id) => Value(id).Text;

	private bool? Flag(string id) => Value(id).Boolean;

	private VariableValueDto Value(string id)
		=> Harness.Variables.GetAsync(id).GetAwaiter().GetResult().DataAs<VariableReadingDto>()!.Value;
}
