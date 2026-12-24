using System.Diagnostics;
using System.Runtime.InteropServices;
using Interop.UIAutomationClient;
using Serilog;

namespace FuSan21.TeamsPlugin.Teams.Uia;

/// <summary>Reads and presses the Teams call controls through Windows UI Automation.</summary>
internal sealed class UiaTeamsAutomation(ILogger logger) : ITeamsAutomation, IDisposable
{
	private const string ProcessName = "ms-teams";
	private const string WindowClass = "TeamsWebView";

	// The page, readable even while the window is minimized. The window element itself then has only a title bar.
	private const string PageClass = "Chrome_RenderWidgetHostHWND";

	// UIA_E_ELEMENTNOTENABLED
	private const int ElementNotEnabled = unchecked((int)0x80040200);

	private const uint TimeoutMilliseconds = 2000;
	private static readonly TimeSpan _menuTimeout = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan _menuCloseTimeout = TimeSpan.FromSeconds(1);
	private static readonly TimeSpan _menuPollInterval = TimeSpan.FromMilliseconds(25);

	private readonly ILogger _logger = logger.ForContext<UiaTeamsAutomation>();
	private readonly UiaThread _thread = new();

	// Created and used on the UI Automation thread only, and kept for the life of the process.
	private IUIAutomation? _automation;
	private IUIAutomationCondition? _knownControls;
	private IUIAutomationCacheRequest? _controlCache;

	public Task<TeamsReading> ReadAsync(CancellationToken cancellationToken)
		=> RunAsync("Reading the Teams windows failed.", Read, cancellationToken);

	public Task<PressOutcome> PressAsync(nint window, string controlId, PressKind kind, CancellationToken cancellationToken)
		=> RunAsync($"Pressing '{controlId}' failed.", () => Press(window, controlId, kind), cancellationToken);

	public Task<PressOutcome> PressInReactionMenuAsync(nint window, string controlId, CancellationToken cancellationToken)
		=> RunAsync($"Pressing '{controlId}' in the reaction menu failed.", () => PressInMenu(window, controlId), cancellationToken);

	public Task<PressOutcome> LeaveAsync(nint window, CancellationToken cancellationToken)
		=> RunAsync("Leaving the call failed.", () => Leave(window), cancellationToken);

	public Task ShowWindowAsync(nint window, CancellationToken cancellationToken)
		=> RunAsync("Showing the call window failed.", () =>
		{
			NativeMethods.RestoreIfMinimized(window);
			using var com = new ComScope();
			try
			{
				// Windows refuses SetForegroundWindow from a background process, but accepts focus set this way.
				com.Add(EnsureAutomation().ElementFromHandle(window)).SetFocus();
			}
			catch (Exception exception) when (exception is COMException or InvalidOperationException)
			{
				// The window is restored, only not focused.
			}

			return true;
		}, cancellationToken);

	public void Dispose() => _thread.Dispose();

	private Task<T> RunAsync<T>(string failure, Func<T> work, CancellationToken cancellationToken)
		=> _thread.RunAsync(() =>
		{
#pragma warning disable CA1031 // UI Automation failures surface as COM, timeout, invalid operation and other types.
			try
			{
				return work();
			}
			catch (Exception exception)
			{
				throw new TeamsAutomationException(failure, exception);
			}
#pragma warning restore CA1031
		}, cancellationToken);

	private TeamsReading Read()
	{
		var processIds = FindProcessIds();
		if (processIds.Count == 0)
		{
			return TeamsReading.NotRunning;
		}

		// Outside the per-window handling: without UI Automation nothing is readable, and that has to surface.
		EnsureAutomation();
		var windows = new List<WindowReading>();
		foreach (var handle in NativeMethods.FindTopLevelWindows(WindowClass, processIds))
		{
			if (ReadWindow(handle) is { } window)
			{
				windows.Add(window);
			}
		}

		return new TeamsReading(true, windows);
	}

	/// <summary>Null when the window closed while it was being read.</summary>
	private WindowReading? ReadWindow(nint handle)
	{
#pragma warning disable CA1031 // One failing window must not hide the others, whatever type the failure has.
		try
		{
			var page = NativeMethods.FindDescendantWindow(handle, PageClass);
			return new WindowReading(handle, true, page == 0 ? new Dictionary<string, ControlReading>() : ReadControls(page));
		}
		catch (Exception exception)
		{
			return NativeMethods.IsWindow(handle)
				? new WindowReading(handle, false, new Dictionary<string, ControlReading>(), $"{exception.GetType().Name} 0x{exception.HResult:X8}")
				: null;
		}
#pragma warning restore CA1031
	}

