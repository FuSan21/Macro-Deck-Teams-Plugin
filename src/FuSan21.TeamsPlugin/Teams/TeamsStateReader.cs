using System.Globalization;
using System.Text.RegularExpressions;

namespace FuSan21.TeamsPlugin.Teams;

/// <summary>Turns readings into state. Pure, so every rule is testable without Teams.</summary>
internal static partial class TeamsStateReader
{
	/// <summary>How long the Leave button must be gone before the call counts as ended. Teams redraws its toolbar.</summary>
	public static readonly TimeSpan CallEndDelay = TimeSpan.FromMilliseconds(700);

	/// <summary>How long the last values are trusted while a menu or the share picker covers the toolbar.</summary>
	public static readonly TimeSpan CoveredLimit = TimeSpan.FromSeconds(60);

	/// <summary>A Teams window exists for a while before its page can be read.</summary>
	public static readonly TimeSpan HiddenDelay = TimeSpan.FromSeconds(10);

	public static readonly TimeSpan UnknownLabelDelay = TimeSpan.FromSeconds(10);

	private static readonly (string Id, CallButtons Button)[] _buttonIds =
	[
		(TeamsControls.Microphone, CallButtons.Microphone),
		(TeamsControls.Camera, CallButtons.Camera),
		(TeamsControls.Share, CallButtons.Share),
		(TeamsControls.Chat, CallButtons.Chat),
		(TeamsControls.People, CallButtons.People),
		(TeamsControls.ReactionMenu, CallButtons.Reactions)
	];

	private static readonly TimeSpan _timerTolerance = TimeSpan.FromSeconds(2);

	public static (TeamsState State, CallEvent? Event) Next(
		TeamsState state, TeamsReading reading, TeamsLabels labels, DateTimeOffset now)
	{
		if (PickCallWindow(reading, state.Call?.MainWindow) is { } window)
		{
			return InCall(state, reading, window, labels, now);
		}

		if (state.Call is not { } call)
		{
			return (WithoutCall(state, reading, now), null);
		}

		if (reading.IsRunning && IsCovered(call, reading))
		{
			return (Covered(state, call, now), null);
		}

		var missingSince = call.MissingSince ?? now;
		if (!state.IsUnobserved && reading.IsRunning && now - missingSince < CallEndDelay)
		{
			return (state with
			{
				Snapshot = state.Snapshot with { IsCovered = true },
				Call = call with { MissingSince = missingSince },
				CallWindows = new HashSet<nint>()
			}, null);
		}

		var ended = WithoutCall(state with { Call = null }, reading, now);
		return (ended, state.IsUnobserved ? null : new CallEvent(CallEventKind.Ended, call.LastSeenAt - call.StartedAt));
	}

	/// <summary>
	/// The meeting window before the compact view, because it has every control and stays readable while
	/// minimized. With two calls, the one already followed, also while a menu covers its toolbar.
	/// </summary>
	public static WindowReading? PickCallWindow(TeamsReading reading, nint? mainWindow)
	{
		var candidates = reading.Windows.Where(window => window.IsCall);
		if (reading.Windows.FirstOrDefault(window => window.Handle == mainWindow) is { } main)
		{
			if (main.IsCall)
			{
				return main;
			}

			if (HidesToolbar(main))
			{
				candidates = candidates.Where(window => !window.HasHeader);
			}
		}

		return candidates.MaxBy(window => window.HasHeader);
	}

	/// <summary>The text that tells whether the hand is raised, unless the hand button has a state of its own.</summary>
	public static string? HandText(WindowReading window)
		=> (window.Controls.GetValueOrDefault(TeamsControls.Hand)
			?? window.Controls.GetValueOrDefault(TeamsControls.ReactionMenu))?.Description;

	private static (TeamsState, CallEvent?) InCall(
		TeamsState state, TeamsReading reading, WindowReading window, TeamsLabels labels, DateTimeOffset now)
	{
		var callWindows = reading.Windows.Where(candidate => candidate.IsCall).Select(candidate => candidate.Handle).ToHashSet();
		var known = state.Call;
		if (state.IsUnobserved && known is not null && !known.Windows.Overlaps(callWindows))
		{
			known = null;
		}

		// A plugin started while a menu covers a running call sees "idle" first and then announces a start.
		var isNew = known is null
			&& !state.IsUnobserved
			&& state.Snapshot.Status is TeamsStatus.Idle or TeamsStatus.NotRunning;
		var isOtherCall = window.HasHeader && known?.MainWindow is { } followed && followed != window.Handle;
		DateTimeOffset? observedStart = isNew ? now : isOtherCall ? null : known?.StartedAt;
		var startedAt = Anchor(window, observedStart, now);
		var call = new TeamsCall(
			window.Handle,
			window.HasHeader ? window.Handle : known?.MainWindow,
			known is null ? callWindows : known.Windows.Union(callWindows).ToHashSet(),
			startedAt,
			now);

		var microphone = window.Controls.GetValueOrDefault(TeamsControls.Microphone);
		var isMuted = microphone is null ? null : labels.Muted.Read(microphone.Name);
		DateTimeOffset? unknownSince = microphone is not null && isMuted is null ? state.UnknownLabelSince ?? now : null;

		var snapshot = new TeamsSnapshot(TeamsStatus.InCall)
		{
			IsMuted = isMuted,
			IsCameraOn = window.Controls.TryGetValue(TeamsControls.Camera, out var camera) ? labels.Camera.Read(camera.Name) : null,
			IsHandRaised = ReadHand(window, labels),
			// While sharing, Leave asks for confirmation and turns from a plain button into an expandable one.
			IsSharing = !window.Controls[TeamsControls.Leave].CanInvoke,
			IsChatOpen = window.Controls.GetValueOrDefault(TeamsControls.Chat)?.Expanded,
			IsPeopleOpen = window.Controls.GetValueOrDefault(TeamsControls.People)?.Expanded,
			Buttons = ReadButtons(window),
			CallStartedAt = startedAt,
			NeedsCalibration = now - unknownSince >= UnknownLabelDelay
		};

		return (new TeamsState(snapshot)
		{
			Call = call,
			CallWindows = callWindows,
			IsMainWindowCovered = reading.Windows.Any(other => other.Handle == call.MainWindow && HidesToolbar(other)),
			IsPickerOpen = snapshot.IsSharing == false
				&& window.Controls.GetValueOrDefault(TeamsControls.Share)?.Expanded == true,
			UnknownLabelSince = unknownSince
		}, isNew ? new CallEvent(CallEventKind.Started) : null);
	}

