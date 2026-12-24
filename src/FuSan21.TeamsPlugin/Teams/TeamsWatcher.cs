using System.Threading.Channels;
using MacroDeck.Sdk.Logging;
using Serilog;

namespace FuSan21.TeamsPlugin.Teams;

internal sealed record TeamsTransition(TeamsSnapshot Previous, TeamsSnapshot Current, CallEvent? Event);

/// <summary>Polls Teams and announces every change, in order and independent of whoever caused the reading.</summary>
internal sealed class TeamsWatcher : IAsyncDisposable
{
	private static readonly TimeSpan _callInterval = TimeSpan.FromMilliseconds(750);
	private static readonly TimeSpan _idleInterval = TimeSpan.FromSeconds(3);

	// A window that is closing fails once or twice, which is no news.
	private const int UnreadableReadsBeforeLogging = 5;

	private readonly ITeamsAutomation _automation;
	private readonly TimeProvider _time;
	private readonly ILogger _logger;
	private readonly FailureEpisodeTracker _failures;
	private readonly FailureEpisodeTracker _unreadableWindows;
	private readonly SemaphoreSlim _lifecycle = new(1, 1);
	private readonly SemaphoreSlim _reading = new(1, 1);
	private volatile TeamsState _state = TeamsState.Initial;
	private volatile TeamsLabels _labels = TeamsLabels.English;
	private volatile Run? _run;

	public TeamsWatcher(ITeamsAutomation automation, TimeProvider time, ILogger logger)
	{
		_automation = automation;
		_time = time;
		_logger = logger.ForContext<TeamsWatcher>();
		_failures = new FailureEpisodeTracker(time: time);
		_unreadableWindows = new FailureEpisodeTracker(time: time);
	}

	/// <summary>Raised after every change. A handler must be quick.</summary>
	public event Action? Changed;

	public TeamsSnapshot Snapshot => _state.Snapshot;

	/// <summary>
	/// Starts polling, or restarts it with other labels and another receiver. The state survives, so a running
	/// call keeps its start, but nothing that happened in between is announced.
	/// </summary>
	public async Task StartAsync(TeamsLabels labels, Func<TeamsTransition, CancellationToken, Task> notify)
	{
		await _lifecycle.WaitAsync().ConfigureAwait(false);
		try
		{
			await StopRunAsync().ConfigureAwait(false);
			await _reading.WaitAsync().ConfigureAwait(false);
			try
			{
				_labels = labels;
				_state = _state with { IsUnobserved = true, UnknownLabelSince = null };
				_run = new Run(this, notify);
			}
			finally
			{
				_reading.Release();
			}
		}
		finally
		{
			_lifecycle.Release();
		}
	}

	public async Task StopAsync()
	{
		await _lifecycle.WaitAsync().ConfigureAwait(false);
		try
		{
			await StopRunAsync().ConfigureAwait(false);
		}
		finally
		{
			_lifecycle.Release();
		}
	}

