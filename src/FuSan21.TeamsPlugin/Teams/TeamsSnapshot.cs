namespace FuSan21.TeamsPlugin.Teams;

internal enum TeamsStatus
{
	NotRunning,
	Idle,
	InCall,
	ControlsHidden
}

/// <summary>The buttons the call window offers. The user can remove most of them from the toolbar.</summary>
[Flags]
internal enum CallButtons
{
	None = 0,
	Microphone = 1,
	Camera = 2,
	Share = 4,
	Chat = 8,
	People = 16,
	Reactions = 32,

	/// <summary>A hand button that is pressed like any other, as in the compact view.</summary>
	Hand = 64,

	/// <summary>A hand button on the toolbar that opens and closes, and so tells its state.</summary>
	PinnedHand = 128
}

/// <summary>The interpreted state of Teams. A null value means unknown, never "off".</summary>
internal sealed record TeamsSnapshot(TeamsStatus Status)
{
	/// <summary>A call is running, but its toolbar is out of reach, so the values are the last ones seen.</summary>
	public bool IsCovered { get; init; }

	public bool? IsMuted { get; init; }

	public bool? IsCameraOn { get; init; }

	public bool? IsHandRaised { get; init; }

	public bool? IsSharing { get; init; }

	public bool? IsChatOpen { get; init; }

	public bool? IsPeopleOpen { get; init; }

	public CallButtons Buttons { get; init; }

	public DateTimeOffset? CallStartedAt { get; init; }

	/// <summary>The microphone button has shown a text that is in no label set for a while.</summary>
	public bool NeedsCalibration { get; init; }

	public bool IsControllable => Status == TeamsStatus.InCall && !IsCovered;

	/// <summary>Teams runs without readable controls and no call explains it.</summary>
	public bool IsUnreadable => Status == TeamsStatus.ControlsHidden && !IsCovered;
}

/// <param name="CurrentWindow">The window that is read and pressed.</param>
/// <param name="MainWindow">The meeting window of the call, null while only its compact view was seen.</param>
/// <param name="Windows">Every window that showed the Leave button during this call.</param>
/// <param name="LastSeenAt">When the Leave button was last seen, which is where the call's duration ends.</param>
internal sealed record TeamsCall(
	nint CurrentWindow,
	nint? MainWindow,
	IReadOnlySet<nint> Windows,
	DateTimeOffset? StartedAt,
	DateTimeOffset LastSeenAt)
{
	public DateTimeOffset? CoveredSince { get; init; }

	public DateTimeOffset? MissingSince { get; init; }
}

/// <summary>What the state reader carries from one reading to the next.</summary>
internal sealed record TeamsState(TeamsSnapshot Snapshot)
{
	public static TeamsState Initial { get; } = new(new TeamsSnapshot(TeamsStatus.NotRunning)) { IsUnobserved = true };

	public TeamsCall? Call { get; init; }

	/// <summary>The next reading is the first one since the watcher started, so it must not announce anything.</summary>
	public bool IsUnobserved { get; init; }

	/// <summary>Windows that show the Leave button in the latest reading.</summary>
	public IReadOnlySet<nint> CallWindows { get; init; } = new HashSet<nint>();

	/// <summary>The share picker or the reaction menu is open in the meeting window, also when the compact view still works.</summary>
	public bool IsMainWindowCovered { get; init; }

	/// <summary>The share picker is open. It covers the toolbar only sometimes, but then the button cannot tell.</summary>
	public bool IsPickerOpen { get; init; }

	public DateTimeOffset? HiddenSince { get; init; }

	public DateTimeOffset? UnknownLabelSince { get; init; }
}

internal enum CallEventKind
{
	Started,
	Ended
}

/// <param name="Duration">Set for an ended call whose start is known.</param>
internal sealed record CallEvent(CallEventKind Kind, TimeSpan? Duration = null);
