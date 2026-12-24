using System.Text.Json;
using FuSan21.TeamsPlugin.Tests.Teams;
using FuSan21.TeamsPlugin.Widgets;
using MacroDeck.Plugin.Testing;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Surfaces;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace FuSan21.TeamsPlugin.Tests;

public sealed class CallStatusWidgetTests : PluginFixture
{
	private const string Type = "com.fusan21.microsoft-teams::call-status";

	private CallStatusWidget Widget => Harness.Services.GetRequiredService<CallStatusWidget>();

	[Test]
	public async Task A_tile_is_served_even_before_the_registration_call_has_returned()
	{
		await StartAsync();

		Assert.That(await OpenAsync(Type), Is.Not.Null);
		Assert.That(await OpenAsync("com.example::other"), Is.Null);
	}

	[Test]
	public async Task A_session_follows_the_call_until_it_is_closed()
	{
		await StartAsync();
		var session = (await OpenAsync(Type))!;
		var changes = 0;
		session.Changed += (_, _) => Interlocked.Increment(ref changes);
		session.BuildTree();

		await ChangeAsync(teams => teams.IsMuted = false);
		await Wait.UntilAsync(() => changes > 0, because: "the widget shows the microphone");

		await session.DisposeAsync();
		var before = changes;
		await ChangeAsync(teams => teams.IsMuted = true);
		await Watcher.StopAsync();
		Assert.That(changes, Is.EqualTo(before));
	}

	[Test]
	public async Task An_open_tile_changes_from_words_to_icons_when_they_arrive()
	{
		await StartAsync();
		await using var session = (await OpenAsync(Type))!;
		Assert.That(TreeOf(session), Does.Not.Contain("ui.image"));

		foreach (var icon in new[] { "mic", "mic-off", "video", "video-off" })
		{
			Harness.Context.UiResources.AddPluginIcon("call", icon, [1], "image/webp");
		}

		await Wait.UntilAsync(() =>
		{
			Harness.Clock.Advance(TimeSpan.FromSeconds(1));
			return TreeOf(session).Contains("ui.image", StringComparison.Ordinal);
		}, because: "the icons are tried again");
	}

	private static string TreeOf(IUiSession session) => JsonSerializer.Serialize(session.BuildTree());

	private Task<IUiSession?> OpenAsync(string widgetType)
		=> Widget.CreateSessionAsync(new UiSessionRequest
		{
			Surface = new UiSurface
			{
				Kind = UiSurfaceKinds.Widget,
				SessionMode = UiSessionModes.Shared,
				Attributes = new Dictionary<string, JsonElement>
				{
					[UiWidgetSurfaceAttributes.WidgetType] = JsonSerializer.SerializeToElement(widgetType)
				}
			},
			UiModelVersion = 1
		}, CancellationToken.None);
}
