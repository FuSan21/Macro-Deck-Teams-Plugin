using System.Text.Json;
using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Patches;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;

namespace FuSan21.TeamsPlugin.Widgets;

/// <summary>Serves the call status widget to the deck and to the widget picker.</summary>
internal sealed class CallStatusWidget(TeamsWatcher watcher, TimeProvider time)
{
	private const string IconPack = "call";
	private const string LocalId = "call-status";

	private volatile IUiResourceRegistry? _resources;

	public static WidgetTypeDescriptor Descriptor { get; } = new(LocalId, Strings.Widget.Name(), Strings.Widget.Description());

	public static IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
	[
		new() { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
		new() { Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared }
	];

	public void UseResources(IUiResourceRegistry resources) => _resources = resources;

	public static Task RegisterAsync(IWidgetTypeProviderContext context, CancellationToken cancellationToken)
		=> context.RegisterWidgetTypeAsync(Descriptor, cancellationToken);

	public async Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		if (!IsOurs(request.Surface))
		{
			return null;
		}

		var icons = await LoadIconsAsync(cancellationToken).ConfigureAwait(false);
		return new Session(request.Surface, icons, UiWidgetSurface.IsSampleRequested(request.Surface) ? null : watcher, Sample(time.GetUtcNow()));
	}

	/// <summary>
	/// Decides by our own local id. Macro Deck can ask for a tile before our registration call has returned the
	/// qualified one, and a tile that is declined then stays empty.
	/// </summary>
	private static bool IsOurs(UiSurface surface)
		=> surface.Kind is UiSurfaceKinds.Widget or UiSurfaceKinds.Preview
			&& surface.Attributes.TryGetValue(UiWidgetSurfaceAttributes.WidgetType, out var type)
			&& type.ValueKind == JsonValueKind.String
			&& type.GetString()!.EndsWith("::" + LocalId, StringComparison.Ordinal);

	private static TeamsSnapshot Sample(DateTimeOffset now) => new(TeamsStatus.InCall)
	{
		IsMuted = true,
		IsCameraOn = true,
		CallStartedAt = now - new TimeSpan(0, 12, 34)
	};

	private async Task<CallIcons> LoadIconsAsync(CancellationToken cancellationToken)
	{
		if (_resources is not { } resources)
		{
			return CallIcons.None;
		}

		try
		{
			return new CallIcons(
				await Get("mic").ConfigureAwait(false),
				await Get("mic-off").ConfigureAwait(false),
				await Get("video").ConfigureAwait(false),
				await Get("video-off").ConfigureAwait(false));
		}
		catch (UiResourceException)
		{
			return CallIcons.None;
		}

		async Task<UiResource?> Get(string name)
			=> await resources.GetPluginIconAsync(IconPack, name, cancellationToken).ConfigureAwait(false);
	}

	private sealed class Session : IUiSession
	{
		private readonly TeamsWatcher? _watcher;
		private readonly UiState<TeamsSnapshot> _state;
		private readonly UiView _view;

		/// <param name="watcher">Null for a sample, which must not show live data.</param>
		public Session(UiSurface surface, CallIcons icons, TeamsWatcher? watcher, TeamsSnapshot sample)
		{
			_watcher = watcher;
			_state = new UiState<TeamsSnapshot>(watcher?.Snapshot ?? sample);
			_view = new UiView(surface, CallStatusView.Build(_state, icons, UiWidgetSafeArea.For(surface)));
			_view.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
			_view.HandlerFaulted += (_, fault)
				=> Faulted?.Invoke(this, new UiSessionFaultedEventArgs(fault.Exception.Message, fault.Exception));
			if (_watcher is not null)
			{
				_watcher.Changed += Update;
				Update();
			}
		}

		public event EventHandler? Changed;

		public event EventHandler<UiSessionFaultedEventArgs>? Faulted;

		public UiTree BuildTree() => _view.Tree;

		public IReadOnlyList<UiPatch> DrainPatches() => _view.DrainPatches();

		public void Dispatch(UiEvent uiEvent) => _view.Dispatch(uiEvent);

		public ValueTask DisposeAsync()
		{
			if (_watcher is not null)
			{
				_watcher.Changed -= Update;
			}

			_view.Dispose();
			return ValueTask.CompletedTask;
		}

		private void Update() => _state.Value = _watcher!.Snapshot;
	}
}
