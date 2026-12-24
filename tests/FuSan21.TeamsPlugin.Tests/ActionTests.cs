using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Plugin.Protocol.Capabilities.Actions;
using MacroDeck.Plugin.Testing;
using MacroDeck.Sdk.Actions;
using NUnit.Framework;

namespace FuSan21.TeamsPlugin.Tests;

public sealed class ActionTests : PluginFixture
{
	[TestCase("microphone", "unmute", "microphone-button:Invoke", "unmuted")]
	[TestCase("microphone", "toggle", "microphone-button:Invoke", "unmuted")]
	[TestCase("camera", "on", "video-button:Invoke", "on")]
	[TestCase("camera", "toggle", "video-button:Invoke", "on")]
	[TestCase("raise-hand", "raise", "raisehands-button:Menu", "raised")]
	[TestCase("raise-hand", "toggle", "raisehands-button:Menu", "raised")]
	[TestCase("chat-panel", "open", "chat-button:Expand", "active")]
	[TestCase("people-panel", "toggle", "roster-button:Expand", "active")]
	public async Task A_quiet_call_is_switched_on(string action, string mode, string press, string state)
	{
		await StartAsync();

		await AssertSucceedsAsync(action, mode, state);

		Assert.That(Teams.Presses, Is.EqualTo(new[] { press }));
	}

	[TestCase("microphone", "mute", "muted")]
	[TestCase("camera", "off", "off")]
	[TestCase("raise-hand", "lower", "lowered")]
	[TestCase("chat-panel", "close", "inactive")]
	[TestCase("people-panel", "toggle", "inactive")]
	public async Task An_active_call_is_switched_off(string action, string mode, string state)
	{
		(Teams.IsMuted, Teams.IsCameraOn, Teams.IsHandRaised, Teams.IsChatOpen, Teams.IsPeopleOpen) = (false, true, true, true, true);
		await StartAsync();

		await AssertSucceedsAsync(action, mode, state);

		Assert.That(Teams.Presses, Has.Count.EqualTo(1));
	}

	[TestCase("microphone", "mute", "muted")]
	[TestCase("camera", "off", "off")]
	[TestCase("raise-hand", "lower", "lowered")]
	[TestCase("chat-panel", "close", "inactive")]
	[TestCase("people-panel", "close", "inactive")]
	[TestCase("screen-share", "stop", "not-sharing")]
	public async Task Asking_for_the_current_state_presses_nothing(string action, string mode, string state)
	{
		await StartAsync();

		await AssertSucceedsAsync(action, mode, state);

		Assert.That(Teams.Presses, Is.Empty);
	}

	[Test]
	public async Task Two_quick_toggles_undo_each_other()
	{
		await StartAsync();

		await Task.WhenAll(ExecuteAsync("microphone", "toggle"), ExecuteAsync("microphone", "toggle"));

		Assert.That(Teams.Presses, Has.Count.EqualTo(2));
		Assert.That(Teams.IsMuted, Is.True);
	}

	[Test]
	public async Task Quick_hand_presses_are_spaced_out_so_Teams_takes_each()
	{
		await StartAsync();

		await AssertSucceedsAsync("raise-hand", "toggle", "raised");
		await AssertSucceedsAsync("raise-hand", "toggle", "lowered");
		await AssertSucceedsAsync("raise-hand", "raise", "raised");
	}

	[Test]
	public async Task A_pinned_hand_is_opened_and_closed()
	{
		Teams.IsHandPinned = true;
		await StartAsync();

		await AssertSucceedsAsync("raise-hand", "toggle", "raised", press: false);
		await AssertSucceedsAsync("raise-hand", "toggle", "lowered", press: false);

		Assert.That(Teams.Presses[0], Is.EqualTo("raisehands-button:Expand"));
	}

