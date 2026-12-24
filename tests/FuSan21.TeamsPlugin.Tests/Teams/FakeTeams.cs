using FuSan21.TeamsPlugin.Teams;

namespace FuSan21.TeamsPlugin.Tests.Teams;

/// <summary>A Teams that reacts to presses the way the live client did in the probe.</summary>
internal sealed class FakeTeams : ITeamsAutomation
{
	private readonly Lock _gate = new();
	private bool _pickerOpen;
	private DateTimeOffset _lastHandPress = DateTimeOffset.MinValue;

	public required TimeProvider Clock { get; init; }

	public bool IsRunning { get; set; } = true;

	public bool IsInCall { get; set; } = true;

	public bool IsMuted { get; set; } = true;

	public bool IsCameraOn { get; set; }

	public bool IsHandRaised { get; set; }

	public bool IsSharing { get; set; }

	/// <summary>The user's Teams setting to confirm every leave.</summary>
	public bool AsksBeforeLeaving { get; set; }

	/// <summary>Teams asks something else than expected when leaving.</summary>
	public bool AsksUnknownQuestion { get; set; }

	public bool IsChatOpen { get; set; }

	public bool IsPeopleOpen { get; set; }

	public bool IsHandPinned { get; set; }

	public bool IsGerman { get; set; }

	/// <summary>Presses are accepted, but nothing changes.</summary>
	public bool IgnoresPresses { get; set; }

	/// <summary>The picker leaves the toolbar readable, as it does after the meeting window was restored.</summary>
	public bool PickerKeepsToolbar { get; set; }

	public bool HasDisabledButtons { get; set; }

	/// <summary>Runs when a disabled button is pressed, to change Teams between two attempts.</summary>
	public Action? OnDisabledPress { get; set; }

	/// <summary>Runs after an accepted press.</summary>
	public Action? OnPressed { get; set; }

	public Exception? Failure { get; set; }

	public HashSet<string> RemovedButtons { get; } = [];

	/// <summary>Replaces the simulated windows.</summary>
	public TeamsReading? Override { get; set; }

	public List<string> Presses { get; } = [];

	public int Reads { get; private set; }

	public Task<TeamsReading> ReadAsync(CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		lock (_gate)
		{
			Reads++;
			return Failure is { } failure
				? Task.FromException<TeamsReading>(failure)
				: Task.FromResult(Override ?? Read());
		}
	}

	public Task<PressOutcome> PressAsync(nint window, string controlId, PressKind kind, CancellationToken cancellationToken)
	{
		lock (_gate)
		{
			var control = Read().Windows.SingleOrDefault(candidate => candidate.Handle == window)?.Controls.GetValueOrDefault(controlId);
			var isOffered = kind == PressKind.Invoke ? control?.CanInvoke == true : control?.Expanded is not null;
			if (isOffered && HasDisabledButtons)
			{
				OnDisabledPress?.Invoke();
				return Task.FromResult(PressOutcome.Disabled);
			}

			var outcome = isOffered ? Press(controlId, kind.ToString()) : PressOutcome.Missing;
			OnPressed?.Invoke();
			return Task.FromResult(outcome);
		}
	}

	public Task<PressOutcome> PressInReactionMenuAsync(nint window, string controlId, CancellationToken cancellationToken)
	{
		lock (_gate)
		{
			return Task.FromResult(RemovedButtons.Contains(TeamsControls.ReactionMenu)
				? PressOutcome.Missing
				: Press(controlId, "Menu"));
		}
	}

	public Task<PressOutcome> LeaveAsync(nint window, CancellationToken cancellationToken)
	{
		lock (_gate)
		{
			if (HasDisabledButtons || AsksUnknownQuestion)
			{
				return Task.FromResult(HasDisabledButtons ? PressOutcome.Disabled : PressOutcome.Unanswered);
			}

			var outcome = Press(TeamsControls.Leave, "Leave");
			OnPressed?.Invoke();
			return Task.FromResult(outcome);
		}
	}

	public Task ShowWindowAsync(nint window, CancellationToken cancellationToken)
	{
		Presses.Add("Show");
		return Task.CompletedTask;
	}

	private PressOutcome Press(string controlId, string how)
	{
		Presses.Add($"{controlId}:{how}");
		if (IgnoresPresses)
		{
			return PressOutcome.Pressed;
		}

		switch (controlId)
		{
			case TeamsControls.Microphone:
				IsMuted = !IsMuted;
				break;
			case TeamsControls.Camera:
				IsCameraOn = !IsCameraOn;
				break;
			case TeamsControls.Hand:
				// The live client ignores a hand press that comes too soon after the last one.
				if (Clock.GetUtcNow() - _lastHandPress >= TimeSpan.FromMilliseconds(500))
				{
					IsHandRaised = !IsHandRaised;
				}

				_lastHandPress = Clock.GetUtcNow();
				break;
			case TeamsControls.Chat:
				IsChatOpen = how == nameof(PressKind.Expand);
				break;
			case TeamsControls.People:
				IsPeopleOpen = how == nameof(PressKind.Expand);
				break;
			case TeamsControls.Share when IsSharing:
				IsSharing = false;
				break;
			case TeamsControls.Share:
				_pickerOpen = true;
				break;
			case TeamsControls.Leave:
				(IsInCall, IsSharing) = (false, false);
				break;
		}

		return PressOutcome.Pressed;
	}

	private TeamsReading Read()
	{
		if (!IsRunning)
		{
			return TeamsReading.NotRunning;
		}

		if (!IsInCall)
		{
			return Readings.Of(Readings.HomeWindow());
		}

		if (_pickerOpen && !PickerKeepsToolbar)
		{
			return Readings.Of(Readings.CoveredWindow(), Readings.HomeWindow());
		}

		var meeting = Readings.MeetingWindow(
			microphone: Text(IsMuted, "Unmute mic", "Mute mic", "Mikrofon einschalten", "Mikrofon ausschalten"),
			camera: Text(IsCameraOn, "Turn camera off", "Turn camera on", "Kamera ausschalten", "Kamera einschalten"),
			hand: Text(IsHandRaised, Readings.HandUp, Readings.HandDown, "Hand ist oben", "Hand ist unten"),
			sharing: IsSharing,
			asksBeforeLeaving: AsksBeforeLeaving,
			chatOpen: IsChatOpen,
			peopleOpen: IsPeopleOpen);
		if (IsHandPinned)
		{
			meeting = meeting.With(TeamsControls.Hand, Readings.Button("Raise",
				Text(IsHandRaised, "Lower your hand. Has context menu", "Raise your hand. Has context menu", "Hand senken", "Hand heben")))
				.With(TeamsControls.ReactionMenu, Readings.Expandable("React", "Send a reaction. Has context menu"));
		}

		if (_pickerOpen)
		{
			meeting = meeting.With(TeamsControls.Share, Readings.Expandable("Share", "Share content", expanded: true));
		}

		return Readings.Of(meeting.Without([.. RemovedButtons]), Readings.HomeWindow());
	}

	private string Text(bool isOn, string on, string off, string germanOn, string germanOff)
		=> IsGerman ? isOn ? germanOn : germanOff : isOn ? on : off;
}
