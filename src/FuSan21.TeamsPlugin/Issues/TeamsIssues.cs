using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Sdk.Issues;

namespace FuSan21.TeamsPlugin.Issues;

internal static class TeamsIssues
{
	private const string ControlsHidden = "controls-hidden";
	private const string NotCalibrated = "labels-not-calibrated";

	public static IReadOnlyList<IntegrationIssue> For(TeamsSnapshot snapshot)
	{
		if (snapshot.IsUnreadable)
		{
			return
			[
				new IntegrationIssue
				{
					Id = ControlsHidden,
					Title = Strings.Issues.ControlsHidden.Title(),
					Description = Strings.Issues.ControlsHidden.Description(),
					Severity = IntegrationIssueSeverity.Warning
				}
			];
		}

		return snapshot.NeedsCalibration
			?
			[
				new IntegrationIssue
				{
					Id = NotCalibrated,
					Title = Strings.Issues.NotCalibrated.Title(),
					Description = Strings.Issues.NotCalibrated.Description(),
					Severity = IntegrationIssueSeverity.Info,
					ActionLabel = Strings.Issues.NotCalibrated.Resolve()
				}
			]
			: [];
	}

	public static IssueResolution Resolve(string issueId)
		=> issueId == NotCalibrated
			? IssueResolution.Ok(followUp: IssueResolutionFollowUp.StartConfigFlow)
			: IssueResolution.Failed(Strings.Issues.Unknown());
}