	private Dictionary<string, ControlReading> ReadControls(nint page)
	{
		var automation = EnsureAutomation();
		using var com = new ComScope();
		var root = com.Add(automation.ElementFromHandle(page));
		var elements = com.Add(root.FindAllBuildCache(TreeScope.TreeScope_Descendants, _knownControls, _controlCache));
		var controls = new Dictionary<string, ControlReading>(StringComparer.Ordinal);
		for (var index = 0; index < elements.Length; index++)
		{
			var element = com.Add(elements.GetElement(index));
			controls.TryAdd(element.CachedAutomationId, new ControlReading(
				element.CachedName ?? string.Empty,
				element.GetCachedPropertyValue(UIA_PropertyIds.UIA_FullDescriptionPropertyId) as string ?? string.Empty,
				element.GetCachedPropertyValue(UIA_PropertyIds.UIA_IsInvokePatternAvailablePropertyId) is true,
				ReadExpanded(element)));
		}

		return controls;
	}

	private static bool? ReadExpanded(IUIAutomationElement element)
	{
		if (element.GetCachedPropertyValue(UIA_PropertyIds.UIA_IsExpandCollapsePatternAvailablePropertyId) is not true)
		{
			return null;
		}

		return element.GetCachedPropertyValue(UIA_PropertyIds.UIA_ExpandCollapseExpandCollapseStatePropertyId)
			is (int)ExpandCollapseState.ExpandCollapseState_Expanded;
	}

	private PressOutcome Press(nint window, string controlId, PressKind kind)
	{
		using var com = new ComScope();
		if (PageOf(com, window) is not { } root || Find(com, root, controlId) is not { } element)
		{
			return PressOutcome.Missing;
		}

		try
		{
			return kind == PressKind.Invoke ? Invoke(com, element) : SetExpanded(com, element, kind == PressKind.Expand);
		}
		catch (COMException exception) when (exception.HResult == ElementNotEnabled)
		{
			return PressOutcome.Disabled;
		}
	}

	private PressOutcome Leave(nint window)
	{
		using var com = new ComScope();
		if (PageOf(com, window) is not { } root || Find(com, root, TeamsControls.Leave) is not { } button)
		{
			return PressOutcome.Missing;
		}

		try
		{
			if (Invoke(com, button) == PressOutcome.Pressed)
			{
				return PressOutcome.Pressed;
			}

			// The buttons of the confirmation have no ids. The one that leaves carries the text of the Leave button.
			var automation = EnsureAutomation();
			var condition = com.Add(automation.CreateAndConditionFromArray(
			[
				com.Add(automation.CreatePropertyCondition(UIA_PropertyIds.UIA_ControlTypePropertyId, UIA_ControlTypeIds.UIA_ButtonControlTypeId)),
				com.Add(automation.CreatePropertyCondition(UIA_PropertyIds.UIA_IsInvokePatternAvailablePropertyId, true)),
				com.Add(automation.CreatePropertyCondition(UIA_PropertyIds.UIA_NamePropertyId, button.CurrentName))
			]));
			IUIAutomationElementArray FindAnswers() => com.Add(root.FindAll(TreeScope.TreeScope_Descendants, condition));
			if (FindAnswers().Length > 0)
			{
				return PressOutcome.MenuOpen;
			}

			if (SetExpanded(com, button, expanded: true) != PressOutcome.Pressed)
			{
				return PressOutcome.Missing;
			}

			IUIAutomationElementArray? answers = null;
			WaitUntil(() => (answers = FindAnswers()).Length > 0, _menuTimeout);
			return answers is { Length: 1 } ? Invoke(com, com.Add(answers.GetElement(0))) : PressOutcome.Unanswered;
		}
		catch (COMException exception) when (exception.HResult == ElementNotEnabled)
		{
			return PressOutcome.Disabled;
		}
	}

	private PressOutcome PressInMenu(nint window, string controlId)
	{
		using var com = new ComScope();
		if (PageOf(com, window) is not { } root)
		{
			return PressOutcome.Missing;
		}


		// The open menu removes the whole toolbar from the tree, so only a pattern taken before can close it.
		if (Find(com, root, TeamsControls.ReactionMenu) is not { } menuButton
			|| PatternOf<IUIAutomationExpandCollapsePattern>(com, menuButton, UIA_PatternIds.UIA_ExpandCollapsePatternId)
				is not { } menu)
		{
			return PressOutcome.Missing;
		}

		// Buttons found before opening would not belong to our menu, and could be a reaction to a chat message.
		if (IsPresent(root, controlId) || IsPresent(root, TeamsControls.MenuMarker))
		{
			return PressOutcome.MenuOpen;
		}

		try
		{
			menu.Expand();
			return WaitFor(com, root, controlId, _menuTimeout) is { } button ? Invoke(com, button) : PressOutcome.Missing;
		}
		catch (COMException exception) when (exception.HResult == ElementNotEnabled)
		{
			return PressOutcome.Disabled;
		}
		finally
		{
			CloseMenu(root, menu);
		}
	}

