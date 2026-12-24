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
	private static readonly TimeSpan _iconRetryInterval = TimeSpan.FromSeconds(2);

	private volatile IUiResourceRegistry? _resources;

	public static WidgetTypeDescriptor Descriptor { get; } = new(LocalId, Strings.Widget.Name(), Strings.Widget.Description());

	public static IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
	[
		new() { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
		new() { Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared }
	];

	private TeamsSnapshot Snapshot => watcher.Snapshot;

	private TimeProvider Time => time;

	private DateTimeOffset Now => time.GetUtcNow();

	private event Action StateChanged
	{
		add => watcher.Changed += value;
		remove => watcher.Changed -= value;
	}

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
		return new Session(this, request.Surface, icons, UiWidgetSurface.IsSampleRequested(request.Surface));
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

	/// <summary>Null while the icons are not available, which is normal for a moment after the plugin connected.</summary>
	private async Task<CallIcons?> LoadIconsAsync(CancellationToken cancellationToken)
	{
		if (_resources is not { } resources)
		{
			return null;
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
			return null;
		}

		async Task<UiResource> Get(string name)
			=> await resources.GetPluginIconAsync(IconPack, name, cancellationToken).ConfigureAwait(false);
	}

	private sealed class Session : IUiSession
	{
		private readonly CallStatusWidget _widget;
		private readonly CancellationTokenSource _closing = new();
		private readonly bool _isLive;
		private readonly UiState<TeamsSnapshot> _state;
		private readonly UiState<CallIcons?> _icons;
		private readonly UiView _view;
		private readonly Task _loadingIcons;

		/// <param name="isSample">The widget picker shows a sample, which must not show live data.</param>
		public Session(CallStatusWidget widget, UiSurface surface, CallIcons? icons, bool isSample)
		{
			_widget = widget;
			_isLive = !isSample;
			_state = new UiState<TeamsSnapshot>(isSample ? Sample(widget.Now) : widget.Snapshot);
			_icons = new UiState<CallIcons?>(icons);
			_view = new UiView(surface, CallStatusView.Build(_state, _icons, UiWidgetSafeArea.For(surface)));
			_view.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
			_view.HandlerFaulted += (_, fault)
				=> Faulted?.Invoke(this, new UiSessionFaultedEventArgs(fault.Exception.Message, fault.Exception));
			if (_isLive)
			{
				_widget.StateChanged += Update;
				Update();
			}

			_loadingIcons = icons is null ? RetryIconsAsync(_closing.Token) : Task.CompletedTask;
		}

		public event EventHandler? Changed;

		public event EventHandler<UiSessionFaultedEventArgs>? Faulted;

		public UiTree BuildTree() => _view.Tree;

		public IReadOnlyList<UiPatch> DrainPatches() => _view.DrainPatches();

		public void Dispatch(UiEvent uiEvent) => _view.Dispatch(uiEvent);

		public async ValueTask DisposeAsync()
		{
			if (_isLive)
			{
				_widget.StateChanged -= Update;
			}

			await _closing.CancelAsync().ConfigureAwait(false);
			await _loadingIcons.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
			_closing.Dispose();
			_view.Dispose();
		}

		private void Update() => _state.Value = _widget.Snapshot;

		private async Task RetryIconsAsync(CancellationToken cancellationToken)
		{
			while (_icons.Peek() is null)
			{
				await Task.Delay(_iconRetryInterval, _widget.Time, cancellationToken).ConfigureAwait(false);
				_icons.Value = await _widget.LoadIconsAsync(cancellationToken).ConfigureAwait(false);
			}
		}
	}
}
