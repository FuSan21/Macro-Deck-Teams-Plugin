using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Sdk.Actions;
using Serilog;

namespace FuSan21.TeamsPlugin.Actions;

/// <summary>Runs one action at a time against the current call and waits for what really happened.</summary>
internal sealed class CallController(
	TeamsWatcher watcher, ITeamsAutomation automation, TimeProvider time, ILogger logger) : IDisposable
{
	private static readonly TimeSpan _confirmInterval = TimeSpan.FromMilliseconds(100);

	// Teams disables the camera button for a moment while the camera starts or stops.
	private static readonly TimeSpan _enableLimit = TimeSpan.FromMilliseconds(1500);

	private readonly ILogger _logger = logger.ForContext<CallController>();

	// Two quick toggles must see each other's result, or both would press for the same target.
	private readonly SemaphoreSlim _turn = new(1, 1);

	public TeamsSnapshot Snapshot => watcher.Snapshot;

	/// <summary>
	/// Runs <paramref name="action" /> on a fresh reading. When it meets a disabled button it runs again on a newer
	/// reading, because whatever kept the button busy may already have done what was asked.
	/// </summary>
	public async Task<ActionResult> RunAsync(
		Func<TeamsState, TeamsCall, Task<ActionResult>> action, CancellationToken cancellationToken)
	{
		await _turn.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			var deadline = time.GetUtcNow() + _enableLimit;
			while (true)
			{
				var state = await watcher.RefreshAsync(cancellationToken).ConfigureAwait(false);
				if (state is not { Snapshot.IsControllable: true, Call: { } call })
				{
					return Unreachable(state.Snapshot);
				}

				try
				{
					return await action(state, call).ConfigureAwait(false);
				}
				catch (StaleReadingException)
				{
					// Decide again at once on a new reading.
				}
				catch (ButtonDisabledException) when (time.GetUtcNow() < deadline)
				{
					await Task.Delay(_confirmInterval, time, cancellationToken).ConfigureAwait(false);
				}
			}
		}
		catch (ButtonDisabledException)
		{
			return ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.ButtonDisabled());
		}
		catch (TeamsAutomationException exception)
		{
			_logger.Warning(exception, "A Teams action failed.");
			return ActionResult.Failed(ActionErrorCodes.ProviderError, Strings.Errors.TeamsFailed());
		}
		finally
		{
			_turn.Release();
		}
	}

	/// <summary>Presses inside <see cref="RunAsync" />. Returns the failure, or null when the control was pressed.</summary>
	public async Task<ActionResult?> PressAsync(
		TeamsCall call, string controlId, PressKind kind, CancellationToken cancellationToken)
		=> FailureOf(await automation.PressAsync(call.CurrentWindow, controlId, kind, cancellationToken).ConfigureAwait(false));

	/// <inheritdoc cref="PressAsync" />
	public async Task<ActionResult?> PressInReactionMenuAsync(
		TeamsCall call, string controlId, CancellationToken cancellationToken)
		=> FailureOf(await automation.PressInReactionMenuAsync(call.CurrentWindow, controlId, cancellationToken).ConfigureAwait(false));

	/// <inheritdoc cref="PressAsync" />
	public async Task<ActionResult?> LeaveAsync(TeamsCall call, CancellationToken cancellationToken)
		=> FailureOf(await automation.LeaveAsync(call.CurrentWindow, cancellationToken).ConfigureAwait(false));

	public Task ShowAsync(TeamsCall call, CancellationToken cancellationToken)
		=> automation.ShowWindowAsync(call.MainWindow ?? call.CurrentWindow, cancellationToken);

	/// <summary>Reads until <paramref name="reached" /> holds, or returns null after <paramref name="limit" />.</summary>
	public async Task<TeamsState?> ConfirmAsync(
		Func<TeamsState, bool> reached, TimeSpan limit, CancellationToken cancellationToken)
	{
		var deadline = time.GetUtcNow() + limit;
		while (true)
		{
			var state = await watcher.RefreshAsync(cancellationToken).ConfigureAwait(false);
			if (reached(state))
			{
				return state;
			}

			if (time.GetUtcNow() >= deadline)
			{
				return null;
			}

			await Task.Delay(_confirmInterval, time, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Returns the current time once <paramref name="gap" /> has passed since <paramref name="previous" />. When it has
	/// to wait, the action starts over inside <see cref="RunAsync" />, because its reading is out of date by then.
	/// </summary>
	public async Task<DateTimeOffset> SpaceOutAsync(
		DateTimeOffset previous, TimeSpan gap, CancellationToken cancellationToken)
	{
		var now = time.GetUtcNow();
		var remaining = previous + gap - now;
		if (remaining <= TimeSpan.Zero)
		{
			return now;
		}

		await Task.Delay(remaining, time, cancellationToken).ConfigureAwait(false);
		throw new StaleReadingException();
	}

	public void Dispose() => _turn.Dispose();

	private static ActionResult? FailureOf(PressOutcome outcome) => outcome switch
	{
		PressOutcome.Pressed => null,
		PressOutcome.Disabled => throw new ButtonDisabledException(),
		PressOutcome.MenuOpen => ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.ToolbarCovered()),
		PressOutcome.Unanswered => ActionResult.Failed(ActionErrorCodes.ProviderError, Strings.Errors.LeaveUnanswered()),
		_ => ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.ButtonMissing())
	};

	private static ActionResult Unreachable(TeamsSnapshot snapshot) => snapshot switch
	{
		{ Status: TeamsStatus.NotRunning }
			=> ActionResult.Failed(ActionErrorCodes.NotConnected, Strings.Errors.TeamsNotRunning()),
		{ IsCovered: true }
			=> ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.ToolbarCovered()),
		{ Status: TeamsStatus.ControlsHidden }
			=> ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.ControlsHidden()),
		_ => ActionResult.Failed(ActionErrorCodes.Unavailable, Strings.Errors.NotInCall())
	};

	/// <summary>Nothing was pressed, and the reading the action decided on is too old to press now.</summary>
	private sealed class StaleReadingException : Exception;

	/// <summary>Nothing was pressed because Teams keeps the button disabled. Ends the current attempt only.</summary>
	private sealed class ButtonDisabledException : Exception;
}