	/// <summary>Never throws: whether the button was pressed does not depend on the menu closing.</summary>
	private void CloseMenu(IUIAutomationElement root, IUIAutomationExpandCollapsePattern menu)
	{
		Exception? failure = null;
		for (var attempt = 0; attempt < 2; attempt++)
		{
#pragma warning disable CA1031 // The compact view sometimes closes the menu itself, and Collapse then fails in several ways.
			try
			{
				menu.Collapse();
			}
			catch (Exception exception)
			{
				failure = exception;
			}

			try
			{
				// The buttons outlive the menu for a moment. Pressing one of those next time would do nothing.
				if (WaitUntil(() => IsPresent(root, TeamsControls.Leave) && !IsPresent(root, TeamsControls.MenuMarker), _menuCloseTimeout))
				{
					return;
				}
			}
			catch (Exception exception)
			{
				failure = exception;
			}
#pragma warning restore CA1031
		}

		_logger.Warning(failure, "The Teams reaction menu could not be closed.");
	}

	private IUIAutomationElement? WaitFor(ComScope com, IUIAutomationElement root, string controlId, TimeSpan timeout)
	{
		IUIAutomationElement? element = null;
		WaitUntil(() => (element = Find(com, root, controlId)) is not null, timeout);
		return element;
	}

	private static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
	{
		var waited = Stopwatch.StartNew();
		while (!condition())
		{
			if (waited.Elapsed >= timeout)
			{
				return false;
			}

			Thread.Sleep(_menuPollInterval);
		}

		return true;
	}

	private bool IsPresent(IUIAutomationElement root, string controlId)
	{
		using var com = new ComScope();
		return Find(com, root, controlId) is not null;
	}

	private IUIAutomationElement? PageOf(ComScope com, nint window)
	{
		var page = NativeMethods.FindDescendantWindow(window, PageClass);
		return page == 0 ? null : com.Add(EnsureAutomation().ElementFromHandle(page));
	}

	private static PressOutcome Invoke(ComScope com, IUIAutomationElement element)
	{
		if (PatternOf<IUIAutomationInvokePattern>(com, element, UIA_PatternIds.UIA_InvokePatternId) is not { } pattern)
		{
			return PressOutcome.Missing;
		}

		pattern.Invoke();
		return PressOutcome.Pressed;
	}

	private static PressOutcome SetExpanded(ComScope com, IUIAutomationElement element, bool expanded)
	{
		if (PatternOf<IUIAutomationExpandCollapsePattern>(com, element, UIA_PatternIds.UIA_ExpandCollapsePatternId)
			is not { } pattern)
		{
			return PressOutcome.Missing;
		}

		if (expanded)
		{
			pattern.Expand();
		}
		else
		{
			pattern.Collapse();
		}

		return PressOutcome.Pressed;
	}

	private IUIAutomationElement? Find(ComScope com, IUIAutomationElement root, string controlId)
	{
		var condition = com.Add(EnsureAutomation().CreatePropertyCondition(UIA_PropertyIds.UIA_AutomationIdPropertyId, controlId));
		return com.AddOptional(root.FindFirst(TreeScope.TreeScope_Descendants, condition));
	}

	private static T? PatternOf<T>(ComScope com, IUIAutomationElement element, int patternId)
		where T : class
		=> com.AddOptional(element.GetCurrentPattern(patternId)) as T;

	private IUIAutomation EnsureAutomation()
	{
		if (_automation is not null)
		{
			return _automation;
		}

		var automation = new CUIAutomation8();
		if (automation is IUIAutomation2 timeouts)
		{
			timeouts.ConnectionTimeout = TimeoutMilliseconds;
			timeouts.TransactionTimeout = TimeoutMilliseconds;
		}

		var cache = automation.CreateCacheRequest();
		cache.AddProperty(UIA_PropertyIds.UIA_AutomationIdPropertyId);
		cache.AddProperty(UIA_PropertyIds.UIA_NamePropertyId);
		cache.AddProperty(UIA_PropertyIds.UIA_FullDescriptionPropertyId);
		cache.AddProperty(UIA_PropertyIds.UIA_IsInvokePatternAvailablePropertyId);
		cache.AddProperty(UIA_PropertyIds.UIA_IsExpandCollapsePatternAvailablePropertyId);
		cache.AddProperty(UIA_PropertyIds.UIA_ExpandCollapseExpandCollapseStatePropertyId);
		_controlCache = cache;
		_knownControls = automation.CreateOrConditionFromArray(TeamsControls.Read
			.Select(id => automation.CreatePropertyCondition(UIA_PropertyIds.UIA_AutomationIdPropertyId, id))
			.ToArray());
		return _automation = automation;
	}

	private static HashSet<int> FindProcessIds()
	{
		var ids = new HashSet<int>();
		foreach (var process in Process.GetProcessesByName(ProcessName))
		{
			using (process)
			{
				ids.Add(process.Id);
			}
		}

		return ids;
	}
}
