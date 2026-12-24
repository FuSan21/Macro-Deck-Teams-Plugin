using System.Runtime.InteropServices;

namespace FuSan21.TeamsPlugin.Teams.Uia;

/// <summary>Releases COM objects at the end of a scope, so Teams does not keep their providers alive until our next GC.</summary>
internal sealed class ComScope : IDisposable
{
	private readonly List<object> _objects = [];

	public T Add<T>(T instance)
		where T : class
	{
		_objects.Add(instance);
		return instance;
	}

	public T? AddOptional<T>(T? instance)
		where T : class
		=> instance is null ? null : Add(instance);

	public void Dispose()
	{
		if (!OperatingSystem.IsWindows())
		{
			return;
		}

		for (var index = _objects.Count - 1; index >= 0; index--)
		{
			Marshal.ReleaseComObject(_objects[index]);
		}

		_objects.Clear();
	}
}
