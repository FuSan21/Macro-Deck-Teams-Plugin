using FuSan21.TeamsPlugin.Teams;
using FuSan21.TeamsPlugin.Widgets;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using NUnit.Framework;

namespace FuSan21.TeamsPlugin.Tests;

public sealed class CallStatusViewTests
{
	[Test]
	public void The_view_follows_the_call()
	{
		var state = new UiState<TeamsSnapshot>(new TeamsSnapshot(TeamsStatus.Idle));
		var host = UiTestHost.Render(CallStatusView.Build(state, new UiState<CallIcons?>(null), UiSize.FromBasis(0.08)));
		host.SetBox(1, 1);
		Assert.That(host.ByType("macrodeck.progress-text"), Is.Empty);
		Assert.That(host.ByType("ui.text"), Has.Count.EqualTo(1));

		state.Value = new TeamsSnapshot(TeamsStatus.InCall)
		{
			IsMuted = true,
			IsCameraOn = false,
			CallStartedAt = DateTimeOffset.UnixEpoch
		};
		Assert.That(host.ByType("macrodeck.progress-text"), Has.Count.EqualTo(1));
		Assert.That(host.ByType("ui.text"), Has.Count.EqualTo(2), "microphone and camera in words");
	}

	[Test]
	public void Unknown_values_are_left_out_instead_of_shown_as_off()
	{
		var state = new UiState<TeamsSnapshot>(new TeamsSnapshot(TeamsStatus.InCall) { CallStartedAt = DateTimeOffset.UnixEpoch });
		var host = UiTestHost.Render(CallStatusView.Build(state, new UiState<CallIcons?>(null), UiSize.FromBasis(0.08)));
		host.SetBox(2, 1);

		Assert.That(host.ByType("ui.text"), Is.Empty);
	}
}
