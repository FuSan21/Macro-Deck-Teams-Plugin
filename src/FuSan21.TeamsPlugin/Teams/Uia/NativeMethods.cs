using System.Runtime.InteropServices;

namespace FuSan21.TeamsPlugin.Teams.Uia;

internal static partial class NativeMethods
{
	private const int ClassNameCapacity = 256;
	private const int Restore = 9;

	private delegate bool WindowCallback(nint window, nint parameter);

	/// <summary>Visible (or minimized) top-level windows whose class is <paramref name="className" /> and whose process is listed.</summary>
	public static List<nint> FindTopLevelWindows(string className, HashSet<int> processIds)
	{
		var windows = new List<nint>();
		EnumWindows((window, _) =>
		{
			if (IsWindowVisible(window)
				&& ClassNameOf(window) == className
				&& GetWindowThreadProcessId(window, out var processId) != 0
				&& processIds.Contains((int)processId))
			{
				windows.Add(window);
			}

			return true;
		}, 0);
		return windows;
	}

	public static nint FindDescendantWindow(nint parent, string className)
	{
		nint found = 0;
		EnumChildWindows(parent, (window, _) =>
		{
			if (ClassNameOf(window) != className)
			{
				return true;
			}

			found = window;
			return false;
		}, 0);
		return found;
	}

	/// <summary>Best effort: Windows may refuse the foreground change and flash the taskbar button instead.</summary>
	public static void BringToFront(nint window)
	{
		if (IsIconic(window))
		{
			ShowWindow(window, Restore);
		}

		SetForegroundWindow(window);
	}

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static partial bool IsWindow(nint window);

	private static unsafe string ClassNameOf(nint window)
	{
		var buffer = stackalloc char[ClassNameCapacity];
		var length = GetClassName(window, buffer, ClassNameCapacity);
		return new string(buffer, 0, length);
	}

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool EnumWindows(WindowCallback callback, nint parameter);

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool EnumChildWindows(nint parent, WindowCallback callback, nint parameter);

	[LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
	private static unsafe partial int GetClassName(nint window, char* buffer, int capacity);

	[LibraryImport("user32.dll")]
	private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool IsIconic(nint window);

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool IsWindowVisible(nint window);

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool ShowWindow(nint window, int command);

	[LibraryImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool SetForegroundWindow(nint window);
}
