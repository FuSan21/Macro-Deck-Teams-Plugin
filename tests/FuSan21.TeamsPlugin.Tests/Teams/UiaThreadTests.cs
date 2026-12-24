using FuSan21.TeamsPlugin.Teams.Uia;
using NUnit.Framework;

namespace FuSan21.TeamsPlugin.Tests.Teams;

public sealed class UiaThreadTests
{
	[Test]
	public async Task Work_runs_on_one_thread_in_order()
	{
		using var thread = new UiaThread();
		var ids = await Task.WhenAll(Enumerable.Range(0, 5)
			.Select(_ => thread.RunAsync(() => Environment.CurrentManagedThreadId, CancellationToken.None)));

		Assert.That(ids.Distinct().Count(), Is.EqualTo(1));
	}

	[Test]
	public async Task A_failure_reaches_the_caller_and_leaves_the_thread_usable()
	{
		using var thread = new UiaThread();

		Assert.That(async () => await thread.RunAsync<int>(() => throw new TimeoutException(), CancellationToken.None),
			Throws.TypeOf<TimeoutException>());
		Assert.That(await thread.RunAsync(() => 1, CancellationToken.None), Is.EqualTo(1));
	}

	[Test]
	public async Task Cancelling_releases_the_caller_and_skips_waiting_work()
	{
		using var thread = new UiaThread();
		using var release = new ManualResetEventSlim();
		using var cancellation = new CancellationTokenSource();
		var blocking = thread.RunAsync(() => release.Wait(TimeSpan.FromSeconds(5)), CancellationToken.None);
		var hasRun = false;
		var waiting = thread.RunAsync(() => hasRun = true, cancellation.Token);

		await cancellation.CancelAsync();
		Assert.That(async () => await waiting, Throws.InstanceOf<OperationCanceledException>());

		release.Set();
		await blocking;
		await thread.RunAsync(() => 0, CancellationToken.None);
		Assert.That(hasRun, Is.False);
	}

	[Test]
	public void Work_after_dispose_is_cancelled()
	{
		var thread = new UiaThread();
		thread.Dispose();

		Assert.That(async () => await thread.RunAsync(() => 0, CancellationToken.None),
			Throws.InstanceOf<OperationCanceledException>());
	}
}
