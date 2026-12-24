namespace FuSan21.TeamsPlugin.Teams;

/// <param name="Expanded">Null when the control has no expand state.</param>
internal sealed record ControlReading(string Name, string Description, bool CanInvoke, bool? Expanded);

/// <param name="IsReadable">False when the window exists but UI Automation failed on it.</param>
/// <param name="Failure">The kind of that failure, for the log.</param>
internal sealed record WindowReading(
	nint Handle,
	bool IsReadable,
	IReadOnlyDictionary<string, ControlReading> Controls,
	string? Failure = null)
{
	public bool IsCall => Controls.ContainsKey(TeamsControls.Leave);

	public bool HasHeader => Controls.ContainsKey(TeamsControls.Header);
}

/// <summary>What Teams showed at one moment, before any interpretation.</summary>
internal sealed record TeamsReading(bool IsRunning, IReadOnlyList<WindowReading> Windows)
{
	public static TeamsReading NotRunning { get; } = new(false, []);
}
