using FuSan21.TeamsPlugin.Teams;
using NUnit.Framework;
using static FuSan21.TeamsPlugin.Tests.Teams.Readings;

namespace FuSan21.TeamsPlugin.Tests.Teams;

public sealed class TeamsStateReaderTests
{
	private readonly List<CallEvent> _events = [];
	private TeamsState _state = TeamsState.Initial;
	private TeamsLabels _labels = TeamsLabels.English;
	private DateTimeOffset _now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

	private TeamsSnapshot Snapshot => _state.Snapshot;

	[SetUp]
	public void Reset()
	{
		_events.Clear();
		_state = TeamsState.Initial;
		_labels = TeamsLabels.English;
	}

	[Test]
	public void Teams_that_is_not_running_is_reported_as_such()
	{
		Read(TeamsReading.NotRunning);

		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.NotRunning));
	}

	[Test]
	public void Teams_without_a_call_is_idle()
	{
		Read(Of(HomeWindow()));
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.Idle));

		Read(Of());
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.Idle), "in the tray");
	}

	[Test]
	public void A_quiet_call_has_every_value_off()
	{
		Read(Of(MeetingWindow(), HomeWindow()));

		Assert.Multiple(() =>
		{
			Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.InCall));
			Assert.That(Snapshot.IsMuted, Is.True);
			Assert.That(Snapshot.IsCameraOn, Is.False);
			Assert.That(Snapshot.IsHandRaised, Is.False);
			Assert.That(Snapshot.IsSharing, Is.False);
			Assert.That(Snapshot.IsChatOpen, Is.False);
			Assert.That(Snapshot.IsPeopleOpen, Is.False);
			Assert.That(Snapshot.IsControllable, Is.True);
		});
	}

	[Test]
	public void An_active_call_has_every_value_on()
	{
		Read(Of(
			SharingBarWindow(),
			MeetingWindow(microphone: "Mute mic", camera: "Turn camera off", hand: HandUp, sharing: true, chatOpen: true, peopleOpen: true)));

		Assert.Multiple(() =>
		{
			Assert.That(Snapshot.IsMuted, Is.False);
			Assert.That(Snapshot.IsCameraOn, Is.True);
			Assert.That(Snapshot.IsHandRaised, Is.True);
			Assert.That(Snapshot.IsSharing, Is.True);
			Assert.That(Snapshot.IsChatOpen, Is.True);
			Assert.That(Snapshot.IsPeopleOpen, Is.True);
		});
	}

	[Test]
	public void The_meeting_window_is_preferred_over_the_compact_view()
	{
		Read(Of(CompactWindow(), MeetingWindow(chatOpen: true)));

		Assert.That(_state.Call!.CurrentWindow, Is.EqualTo(Meeting));
		Assert.That(Snapshot.IsChatOpen, Is.True);
	}

	[TestCase("Raise your hand", false)]
	[TestCase("Lower your hand", true)]
	public void The_compact_view_alone_still_gives_the_hand(string text, bool raised)
	{
		Read(Of(CompactWindow(hand: text)));

		Assert.That(Snapshot.IsHandRaised, Is.EqualTo(raised));
		Assert.That(Snapshot.IsChatOpen, Is.Null, "the compact view has no chat button");
	}

	[Test]
	public void A_pinned_hand_button_takes_over_from_the_reaction_button()
	{
		Read(Of(MeetingWindow(hand: "Send a reaction. Has context menu")
			.With(TeamsControls.Hand, Button("Raise", "Lower your hand. Has context menu"))));

		Assert.That(Snapshot.IsHandRaised, Is.True);
	}

	[Test]
	public void Buttons_removed_from_the_toolbar_are_unknown()
	{
		Read(Of(MeetingWindow().Without(TeamsControls.Chat, TeamsControls.People, TeamsControls.ReactionMenu, TeamsControls.Camera)));

		Assert.Multiple(() =>
		{
			Assert.That(Snapshot.IsChatOpen, Is.Null);
			Assert.That(Snapshot.IsPeopleOpen, Is.Null);
			Assert.That(Snapshot.IsHandRaised, Is.Null);
			Assert.That(Snapshot.IsCameraOn, Is.Null);
			Assert.That(Snapshot.Buttons, Is.EqualTo(CallButtons.Microphone | CallButtons.Share));
		});
	}

	[Test]
	public void An_unknown_microphone_text_asks_for_calibration_after_a_while()
	{
		var reading = Of(MeetingWindow(microphone: "Stummschaltung aufheben"));
		Read(reading);
		Assert.That(Snapshot.IsMuted, Is.Null);
		Assert.That(Snapshot.NeedsCalibration, Is.False);

		Read(reading, TeamsStateReader.UnknownLabelDelay);
		Assert.That(Snapshot.NeedsCalibration, Is.True);
	}

	[Test]
	public void Calibrated_texts_are_understood_next_to_english()
	{
		_labels = _labels with { Muted = _labels.Muted.With("Stummschalten", "Stummschaltung aufheben") };

		Read(Of(MeetingWindow(microphone: "Stummschaltung aufheben")));
		Assert.That(Snapshot.IsMuted, Is.True);

		Read(Of(MeetingWindow(microphone: "Mute mic")));
		Assert.That(Snapshot.IsMuted, Is.False);
	}

	[Test]
	public void The_first_reading_announces_nothing_and_has_no_start()
	{
		Read(Of(MeetingWindow()));

		Assert.That(_events, Is.Empty);
		Assert.That(Snapshot.CallStartedAt, Is.Null);
	}

	[Test]
	public void A_call_from_idle_starts_now_and_ends_with_its_duration()
	{
		Read(Of(HomeWindow()));
		Read(Of(MeetingWindow()), Seconds(1));
		var started = _now;
		Read(Of(MeetingWindow()), Seconds(30));
		End(Of(HomeWindow()));

		Assert.That(_events, Is.EqualTo(new[]
		{
			new CallEvent(CallEventKind.Started),
			new CallEvent(CallEventKind.Ended, Seconds(30))
		}));
		Assert.That(started, Is.EqualTo(_now - Seconds(30) - Seconds(1) - TeamsStateReader.CallEndDelay));
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.Idle));
	}

	[Test]
	public void A_call_joined_while_Teams_was_starting_is_announced()
	{
		Read(TeamsReading.NotRunning);
		Read(Of(MeetingWindow()), Seconds(3));

		Assert.That(_events.Single().Kind, Is.EqualTo(CallEventKind.Started));
	}

	[Test]
	public void A_call_first_seen_running_ends_without_a_duration()
	{
		Read(Of(MeetingWindow()));
		End(Of(HomeWindow()));

		Assert.That(_events, Is.EqualTo(new[] { new CallEvent(CallEventKind.Ended) }));
	}

	[Test]
	public void Fast_rereads_during_a_toolbar_redraw_do_not_end_the_call()
	{
		Read(Of(MeetingWindow()));
		for (var read = 0; read < 5; read++)
		{
			Read(Of(MeetingWindow().Without(TeamsControls.Leave)), TimeSpan.FromMilliseconds(100));
		}

		Assert.That(_events, Is.Empty);
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.InCall));
		Assert.That(Snapshot.IsControllable, Is.False);

		Read(Of(MeetingWindow()), TimeSpan.FromMilliseconds(100));
		Assert.That(Snapshot.IsControllable, Is.True);
	}

	[Test]
	public void Teams_closing_ends_the_call_at_once()
	{
		Read(Of(MeetingWindow()));
		Read(TeamsReading.NotRunning, Seconds(1));

		Assert.That(_events.Single().Kind, Is.EqualTo(CallEventKind.Ended));
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.NotRunning));
	}

	[Test]
	public void An_open_share_picker_keeps_the_call_and_its_last_values()
	{
		Read(Of(MeetingWindow(microphone: "Mute mic")));
		Read(Of(CoveredWindow(), HomeWindow()), Seconds(20));

		Assert.Multiple(() =>
		{
			Assert.That(_events, Is.Empty);
			Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.InCall));
			Assert.That(Snapshot.IsCovered, Is.True);
			Assert.That(Snapshot.IsMuted, Is.False);
		});
	}

	[Test]
	public void A_toolbar_covered_for_long_makes_the_values_unknown_but_not_the_call_ended()
	{
		Read(Of(HomeWindow()));
		Read(Of(MeetingWindow()), Seconds(1));
		_events.Clear();
		Read(Of(CoveredWindow()), Seconds(1));
		Read(Of(CoveredWindow()), TeamsStateReader.CoveredLimit);

		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.ControlsHidden));
		Assert.That(Snapshot.IsMuted, Is.Null);
		Assert.That(Snapshot.IsUnreadable, Is.False, "an open picker is not a problem to report");

		Read(Of(MeetingWindow()), Seconds(5));
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.InCall));
		Assert.That(Snapshot.CallStartedAt, Is.Not.Null);
		Assert.That(_events, Is.Empty);
	}

	[Test]
	public void The_duration_ends_where_the_toolbar_was_last_seen()
	{
		Read(Of(HomeWindow()));
		Read(Of(MeetingWindow()), Seconds(1));
		Read(Of(MeetingWindow()), Seconds(10));
		Read(Of(CoveredWindow()), Seconds(1));
		Read(Of(CoveredWindow()), Seconds(40));
		End(Of(HomeWindow()));

		Assert.That(_events[^1], Is.EqualTo(new CallEvent(CallEventKind.Ended, Seconds(10))));
	}

	[Test]
	public void An_unreadable_meeting_window_does_not_end_the_call()
	{
		Read(Of(MeetingWindow()));
		Read(Of(UnreadableWindow(Meeting), HomeWindow()), Seconds(5));

		Assert.That(_events, Is.Empty);
		Assert.That(Snapshot.IsCovered, Is.True);
	}

	[Test]
	public void Another_unreadable_window_does_not_keep_a_finished_call_alive()
	{
		Read(Of(MeetingWindow(), UnreadableWindow(Home)));
		End(Of(UnreadableWindow(Home)));

		Assert.That(_events.Single().Kind, Is.EqualTo(CallEventKind.Ended));
	}

	[Test]
	public void Restoring_a_minimized_meeting_with_an_open_menu_keeps_the_call()
	{
		Read(Of(MeetingWindow()));
		Read(Of(CompactWindow(), CoveredWindow()), Seconds(1));
		Assert.That(_state.Call!.CurrentWindow, Is.EqualTo(Compact));
		Assert.That(_state.IsMainWindowCovered, Is.True);
		Assert.That(Snapshot.IsControllable, Is.True, "the compact view still works");

		Read(Of(CoveredWindow()), Seconds(5));
		Read(Of(MeetingWindow()), Seconds(5));

		Assert.That(_events, Is.Empty);
		Assert.That(_state.Call!.CurrentWindow, Is.EqualTo(Meeting));
	}

	[Test]
	public void A_leftover_compact_window_does_not_keep_a_finished_call_alive()
	{
		Read(Of(CompactWindow(), MeetingWindow()));
		End(Of(CoveredWindow(Compact), HomeWindow()));

		Assert.That(_events.Single().Kind, Is.EqualTo(CallEventKind.Ended));
	}

	[Test]
	public void With_two_calls_the_first_one_stays_followed()
	{
		Read(Of(MeetingWindow()));
		Read(Of(MeetingWindow(SecondMeeting, microphone: "Mute mic"), MeetingWindow()), Seconds(1));
		Assert.That(_state.Call!.CurrentWindow, Is.EqualTo(Meeting));

		Read(Of(MeetingWindow(SecondMeeting), CoveredWindow()), Seconds(1));
		Assert.That(Snapshot.IsCovered, Is.True, "a menu in the first call must not switch to the second");

		Read(Of(MeetingWindow(SecondMeeting)), Seconds(1));
		Assert.That(_state.Call!.CurrentWindow, Is.EqualTo(SecondMeeting));
		Assert.That(_events, Is.Empty);
	}

	[Test]
	public void Windows_without_controls_are_hidden_only_after_a_while()
	{
		Read(Of(CoveredWindow(Home)));
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.Idle));

		Read(Of(CoveredWindow(Home)), TeamsStateReader.HiddenDelay);
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.ControlsHidden));
		Assert.That(Snapshot.IsUnreadable, Is.True);

		Read(Of(MeetingWindow()), Seconds(1));
		Assert.That(_events, Is.Empty, "the call may have been running all along");
		Assert.That(Snapshot.CallStartedAt, Is.Null);
	}

	[Test]
	public void Windows_that_stay_unreadable_are_reported_as_hidden()
	{
		Read(Of(UnreadableWindow(Home)));
		Read(Of(UnreadableWindow(Home)), TeamsStateReader.HiddenDelay);

		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.ControlsHidden));
	}

	[TestCase(true)]
	[TestCase(false)]
	public void A_call_under_a_menu_at_the_first_reading_is_not_announced(bool isReadable)
	{
		Read(Of(isReadable ? CoveredWindow() : UnreadableWindow(Meeting), HomeWindow()));
		Read(Of(MeetingWindow(), HomeWindow()), Seconds(3));

		Assert.That(_events, Is.Empty);
		Assert.That(Snapshot.CallStartedAt, Is.Null);
	}

	[Test]
	public void A_window_that_never_becomes_readable_does_not_silence_later_calls()
	{
		Read(Of(CoveredWindow(Home)));
		Read(Of(CoveredWindow(Home), HomeWindow()), TeamsStateReader.HiddenDelay);
		Read(Of(CoveredWindow(Home), MeetingWindow()), Seconds(1));

		Assert.That(_events.Single().Kind, Is.EqualTo(CallEventKind.Started));
	}

	[Test]
	public void A_call_joined_while_a_window_is_still_loading_is_announced()
	{
		Read(Of(HomeWindow()));
		Read(Of(CoveredWindow(Meeting)), Seconds(1));
		Read(Of(MeetingWindow()), Seconds(2));

		Assert.That(_events.Single().Kind, Is.EqualTo(CallEventKind.Started));
	}

	[TestCase("Elapsed time 04:04", "Elapsed time 04:05", 245)]
	[TestCase("Verstrichene Zeit 1:02:02", "Verstrichene Zeit 1:02:03", 3723)]
	[TestCase("Elapsed time --:--", "Elapsed time 00:01", 1)]
	public void The_Teams_timer_gives_the_start_of_a_running_call(string before, string after, int seconds)
	{
		Read(Of(MeetingWindow(timer: before)));
		Read(Of(MeetingWindow(timer: after)), Seconds(1));

		Assert.That(Snapshot.CallStartedAt, Is.EqualTo(_now - Seconds(seconds)));
	}

	[Test]
	public void The_start_moves_only_when_the_timer_disagrees()
	{
		Read(Of(MeetingWindow(timer: "Elapsed time 00:09")));
		Read(Of(MeetingWindow(timer: "Elapsed time 00:10")), Seconds(1));
		var start = Snapshot.CallStartedAt;

		Read(Of(MeetingWindow(timer: "Elapsed time 00:11")), Seconds(2));
		Assert.That(Snapshot.CallStartedAt, Is.EqualTo(start));

		Read(Of(MeetingWindow(timer: "Elapsed time 00:01")), Seconds(1));
		Assert.That(Snapshot.CallStartedAt, Is.EqualTo(_now - Seconds(1)));
	}

	[Test]
	public void A_timer_frozen_in_a_minimized_window_does_not_hold_the_call_time()
	{
		Read(Of(MeetingWindow(timer: "Elapsed time 00:09")));
		Read(Of(MeetingWindow(timer: "Elapsed time 00:10")), Seconds(1));
		var start = Snapshot.CallStartedAt;

		Read(Of(MeetingWindow(timer: "Elapsed time 00:10"), CompactWindow()), Seconds(60));
		Assert.That(Snapshot.CallStartedAt, Is.EqualTo(start));

		Read(Of(MeetingWindow(timer: "Elapsed time 01:12")), Seconds(2));
		Assert.That(Snapshot.CallStartedAt, Is.EqualTo(start));
	}

	[Test]
	public void A_frozen_timer_at_the_first_reading_gives_no_start()
	{
		Read(Of(MeetingWindow(timer: "Elapsed time 00:10"), CompactWindow()));
		Read(Of(MeetingWindow(timer: "Elapsed time 00:10"), CompactWindow()), Seconds(60));

		Assert.That(Snapshot.CallStartedAt, Is.Null);
	}

	[Test]
	public void After_a_restart_the_same_call_keeps_its_start_silently()
	{
		Read(Of(HomeWindow()));
		Read(Of(MeetingWindow()), Seconds(1));
		var start = Snapshot.CallStartedAt;
		_events.Clear();

		Restart();
		Read(Of(CoveredWindow()), Seconds(1));
		Read(Of(MeetingWindow()), Seconds(1));

		Assert.That(Snapshot.CallStartedAt, Is.EqualTo(start));
		Assert.That(_events, Is.Empty);
	}

	[Test]
	public void After_a_restart_changes_that_were_missed_are_not_announced()
	{
		Read(Of(MeetingWindow()));
		Restart();
		Read(Of(HomeWindow()), Seconds(60));
		Assert.That(Snapshot.Status, Is.EqualTo(TeamsStatus.Idle));

		Restart();
		Read(Of(MeetingWindow(SecondMeeting)), Seconds(60));
		Assert.That(Snapshot.CallStartedAt, Is.Null);
		Assert.That(_events, Is.Empty);
	}

	private static TimeSpan Seconds(double value) => TimeSpan.FromSeconds(value);

	private void Restart() => _state = _state with { IsUnobserved = true };

	private void End(TeamsReading reading)
	{
		Read(reading, Seconds(1));
		Read(reading, TeamsStateReader.CallEndDelay);
	}

	private void Read(TeamsReading reading, TimeSpan after = default)
	{
		_now += after;
		(_state, var callEvent) = TeamsStateReader.Next(_state, reading, _labels, _now);
		if (callEvent is not null)
		{
			_events.Add(callEvent);
		}
	}
}
