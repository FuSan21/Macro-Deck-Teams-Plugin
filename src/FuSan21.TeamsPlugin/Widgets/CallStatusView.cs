using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.References;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;

namespace FuSan21.TeamsPlugin.Widgets;

/// <summary>Icons of the bundled pack. A missing one is replaced by the state in words.</summary>
internal sealed record CallIcons(UiResource? Microphone, UiResource? MicrophoneOff, UiResource? Camera, UiResource? CameraOff)
{
	public static CallIcons None { get; } = new(null, null, null, null);
}

/// <summary>The call time above the microphone and camera state, or one quiet line outside a call.</summary>
internal static class CallStatusView
{
	// Mid-tones, readable on both the light and the dark tile.
	private const string On = "#1a9150";
	private const string Off = "#e03e3e";

	public static UiElement Build(UiState<TeamsSnapshot> state, CallIcons icons, UiSize padding)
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
		string key, string direction, UiState<TeamsSnapshot> state, CallIcons icons, UiSize padding, double timeSize, double iconSize)
		=> new()
		{
			Key = key,
			Direction = direction,
			Justify = UiComponentJustify.Center,
			Align = UiComponentAlignments.Center,
			// The icons bring their own margin.
			Gap = icons == CallIcons.None ? 0.1 : 0.02,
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
						Direction = icons == CallIcons.None ? UiComponentDirections.Vertical : UiComponentDirections.Horizontal,
						Justify = UiComponentJustify.Center,
						Align = UiComponentAlignments.Center,
						Gap = icons == CallIcons.None ? 0.04 : 0,
						Children =
						[
							Control("microphone", () => !state.Value.IsMuted, icons.Microphone, icons.MicrophoneOff,
								MacroDeckStrings.States.Unmuted(), MacroDeckStrings.States.Muted(), iconSize),
							Control("camera", () => state.Value.IsCameraOn, icons.Camera, icons.CameraOff,
								Strings.Widget.CameraOn(), Strings.Widget.CameraOff(), iconSize)
						]
					}
				}
			]
		};

	private static UiWhen Control(
		string key, Func<bool?> isOn, UiResource? onIcon, UiResource? offIcon, LocalizedString onText, LocalizedString offText, double size)
		=> new()
		{
			Key = key + "-when",
			Condition = () => isOn() is not null,
			Content = () => onIcon is not null && offIcon is not null
				? new UiImage
				{
					Key = key,
					Source = UiValue.From(() => isOn() == true ? onIcon : offIcon),
					Tint = UiValue.From(() => isOn() == true ? On : Off),
					Size = size
				}
				: new UiTextRun
				{
					Key = key,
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
