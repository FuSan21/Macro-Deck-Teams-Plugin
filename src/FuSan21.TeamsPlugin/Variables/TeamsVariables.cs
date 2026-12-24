using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Localization;
using MacroDeck.Sdk.Variables;

namespace FuSan21.TeamsPlugin.Variables;

/// <summary>The variables and their values. An unknown value is unavailable, never false.</summary>
internal static class TeamsVariables
{
	private static readonly IReadOnlyList<Variable> _all =
	[
		new("status", Text("teams_status", Strings.Variables.Status.Name(), Strings.Variables.Status.Description()),
			(snapshot, _) => snapshot.Status switch
			{
				TeamsStatus.NotRunning => "not_running",
				TeamsStatus.InCall => "in_call",
				TeamsStatus.ControlsHidden => "controls_hidden",
				_ => "idle"
			}),
		new("in-meeting", Boolean("teams_in_meeting", Strings.Variables.InMeeting.Name()),
			(snapshot, _) => snapshot.Status == TeamsStatus.ControlsHidden ? null : snapshot.Status == TeamsStatus.InCall),
		new("is-muted", Boolean("teams_is_muted", Strings.Variables.IsMuted.Name()), (snapshot, _) => snapshot.IsMuted),
		new("is-video-on", Boolean("teams_is_video_on", Strings.Variables.IsVideoOn.Name()), (snapshot, _) => snapshot.IsCameraOn),
		new("is-hand-raised", Boolean("teams_is_hand_raised", Strings.Variables.IsHandRaised.Name()),
			(snapshot, _) => snapshot.IsHandRaised),
		new("is-sharing", Boolean("teams_is_sharing", Strings.Variables.IsSharing.Name()), (snapshot, _) => snapshot.IsSharing),
		new("call-duration",
			VariableDefinition.Eager("teams_call_duration", VariableType.Numeric, refreshInterval: TimeSpan.FromSeconds(1)) with
			{
				DisplayName = Strings.Variables.CallDuration.Name(),
				Description = Strings.Variables.CallDuration.Description(),
				Unit = "s",
				SemanticKind = VariableSemanticKinds.Duration
			},
			(snapshot, now) => snapshot.CallStartedAt is { } start ? Math.Max(0, Math.Floor((now - start).TotalSeconds)) : null)
	];

	public static IReadOnlyList<VariableDefinition> Definitions { get; } =
		[.. _all.Select(variable => variable.Definition with { Id = variable.Id })];

	public static VariableReading Read(string id, TeamsSnapshot snapshot, DateTimeOffset now)
		=> _all.FirstOrDefault(variable => variable.Id == id)?.Value(snapshot, now) switch
		{
			string text => VariableReading.Of(text),
			bool flag => VariableReading.Of(flag),
			double number => VariableReading.Of(number),
			_ => VariableReading.Unavailable
		};

	/// <summary>Ids of the variables whose value differs between two snapshots.</summary>
	public static IReadOnlyList<string> Changed(TeamsSnapshot previous, TeamsSnapshot current, DateTimeOffset now)
		=> [.. _all.Where(variable => !Equals(variable.Value(previous, now), variable.Value(current, now))).Select(variable => variable.Id)];

	private static VariableDefinition Text(string name, LocalizedText displayName, LocalizedText description)
		=> VariableDefinition.Eager(name, VariableType.Text) with { DisplayName = displayName, Description = description };

	private static VariableDefinition Boolean(string name, LocalizedText displayName)
		=> VariableDefinition.Eager(name, VariableType.Boolean) with { DisplayName = displayName };

	private sealed record Variable(string Id, VariableDefinition Definition, Func<TeamsSnapshot, DateTimeOffset, object?> Value);
}
