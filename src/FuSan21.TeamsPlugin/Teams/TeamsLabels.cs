using System.Collections.Frozen;

namespace FuSan21.TeamsPlugin.Teams;

/// <summary>Two sets of texts Teams shows for the two states of one control.</summary>
internal sealed record LabelPair(FrozenSet<string> WhenOff, FrozenSet<string> WhenOn)
{
	public static LabelPair Of(IEnumerable<string> whenOff, IEnumerable<string> whenOn)
		=> new(whenOff.ToFrozenSet(StringComparer.Ordinal), whenOn.ToFrozenSet(StringComparer.Ordinal));

	/// <summary>Null when the text belongs to neither state.</summary>
	public bool? Read(string text) => WhenOn.Contains(text) ? true : WhenOff.Contains(text) ? false : null;

	public LabelPair With(string whenOff, string whenOn) => Of([.. WhenOff, whenOff], [.. WhenOn, whenOn]);
}

/// <summary>
/// The translated texts that carry a state. English is built in, other languages are added by calibration.
/// </summary>
/// <param name="Muted">On is muted.</param>
internal sealed record TeamsLabels(LabelPair Muted, LabelPair Camera, LabelPair Hand)
{
	private const string MenuSuffix = ". Has context menu";

	public static TeamsLabels English { get; } = new(
		LabelPair.Of(["Mute mic"], ["Unmute mic"]),
		LabelPair.Of(["Turn camera on"], ["Turn camera off"]),
		LabelPair.Of(
			WithSuffix("Raise your hand", "React or raise your hand. Your hand is not raised"),
			WithSuffix("Lower your hand", "React or lower your hand. Your hand is raised")));

	private static IEnumerable<string> WithSuffix(params string[] texts)
		=> texts.SelectMany(text => new[] { text, text + ".", text + MenuSuffix });
}
