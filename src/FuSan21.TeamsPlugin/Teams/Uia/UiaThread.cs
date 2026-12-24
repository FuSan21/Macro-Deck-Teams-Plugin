using System.Collections.Concurrent;

namespace FuSan21.TeamsPlugin.Teams.Uia;

/// <summary>
/// The one multithreaded-apartment thread that makes every UI Automation call, so a hung Teams window
/// can stall only this thread and never an invocation slot.
/// </summary>
internal sealed class UiaThread : IDisposable
{
	private static readonly TimeSpan _shutdownGrace = TimeSpan.FromSeconds(3);

	private readonly BlockingCollection<Action> _work = [];
	private readonly Lock _gate = new();
	private Thread? _thread;
	private bool _disposed;

	/// <summary>
	/// Queues <paramref name="work" />. Cancelling releases the caller at once; work that already started
	/// still runs to its end.
	/// </summary>
	public Task<T> RunAsync<T>(Func<T> work, CancellationToken cancellationToken)
	{
		var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
		lock (_gate)
		{
			if (_disposed)
			{
				return Task.FromCanceled<T>(new CancellationToken(true));
			}

			EnsureStarted();
			_work.Add(() => Execute(work, completion, cancellationToken), CancellationToken.None);
		}

		return completion.Task.WaitAsync(cancellationToken);
	}

	public void Dispose()
	{
		Thread? thread;
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;
			_work.CompleteAdding();
			thread = _thread;
		}

		// A thread stuck in a COM call still enumerates the collection, so it is left to process exit.
		if (thread is null || thread.Join(_shutdownGrace))
		{
			_work.Dispose();
		}
	}

	private static void Execute<T>(Func<T> work, TaskCompletionSource<T> completion, CancellationToken cancellationToken)
	{
		if (cancellationToken.IsCancellationRequested)
		{
			completion.TrySetCanceled(cancellationToken);
			return;
		}

#pragma warning disable CA1031 // The caller awaits the task, so every failure has to travel through it.
		try
		{
			completion.TrySetResult(work());
		}
		catch (Exception exception)
		{
			completion.TrySetException(exception);
		}
#pragma warning restore CA1031
	}

	private void EnsureStarted()
	{
		if (_thread is not null)
		{
			return;
		}

		_thread = new Thread(Run) { IsBackground = true, Name = "Teams UI Automation" };
		if (OperatingSystem.IsWindows())
		{
			_thread.SetApartmentState(ApartmentState.MTA);
		}

		_thread.Start();
	}

	private void Run()
	{
		foreach (var item in _work.GetConsumingEnumerable())
		{
			item();
		}
	}
}
