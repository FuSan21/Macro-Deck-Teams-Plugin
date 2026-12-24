using FuSan21.TeamsPlugin.Actions;
using FuSan21.TeamsPlugin.Events;
using FuSan21.TeamsPlugin.Issues;
using FuSan21.TeamsPlugin.Settings;
using FuSan21.TeamsPlugin.Teams;
using FuSan21.TeamsPlugin.Variables;
using FuSan21.TeamsPlugin.Widgets;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Issues;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;

namespace FuSan21.TeamsPlugin;

/// <summary>Connects the Teams watcher to the Macro Deck capabilities.</summary>
internal sealed class PluginIntegration : IPluginIntegration, IVariableProvider, IEventProvider,
	IIntegrationIssueProvider, IConfigFlowProvider, IWidgetTypeProvider, IUiProvider
{
	private readonly IReadOnlyList<CallAction> _actions;
	private readonly ITeamsAutomation _automation;
	private readonly TimeProvider _time;
	private readonly TeamsWatcher _watcher;
	private readonly CallStatusWidget _widget;

	public PluginIntegration(
		IEnumerable<CallAction> actions,
		TeamsWatcher watcher,
		CallStatusWidget widget,
		ITeamsAutomation automation,
		TimeProvider time)
	{
		_actions = [.. actions];
		_watcher = watcher;
		_widget = widget;
		_automation = automation;
		_time = time;
	}

	public IReadOnlyList<IActionDefinition> Actions => _actions;

	public IReadOnlyList<VariableDefinition> Variables => TeamsVariables.Definitions;

	public IReadOnlyList<EventDefinition> EventDefinitions => TeamsEvents.Definitions;

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces => CallStatusWidget.Surfaces;

	// The flow only calibrates a Teams that is not in English.
	public bool RequiresConfiguration => false;

	public bool AllowsMultipleConfigurations => false;

	// Shared by the event and the widget type capability. Empty means the plugin's own name.
	public string ProviderName => string.Empty;

	public async Task InitializeAsync(IIntegrationContext context)
	{
		_widget.UseResources(context.UiResources);
		var labels = await LabelStore.ReadAsync(context.Config).ConfigureAwait(false);
		await _watcher.StartAsync(labels, (transition, token) => AnnounceAsync(context, transition, token)).ConfigureAwait(false);
	}

	public Task ShutdownAsync() => _watcher.StopAsync();

	public ValueTask<VariableReading> ReadAsync(string localId, CancellationToken cancellationToken = default)
		=> ValueTask.FromResult(TeamsVariables.Read(localId, _watcher.Snapshot, _time.GetUtcNow()));

	public Task<IReadOnlyList<IntegrationIssue>> GetIssuesAsync(CancellationToken cancellationToken = default)
		=> Task.FromResult(TeamsIssues.For(_watcher.Snapshot));

	public Task<IssueResolution> ResolveIssueAsync(string issueId, CancellationToken cancellationToken = default)
		=> Task.FromResult(TeamsIssues.Resolve(issueId));

	public IConfigFlow CreateConfigFlow() => new CalibrationFlow(_automation);

	public Task InitializeAsync(IWidgetTypeProviderContext context, CancellationToken cancellationToken = default)
		=> CallStatusWidget.RegisterAsync(context, cancellationToken);

	public IReadOnlyList<WidgetTypeDescriptor> GetWidgetTypes() => [CallStatusWidget.Descriptor];

	public Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
		=> _widget.CreateSessionAsync(request, cancellationToken);

	private async Task AnnounceAsync(
		IIntegrationContext context, TeamsTransition transition, CancellationToken cancellationToken)
	{
		if (transition.Event is { } callEvent)
		{
			TeamsEvents.Publish(context.Events, callEvent);
		}

		var changed = TeamsVariables.Changed(transition.Previous, transition.Current, _time.GetUtcNow());
		if (changed.Count > 0)
		{
			await context.Variables.RequestDefinitionRefreshAsync(changed, cancellationToken).ConfigureAwait(false);
		}

		foreach (var action in _actions)
		{
			if (action.IconOf(transition.Previous) != action.IconOf(transition.Current))
			{
				await context.Widgets.InvalidateIconAsync(action.Id, cancellationToken).ConfigureAwait(false);
			}
		}
	}
}
