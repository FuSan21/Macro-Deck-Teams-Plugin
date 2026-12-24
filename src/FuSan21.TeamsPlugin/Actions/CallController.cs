using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Sdk.Actions;

namespace FuSan21.TeamsPlugin.Actions;

/// <summary>Runs one action at a time against the current call and waits for what really happened.</summary>
internal sealed class CallController(TeamsWatcher watcher, ITeamsAutomation automation, TimeProvider time) : IDisposable
{
	private static readonly TimeSpan _confirmInterval = TimeSpan.FromMilliseconds(100);

	// Two quick toggles must see each other's result, or both would press for the same target.
	private readonly SemaphoreSlim _turn = new(1, 1);

	public TeamsSnapshot Snapshot => watcher.Snapshot;

	public async Task<ActionResult> RunAsync(
		Func<TeamsState, TeamsCall, Task<ActionResult>> action, CancellationToken cancellationToken)
	{
		await _turn.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			var state = await watcher.RefreshAsync(cancellationToken).ConfigureAwait(false);
			return state is { Snapshot.IsControllable: true, Call: { } call }
				? await action(state, call).ConfigureAwait(false)
				: Unreachable(state.Snapshot);
		}
		catch (TeamsAutomationException)
		{
			return ActionResult.Failed(ActionErrorCodes.ProviderError, Strings.Errors.TeamsFailed());
		}
		finally
		{
			_turn.Release();
		}
	}

	public Task<PressOutcome> PressAsync(TeamsCall call, string controlId, PressKind kind, CancellationToken cancellationToken)
		=> automation.PressAsync(call.CurrentWindow, controlId, kind, cancellationToken);

	public Task<PressOutcome> PressInReactionMenuAsync(TeamsCall call, string controlId, CancellationToken cancellationToken)
		=> automation.PressInReactionMenuAsync(call.CurrentWindow, controlId, cancellationToken);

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

	public void Dispose() => _turn.Dispose();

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
}