	/// <summary>Reads Teams now.</summary>
	/// <exception cref="TeamsAutomationException">Teams could not be read. The previous state stays.</exception>
	public async Task<TeamsState> RefreshAsync(CancellationToken cancellationToken)
	{
		await _reading.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			var reading = await _automation.ReadAsync(cancellationToken).ConfigureAwait(false);
			LogUnreadableWindows(reading);
			var previous = _state;
			var (next, callEvent) = TeamsStateReader.Next(previous, reading, _labels, _time.GetUtcNow());
			_state = next;
			if (next.Snapshot != previous.Snapshot || callEvent is not null)
			{
				_run?.Announce(new TeamsTransition(previous.Snapshot, next.Snapshot, callEvent));
			}

			return next;
		}
		finally
		{
			_reading.Release();
		}
	}

	public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

	private async Task StopRunAsync()
	{
		if (_run is { } run)
		{
			_run = null;
			using (run)
			{
				await run.StopAsync().ConfigureAwait(false);
			}
		}
	}

	private async Task PollAsync(CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
#pragma warning disable CA1031 // One failed poll must not end the loop.
			try
			{
				await RefreshAsync(cancellationToken).ConfigureAwait(false);
				if (_failures.RecordSuccess() is { } episode)
				{
					_logger.Information("Teams is readable again after {Failures} failed attempts.", episode.Failures);
				}
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				return;
			}
			catch (Exception exception)
			{
				LogFailure(exception);
			}
#pragma warning restore CA1031

			var interval = _state.Call is null ? _idleInterval : _callInterval;
			await Task.Delay(interval, _time, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
		}
	}

	private async Task NotifyAsync(
		ChannelReader<TeamsTransition> transitions,
		Func<TeamsTransition, CancellationToken, Task> notify,
		CancellationToken cancellationToken)
	{
		while (await transitions.WaitToReadAsync(CancellationToken.None).ConfigureAwait(false))
		{
			while (transitions.TryRead(out var transition))
			{
#pragma warning disable CA1031 // A refused host call or a faulty subscriber must not lose the following changes.
				try
				{
					RaiseChanged();
					await notify(transition, cancellationToken).ConfigureAwait(false);
				}
				catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
				{
					_logger.Warning(exception, "A Teams state change could not be announced completely.");
				}
				catch (Exception)
				{
					return;
				}
#pragma warning restore CA1031
			}
		}
	}

	private void RaiseChanged()
	{
#pragma warning disable CA1031 // A faulty subscriber must not cost the events and variables of this change.
		try
		{
			Changed?.Invoke();
		}
		catch (Exception exception)
		{
			_logger.Warning(exception, "A subscriber failed on a Teams state change.");
		}
#pragma warning restore CA1031
	}

	private void LogUnreadableWindows(TeamsReading reading)
	{
		if (reading.Windows.FirstOrDefault(window => !window.IsReadable) is not { } unreadable)
		{
			_unreadableWindows.RecordSuccess();
			return;
		}

		var failure = unreadable.Failure ?? "unknown";
		var signal = _unreadableWindows.RecordFailure(failure);
		if (signal.Kind == FailureEpisodeSignalKind.SummaryDue || signal.ConsecutiveFailures == UnreadableReadsBeforeLogging)
		{
			_logger.Warning("A Teams window cannot be read: {Failure}.", failure);
		}
	}

	private void LogFailure(Exception exception)
	{
		var signal = _failures.RecordFailure(exception.Message);
		if (signal.Kind != FailureEpisodeSignalKind.Quiet)
		{
			_logger.Warning(exception, "Teams could not be read, {Failures} attempts in a row.", signal.ConsecutiveFailures);
		}
	}

	/// <summary>One polling loop with the single consumer of its changes.</summary>
	private sealed class Run : IDisposable
	{
		private readonly CancellationTokenSource _stopping = new();
		private readonly Channel<TeamsTransition> _transitions =
			Channel.CreateUnbounded<TeamsTransition>(new UnboundedChannelOptions { SingleReader = true });
		private readonly Task _notifying;
		private readonly Task _polling;

		public Run(TeamsWatcher watcher, Func<TeamsTransition, CancellationToken, Task> notify)
		{
			var token = _stopping.Token;
			_notifying = Task.Run(() => watcher.NotifyAsync(_transitions.Reader, notify, token), CancellationToken.None);
			_polling = Task.Run(() => watcher.PollAsync(token), CancellationToken.None);
		}

		public void Announce(TeamsTransition transition) => _transitions.Writer.TryWrite(transition);

		public async Task StopAsync()
		{
			await _stopping.CancelAsync().ConfigureAwait(false);
			await _polling.ConfigureAwait(false);
			_transitions.Writer.TryComplete();
			await _notifying.ConfigureAwait(false);
		}

		public void Dispose() => _stopping.Dispose();
	}
}