	[TestCase("like", "like-button")]
	[TestCase("love", "heart-button")]
	[TestCase("applause", "applause-button")]
	[TestCase("laugh", "laugh-button")]
	[TestCase("surprised", "surprised-button")]
	public async Task A_reaction_is_sent_but_cannot_be_confirmed(string reaction, string button)
	{
		await StartAsync();

		var result = await ExecuteAsync("reaction", reaction, "reaction");

		Assert.That(result.Status, Is.EqualTo("Accepted"));
		Assert.That(Teams.Presses, Is.EqualTo(new[] { button + ":Menu" }));
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task Starting_a_share_shows_Teams_and_opens_the_picker(bool keepsToolbar)
	{
		Teams.PickerKeepsToolbar = keepsToolbar;
		await StartAsync();

		var result = await ExecuteAsync("screen-share", "toggle");

		Assert.That(result.Status, Is.EqualTo("Succeeded"));
		Assert.That(Teams.Presses, Is.EqualTo(new[] { "Show", "share-button:Expand" }));
	}

	[Test]
	public async Task An_open_picker_is_not_opened_again()
	{
		Teams.PickerKeepsToolbar = true;
		await StartAsync();
		await ExecuteAsync("screen-share", "toggle");
		Teams.Presses.Clear();

		var result = await ExecuteAsync("screen-share", "toggle");

		Assert.That(result.Status, Is.EqualTo("Succeeded"));
		Assert.That(Teams.Presses, Is.Empty);
	}

	[TestCase("toggle")]
	[TestCase("stop")]
	public async Task A_running_share_is_stopped(string mode)
	{
		Teams.IsSharing = true;
		await StartAsync();

		await AssertSucceedsAsync("screen-share", mode, "not-sharing");

		Assert.That(Teams.IsSharing, Is.False);
	}

	[Test]
	public async Task Leaving_while_sharing_stops_the_share_first()
	{
		Teams.IsSharing = true;
		await StartAsync();

		var result = await ExecuteAsync("leave-call");

		Assert.That(result.Status, Is.EqualTo("Succeeded"));
		Assert.That(Teams.Presses, Is.EqualTo(new[] { "share-button:Expand", "hangup-button:Invoke" }));
		Assert.That(Teams.IsInCall, Is.False);
	}

	[TestCase("microphone", "mute")]
	[TestCase("screen-share", "stop")]
	[TestCase("leave-call", null)]
	public async Task Nothing_works_without_a_call(string action, string? mode)
	{
		Teams.IsInCall = false;
		await StartAsync();
		await AssertFailsAsync(action, mode, ActionErrorCodes.Unavailable);

		Teams.IsRunning = false;
		await AssertFailsAsync(action, mode, ActionErrorCodes.NotConnected);
		Assert.That(Teams.Presses, Is.Empty);
	}

	[Test]
	public async Task An_open_picker_blocks_presses_instead_of_guessing()
	{
		await StartAsync();
		await ExecuteAsync("screen-share", "toggle");
		Teams.Presses.Clear();

		await AssertFailsAsync("microphone", "mute", ActionErrorCodes.Unavailable);

		Assert.That(Teams.Presses, Is.Empty);
	}

	[Test]
	public async Task An_explicit_mode_with_an_unknown_state_presses_nothing()
	{
		Teams.IsGerman = true;
		await StartAsync();

		await AssertFailsAsync("microphone", "mute", ActionErrorCodes.NotConfigured);

		Assert.That(Teams.Presses, Is.Empty);
	}

	[Test]
	public async Task A_toggle_with_an_unknown_state_is_not_reported_as_confirmed()
	{
		Teams.IsGerman = true;
		await StartAsync();

		var result = await ExecuteAsync("microphone", "toggle");

		Assert.That(result.Status, Is.EqualTo("Accepted"));
		Assert.That(Teams.IsMuted, Is.False);
	}

	[TestCase("chat-panel", "open", TeamsControls.Chat)]
	[TestCase("raise-hand", "toggle", TeamsControls.ReactionMenu)]
	[TestCase("reaction", "like", TeamsControls.ReactionMenu)]
	public async Task A_button_removed_from_the_toolbar_is_reported(string action, string value, string removed)
	{
		Teams.RemovedButtons.Add(removed);
		await StartAsync();

		var result = await ExecuteAsync(action, value, action == "reaction" ? "reaction" : "mode");

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.Unavailable));
	}

	[TestCase("microphone", "toggle")]
	[TestCase("screen-share", "toggle")]
	[TestCase("leave-call", null)]
	public async Task A_press_without_effect_is_a_timeout(string action, string? mode)
	{
		Teams.IgnoresPresses = true;
		await StartAsync();

		await AssertFailsAsync(action, mode, ActionErrorCodes.Timeout);
	}

	[TestCase("microphone", "unmute")]
	[TestCase("screen-share", "toggle")]
	[TestCase("leave-call", null)]
	public async Task A_button_Teams_turned_off_is_reported(string action, string? mode)
	{
		Teams.HasDisabledButtons = true;
		await StartAsync();

		await AssertFailsAsync(action, mode, ActionErrorCodes.Unavailable);
	}

	[Test]
	public async Task A_failing_Teams_is_a_provider_error()
	{
		await StartAsync();
		Teams.Failure = new TeamsAutomationException("broken");

		await AssertFailsAsync("microphone", "mute", ActionErrorCodes.ProviderError);
	}

	[TestCase("microphone", "loud", "mode")]
	[TestCase("screen-share", "start", "mode")]
	[TestCase("reaction", "wave", "reaction")]
	public async Task An_unknown_choice_is_refused(string action, string value, string parameter)
	{
		await StartAsync();

		var result = await ExecuteAsync(action, value, parameter);

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
	}

	[Test]
	public async Task Every_action_has_an_unavailable_state_outside_a_call()
	{
		Teams.IsInCall = false;
		await StartAsync();

		foreach (var action in new[]
			{ "microphone", "camera", "raise-hand", "screen-share", "chat-panel", "people-panel", "reaction", "leave-call" })
		{
			var state = (await Harness.Actions.GetActionStateAsync(action)).DataAs<ActionStateResult>();
			Assert.That(state!.ActiveStateId, Is.EqualTo("unavailable"), action);
			Assert.That(state.States.Select(definition => definition.Id), Does.Contain("unavailable"), action);
		}
	}

	private async Task AssertSucceedsAsync(string action, string mode, string state, bool press = true)
	{
		var result = await ExecuteAsync(action, mode);

		Assert.That(result.Status, Is.EqualTo("Succeeded"), result.ErrorCode);
		Assert.That(result.ExpectedStateId, Is.EqualTo(state));
		if (press)
		{
			var reported = (await Harness.Actions.GetActionStateAsync(action)).DataAs<ActionStateResult>();
			Assert.That(reported!.ActiveStateId, Is.EqualTo(state));
		}
	}

	private async Task AssertFailsAsync(string action, string? mode, string code)
	{
		var result = await ExecuteAsync(action, mode);

		Assert.That(result.ErrorCode, Is.EqualTo(code));
	}

	private async Task<Result> ExecuteAsync(string action, string? value = null, string parameter = "mode")
	{
		var parameters = value is null ? [] : new Dictionary<string, object?> { [parameter] = value };
		var outcome = await PumpAsync(Harness.Actions.ExecuteAsync(action, parameters));
		if (!outcome.Succeeded)
		{
			return new Result("Failed", outcome.Error!.Code, null);
		}

		var data = outcome.DataAs<ActionExecuteResult>()!;
		return new Result(data.Accepted ? "Accepted" : "Succeeded", null, data.ExpectedStateId);
	}

	private sealed record Result(string Status, string? ErrorCode, string? ExpectedStateId);
}