	private static CallButtons ReadButtons(WindowReading window)
	{
		var buttons = CallButtons.None;
		foreach (var (id, button) in _buttonIds)
		{
			if (window.Controls.ContainsKey(id))
			{
				buttons |= button;
			}
		}

		return window.Controls.GetValueOrDefault(TeamsControls.Hand) switch
		{
			null => buttons,
			{ Expanded: null } => buttons | CallButtons.Hand,
			_ => buttons | CallButtons.PinnedHand
		};
	}

	private static bool? ReadHand(WindowReading window, TeamsLabels labels)
	{
		if (window.Controls.GetValueOrDefault(TeamsControls.Hand)?.Expanded is { } pinned)
		{
			return pinned;
		}

		return HandText(window) is { } text ? labels.Hand.Read(text) : null;
	}

	private static bool IsCovered(TeamsCall call, TeamsReading reading)
		=> reading.Windows.Any(window => HidesToolbar(window)
			&& (call.MainWindow is { } main ? window.Handle == main : call.Windows.Contains(window.Handle)));

	// Only a modal layer (reaction menu, share picker) removes the header. After a call the header stays.
	private static bool HidesToolbar(WindowReading window) => !window.IsReadable || !window.HasHeader;

	private static TeamsState Covered(TeamsState state, TeamsCall call, DateTimeOffset now)
	{
		var since = call.CoveredSince ?? now;
		var snapshot = now - since >= CoveredLimit
			? new TeamsSnapshot(TeamsStatus.ControlsHidden) { IsCovered = true }
			: state.Snapshot with { IsCovered = true };
		return new TeamsState(snapshot)
		{
			Call = call with { CoveredSince = since, MissingSince = null },
			IsMainWindowCovered = true
		};
	}

	private static TeamsState WithoutCall(TeamsState state, TeamsReading reading, DateTimeOffset now)
	{
		if (!reading.IsRunning)
		{
			return new TeamsState(new TeamsSnapshot(TeamsStatus.NotRunning));
		}

		var previous = state.Snapshot.Status == TeamsStatus.ControlsHidden && !state.Snapshot.IsCovered
			? TeamsStatus.ControlsHidden
			: TeamsStatus.Idle;
		if (reading.Windows.Count == 0 || reading.Windows.Any(window => window.HasHeader))
		{
			return new TeamsState(new TeamsSnapshot(TeamsStatus.Idle));
		}

		if (reading.Windows.Any(window => !window.IsReadable))
		{
			return new TeamsState(new TeamsSnapshot(previous)) { HiddenSince = state.HiddenSince };
		}

		var hiddenSince = state.HiddenSince ?? now;
		return new TeamsState(new TeamsSnapshot(
			now - hiddenSince >= HiddenDelay ? TeamsStatus.ControlsHidden : previous)) { HiddenSince = hiddenSince };
	}

	/// <summary>Teams shows its own timer once a second person joined. It wins over our own observation.</summary>
	private static DateTimeOffset? Anchor(WindowReading window, DateTimeOffset? startedAt, DateTimeOffset now)
	{
		if (window.Controls.GetValueOrDefault(TeamsControls.Duration) is not { } timer
			|| ParseTimer(timer.Name) is not { } elapsed)
		{
			return startedAt;
		}

		var anchor = now - elapsed;
		return startedAt is { } known && (known - anchor).Duration() <= _timerTolerance ? known : anchor;
	}

	private static TimeSpan? ParseTimer(string text)
	{
		var match = TimerPattern().Match(text);
		if (!match.Success)
		{
			return null;
		}

		var hours = match.Groups["hours"] is { Success: true } group ? Number(group) : 0;
		return new TimeSpan(hours, Number(match.Groups["minutes"]), Number(match.Groups["seconds"]));

		static int Number(Group group) => int.Parse(group.ValueSpan, CultureInfo.InvariantCulture);
	}

	[GeneratedRegex(@"(?<![0-9:])(?:(?<hours>[0-9]{1,3}):)?(?<minutes>[0-9]{1,2}):(?<seconds>[0-9]{2})(?![0-9:])")]
	private static partial Regex TimerPattern();
}
