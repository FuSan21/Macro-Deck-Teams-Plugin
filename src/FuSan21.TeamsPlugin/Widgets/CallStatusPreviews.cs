using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Previews;
using MacroDeck.Ui.Runtime;

namespace FuSan21.TeamsPlugin.Widgets;

/// <summary>Previews have no access to the bundled icons, so they show the states in words.</summary>
internal static class CallStatusPreviews
{
	private static readonly TeamsSnapshot _call = new(TeamsStatus.InCall)
	{
		IsMuted = true,
		IsCameraOn = false,
		CallStartedAt = DateTimeOffset.UtcNow - new TimeSpan(0, 12, 34)
	};

	[UiPreview("In a call", Profile = UiPreviewProfiles.Widget)]
	public static UiElement InCall() => Build(_call);

	[UiPreview("Long call", Profile = UiPreviewProfiles.Widget)]
	public static UiElement LongCall()
		=> Build(_call with { IsMuted = false, IsCameraOn = true, CallStartedAt = DateTimeOffset.UtcNow - new TimeSpan(3, 25, 45) });

	[UiPreview("Unknown start", Profile = UiPreviewProfiles.Widget)]
	public static UiElement UnknownStart() => Build(_call with { CallStartedAt = null });

	[UiPreview("Unknown language", Profile = UiPreviewProfiles.Widget)]
	public static UiElement UnknownLanguage() => Build(_call with { IsMuted = null, IsCameraOn = null });

	[UiPreview("No call", Profile = UiPreviewProfiles.Widget)]
	public static UiElement Idle() => Build(new TeamsSnapshot(TeamsStatus.Idle));

	[UiPreview("Teams closed", Profile = UiPreviewProfiles.Widget)]
	public static UiElement NotRunning() => Build(new TeamsSnapshot(TeamsStatus.NotRunning));

	[UiPreview("Controls hidden", Profile = UiPreviewProfiles.Widget)]
	public static UiElement Hidden() => Build(new TeamsSnapshot(TeamsStatus.ControlsHidden));

	private static UiElement Build(TeamsSnapshot snapshot)
		=> CallStatusView.Build(
			new UiState<TeamsSnapshot>(snapshot), new UiState<CallIcons?>(null), UiSize.FromBasis(0.08));
}
