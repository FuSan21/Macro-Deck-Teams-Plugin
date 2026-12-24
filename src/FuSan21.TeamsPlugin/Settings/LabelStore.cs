using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Sdk;
using MacroDeck.Sdk.ConfigFlow;

namespace FuSan21.TeamsPlugin.Settings;

/// <summary>The button texts learned by calibration, kept in the plugin's one configuration entry.</summary>
internal static class LabelStore
{
	private const string Microphone = "microphone";
	private const string Camera = "camera";
	private const string Hand = "hand";

	public static Dictionary<string, ConfigFlowValue> ToValues(ButtonTexts whenOff, ButtonTexts whenOn)
	{
		var values = new Dictionary<string, ConfigFlowValue>();
		Add(Microphone, whenOff.Microphone, whenOn.Microphone);
		Add(Camera, whenOff.Camera, whenOn.Camera);
		Add(Hand, whenOff.Hand, whenOn.Hand);
		return values;

		void Add(string name, string? off, string? on)
		{
			// Written even when empty, so an edited entry does not keep a text from an earlier calibration.
			var isUsable = ButtonTexts.Differ(off, on);
			values[OffKey(name)] = ConfigFlowValue.Plain(isUsable ? off! : string.Empty);
			values[OnKey(name)] = ConfigFlowValue.Plain(isUsable ? on! : string.Empty);
		}
	}

	public static async Task<TeamsLabels> ReadAsync(IIntegrationConfig config)
	{
		var labels = TeamsLabels.English;
		if (await config.GetEntriesAsync().ConfigureAwait(false) is not [var entry, ..])
		{
			return labels;
		}

		return new TeamsLabels(
			await ExtendAsync(labels.Muted, Microphone).ConfigureAwait(false),
			await ExtendAsync(labels.Camera, Camera).ConfigureAwait(false),
			await ExtendAsync(labels.Hand, Hand).ConfigureAwait(false));

		async Task<LabelPair> ExtendAsync(LabelPair pair, string name)
		{
			var off = await config.GetStringAsync(entry.Id, OffKey(name)).ConfigureAwait(false);
			var on = await config.GetStringAsync(entry.Id, OnKey(name)).ConfigureAwait(false);
			return ButtonTexts.Differ(off, on) ? pair.With(off!, on!) : pair;
		}
	}

	private static string OffKey(string name) => name + "_off";

	private static string OnKey(string name) => name + "_on";
}

/// <summary>The texts of the three buttons whose state Teams shows only in words.</summary>
internal sealed record ButtonTexts(string? Microphone, string? Camera, string? Hand)
{
	public static ButtonTexts Of(WindowReading window) => new(
		window.Controls.GetValueOrDefault(TeamsControls.Microphone)?.Name,
		window.Controls.GetValueOrDefault(TeamsControls.Camera)?.Name,
		TeamsStateReader.HandText(window));

	public static bool Differ(string? off, string? on)
		=> !string.IsNullOrWhiteSpace(off) && !string.IsNullOrWhiteSpace(on) && !string.Equals(off, on, StringComparison.Ordinal);
}
