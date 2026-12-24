using System.Text.Json;
using FuSan21.TeamsPlugin.Tests.Teams;
using FuSan21.TeamsPlugin.Widgets;
using MacroDeck.Plugin.Testing.Fakes;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Surfaces;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace FuSan21.TeamsPlugin.Tests;

public sealed class CallStatusWidgetTests : PluginFixture
{
	private CallStatusWidget Widget => Harness.Services.GetRequiredService<CallStatusWidget>();

	[Test]
	public async Task Nothing_is_served_before_registration_or_for_another_type()
	{
		await StartAsync();
		Assert.That(await OpenAsync("com.example::call-status"), Is.Null);

		await RegisterAsync();
		Assert.That(await OpenAsync("com.example::other"), Is.Null);
	}

	[Test]
	public async Task A_session_follows_the_call_until_it_is_closed()
	{
		await StartAsync();
		var session = (await OpenAsync(await RegisterAsync()))!;
		var changes = 0;
		session.Changed += (_, _) => Interlocked.Increment(ref changes);
		session.BuildTree();

		await ChangeAsync(teams => teams.IsMuted = false);
		await MacroDeck.Plugin.Testing.Wait.UntilAsync(() => changes > 0, because: "the widget shows the microphone");

		await session.DisposeAsync();
		var before = changes;
		await ChangeAsync(teams => teams.IsMuted = true);
		await Watcher.StopAsync();
		Assert.That(changes, Is.EqualTo(before));
	}

	[Test]
	public async Task Without_the_icon_pack_the_states_are_shown_in_words()
	{
		await StartAsync();
		var type = await RegisterAsync();
		Assert.That(await TreeAsync(type), Does.Not.Contain("ui.image"));

		foreach (var icon in new[] { "mic", "mic-off", "video", "video-off" })
		{
			Harness.Context.UiResources.AddPluginIcon("call", icon, [1], "image/webp");
		}

		Assert.That(await TreeAsync(type), Does.Contain("ui.image"));
	}

	private async Task<string> TreeAsync(string type)
	{
		await using var session = (await OpenAsync(type))!;
		return JsonSerializer.Serialize(session.BuildTree());
	}

	private async Task<string> RegisterAsync()
	{
		var context = new FakeWidgetTypeProviderContext();
		await Widget.RegisterAsync(context, CancellationToken.None);
		return (await context.RegisterWidgetTypeAsync(CallStatusWidget.Descriptor)).WidgetTypeId;
	}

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
