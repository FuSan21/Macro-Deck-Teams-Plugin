using FuSan21.TeamsPlugin.Teams;

namespace FuSan21.TeamsPlugin.Tests.Teams;

/// <summary>Readings transcribed from the live probe of Teams 26334.1708.5530.6563, English, 2026-12-25.</summary>
internal static class Readings
{
	public const nint Home = 1;
	public const nint Meeting = 2;
	public const nint Compact = 3;
	public const nint SecondMeeting = 4;
	public const nint SharingBar = 5;

	public const string HandDown = "React or raise your hand. Your hand is not raised. Has context menu";
	public const string HandUp = "React or lower your hand. Your hand is raised. Has context menu";

	public static TeamsReading Of(params WindowReading[] windows) => new(true, windows);

	public static WindowReading HomeWindow() => Window(Home, (TeamsControls.Header, Expandable("Settings and more")));

	public static WindowReading MeetingWindow(
		nint handle = Meeting,
		string microphone = "Unmute mic",
		string camera = "Turn camera on",
		string hand = HandDown,
		string timer = "Elapsed time --:--",
		bool sharing = false,
		bool asksBeforeLeaving = false,
		bool chatOpen = false,
		bool peopleOpen = false)
		=> Window(handle,
			(TeamsControls.Header, Expandable("Settings and more")),
			(TeamsControls.Duration, new ControlReading(timer, "", false, null)),
			(TeamsControls.Microphone, Button(microphone)),
			(TeamsControls.Camera, Button(camera)),
			(TeamsControls.Share, Expandable(sharing ? "Stop sharing" : "Share", sharing ? "" : "Share content")),
			(TeamsControls.ReactionMenu, Expandable("React", hand)),
			(TeamsControls.Chat, Expandable("Chat", "Show conversation. Has context menu", chatOpen)),
			(TeamsControls.People, Expandable("People", "Show participants. Has context menu", peopleOpen)),
			(TeamsControls.Leave, sharing || asksBeforeLeaving ? Expandable("Leave") : Button("Leave")));

	public static WindowReading CompactWindow(string microphone = "Unmute mic", string hand = "Raise your hand")
		=> Window(Compact,
			(TeamsControls.Microphone, Button(microphone)),
			(TeamsControls.Camera, Button("Turn camera on")),
			(TeamsControls.Hand, Button("Raise", hand)),
			(TeamsControls.Share, Expandable("Share", "Share content")),
			(TeamsControls.People, Expandable("People", "Show participants")),
			(TeamsControls.ReactionMenu, Expandable("React", "Send a reaction")),
			(TeamsControls.Leave, Button("Leave")));

	/// <summary>The bar at the top of the screen while sharing. It has call controls, but no Leave button.</summary>
	public static WindowReading SharingBarWindow()
		=> Window(SharingBar,
			(TeamsControls.Microphone, Button("Unmute mic")),
			(TeamsControls.Share, Expandable("Stop sharing")));

	/// <summary>The meeting window while the share picker is open: every known control is gone.</summary>
	public static WindowReading CoveredWindow(nint handle = Meeting) => Window(handle);

	public static WindowReading UnreadableWindow(nint handle)
		=> new(handle, false, new Dictionary<string, ControlReading>());

	public static WindowReading With(this WindowReading window, string id, ControlReading control)
		=> window with { Controls = new Dictionary<string, ControlReading>(window.Controls) { [id] = control } };

	public static WindowReading Without(this WindowReading window, params string[] ids)
		=> window with { Controls = window.Controls.Where(pair => !ids.Contains(pair.Key)).ToDictionary() };

	public static ControlReading Button(string name, string description = "") => new(name, description, true, null);

	public static ControlReading Expandable(string name, string description = "", bool expanded = false)
		=> new(name, description, false, expanded);

	private static WindowReading Window(nint handle, params (string Id, ControlReading Control)[] controls)
		=> new(handle, true, controls.ToDictionary(pair => pair.Id, pair => pair.Control));
}
