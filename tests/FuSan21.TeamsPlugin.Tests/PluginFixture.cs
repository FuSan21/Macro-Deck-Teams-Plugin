using FuSan21.TeamsPlugin.Teams;
using FuSan21.TeamsPlugin.Tests.Teams;
using MacroDeck.Plugin.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace FuSan21.TeamsPlugin.Tests;

/// <summary>The whole plugin in the test harness, with only Teams replaced.</summary>
public abstract class PluginFixture
{
	private protected FakeTeams Teams { get; private set; } = null!;

	private protected PluginTestHarness Harness { get; private set; } = null!;

	private protected TeamsWatcher Watcher => Harness.Services.GetRequiredService<TeamsWatcher>();

	[SetUp]
	public void CreateHarness()
	{
		Harness = PluginTestHarness.Create(builder =>
		{
			builder.UseLocalization(Strings.LocalizationCatalog).RegisterIntegration<PluginIntegration>();
			builder.Services.AddTeams();
			builder.Services.AddSingleton<ITeamsAutomation>(services => new FakeTeams { Clock = services.GetRequiredService<TimeProvider>() });
		});
		Teams = (FakeTeams)Harness.Services.GetRequiredService<ITeamsAutomation>();
	}

	[TearDown]
	public async Task DisposeHarness() => await Harness.DisposeAsync();

	private protected async Task StartAsync()
	{
		var reads = Teams.Reads;
		await Harness.InitializeIntegrationsAsync();
		await Wait.UntilAsync(() => Teams.Reads > reads, because: "the watcher should read once at start");
		await Watcher.RefreshAsync(CancellationToken.None);
	}

	/// <summary>Changes Teams, lets time pass and reads.</summary>
	private protected async Task ChangeAsync(Action<FakeTeams> change, double seconds = 1)
	{
		change(Teams);
		Harness.Clock.Advance(TimeSpan.FromSeconds(seconds));
		await Watcher.RefreshAsync(CancellationToken.None);
	}

	/// <summary>Moves the clock until the task ends, for code that waits on it.</summary>
	private protected async Task<T> PumpAsync<T>(Task<T> task)
	{
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (!task.IsCompleted && DateTime.UtcNow < deadline)
		{
			Harness.Clock.Advance(TimeSpan.FromMilliseconds(100));
			await Task.Yield();
		}

		return await task.WaitAsync(TimeSpan.FromSeconds(1));
	}
}
