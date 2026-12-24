using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.References;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;

namespace FuSan21.TeamsPlugin.Widgets;

/// <summary>Icons of the bundled pack. Until they are loaded, the states are shown in words.</summary>
internal sealed record CallIcons(UiResource Microphone, UiResource MicrophoneOff, UiResource Camera, UiResource CameraOff);

/// <summary>The call time above the microphone and camera state, or one quiet line outside a call.</summary>
internal static class CallStatusView
{
	// Mid-tones, readable on both the light and the dark tile.
	private const string On = "#1a9150";
	private const string Off = "#e03e3e";

	public static UiElement Build(UiState<TeamsSnapshot> state, UiState<CallIcons?> icons, UiSize padding)
		=> new UiResponsive
		{
			Key = "call",
			Default = Layout("tile", UiComponentDirections.Vertical, state, icons, padding, timeSize: 0.24, iconSize: 0.38),
			Variants =
			[
				new UiResponsiveVariant
				{
					MinAspect = 1.5,
					Content = Layout("wide", UiComponentDirections.Horizontal, state, icons, padding, timeSize: 0.34, iconSize: 0.48)
				}
			]
		};

	private static UiStack Layout(
		string key, string direction, UiState<TeamsSnapshot> state, UiState<CallIcons?> icons, UiSize padding, double timeSize, double iconSize)
		=> new()
		{
			Key = key,
			Direction = direction,
			Justify = UiComponentJustify.Center,
			Align = UiComponentAlignments.Center,
			Gap = 0.05,
			Padding = padding,
			Children =
			[
				new UiWhen
				{
					Key = "time-when",
					Condition = () => state.Value is { Status: TeamsStatus.InCall, CallStartedAt: not null },
					Content = () => new UiProgressText
					{
						Key = "time",
						Value = UiValue.From(() => UiProgressReference.Advancing(0, state.Value.CallStartedAt ?? DateTimeOffset.UnixEpoch)),
						Format = UiProgressFormats.Elapsed,
						Size = timeSize,
						MinSize = timeSize * 0.6,
						Weight = UiComponentTextWeights.Bold,
						Align = UiComponentAlignments.Center
					}
				},
				new UiWhen
				{
					Key = "line-when",
					Condition = () => state.Value is not { Status: TeamsStatus.InCall, CallStartedAt: not null },
					Content = () => new UiTextRun
					{
						Key = "line",
						Text = UiText.FromLocalized(() => Line(state.Value.Status)),
						Size = 0.15,
						MinSize = 0.1,
						Weight = UiComponentTextWeights.SemiBold,
						Role = UiValue.From(() => state.Value.Status == TeamsStatus.InCall
							? UiComponentTextRoles.Primary
							: UiComponentTextRoles.Secondary),
						Align = UiComponentAlignments.Center,
						Wrap = true,
						MaxLines = 2
					}
				},
				new UiWhen
				{
					Key = "controls-when",
					Condition = () => state.Value.Status == TeamsStatus.InCall,
					Content = () => new UiStack
					{
						Key = "controls",
						Direction = UiValue.From(() => icons.Value is null ? UiComponentDirections.Vertical : UiComponentDirections.Horizontal),
						Justify = UiComponentJustify.Center,
						Align = UiComponentAlignments.Center,
						Gap = 0.03,
						Children =
						[
							Icon("microphone", () => !state.Value.IsMuted, icons, set => set.Microphone, set => set.MicrophoneOff, iconSize),
							Words("microphone", () => !state.Value.IsMuted, icons, MacroDeckStrings.States.Unmuted(), MacroDeckStrings.States.Muted()),
							Icon("camera", () => state.Value.IsCameraOn, icons, set => set.Camera, set => set.CameraOff, iconSize),
							Words("camera", () => state.Value.IsCameraOn, icons, Strings.Widget.CameraOn(), Strings.Widget.CameraOff())
						]
					}
				}
			]
		};

	private static UiWhen Icon(
		string key,
		Func<bool?> isOn,
		UiState<CallIcons?> icons,
		Func<CallIcons, UiResource> onIcon,
		Func<CallIcons, UiResource> offIcon,
		double size)
		=> new()
		{
			Key = key + "-icon-when",
			Condition = () => icons.Value is not null && isOn() is not null,
			Content = () => new UiImage
			{
				Key = key + "-icon",
				Source = UiValue.Optional(() => icons.Value is { } set
					? UiValue.Of(isOn() == true ? onIcon(set) : offIcon(set))
					: UiValue.None<UiResource>()),
				Tint = UiValue.From(() => isOn() == true ? On : Off),
				Size = size
			}
		};

	private static UiWhen Words(
		string key, Func<bool?> isOn, UiState<CallIcons?> icons, LocalizedString onText, LocalizedString offText)
		=> new()
		{
			Key = key + "-words-when",
			Condition = () => icons.Value is null && isOn() is not null,
			Content = () => new UiTextRun
			{
				Key = key + "-words",
				Text = UiText.FromLocalized(() => isOn() == true ? onText : offText),
				Color = UiValue.From(() => isOn() == true ? On : Off),
				Size = 0.12,
				MinSize = 0.08,
				Align = UiComponentAlignments.Center
			}
		};

	private static LocalizedString Line(TeamsStatus status) => status switch
	{
		TeamsStatus.NotRunning => Strings.Widget.NotRunning(),
		TeamsStatus.InCall => Strings.Widget.InCall(),
		TeamsStatus.ControlsHidden => Strings.Widget.Hidden(),
		_ => Strings.Widget.Idle()
	};
}
