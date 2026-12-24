namespace FuSan21.TeamsPlugin.Teams;

/// <summary>UI Automation ids of the Teams controls this plugin reads or presses.</summary>
internal static class TeamsControls
{
	public const string Leave = "hangup-button";
	public const string Microphone = "microphone-button";
	public const string Camera = "video-button";
	public const string Share = "share-button";
	public const string ReactionMenu = "reaction-menu-button";
	public const string Hand = "raisehands-button";
	/// <summary>A button that exists only while the reaction menu is open.</summary>
	public const string MenuMarker = "like-button";
	public const string Chat = "chat-button";
	public const string People = "roster-button";
	public const string Duration = "call-duration-custom";

	/// <summary>Every full Teams window has it, unless a menu or the share picker covers the page.</summary>
	public const string Header = "more-options-header";

	public static IReadOnlyList<string> Read { get; } =
		[Leave, Microphone, Camera, Share, ReactionMenu, Hand, Chat, People, Duration, Header];
}
