namespace FuSan21.TeamsPlugin.Teams;

internal enum PressKind
{
	Invoke,
	Expand,
	Collapse
}

internal enum PressOutcome
{
	Pressed,

	/// <summary>The control is absent, or does not offer the requested press right now.</summary>
	Missing,

	/// <summary>The control is there, but Teams keeps it disabled. Nothing was pressed.</summary>
	Disabled,

	/// <summary>The reaction menu, or something that looks like it, is already open. Nothing was pressed.</summary>
	MenuOpen,

	/// <summary>Teams shows a question that was not recognized. It is left open for the user.</summary>
	Unanswered
}

/// <summary>The boundary to the Teams window. Every member throws <see cref="TeamsAutomationException" /> on failure.</summary>
internal interface ITeamsAutomation
{
	Task<TeamsReading> ReadAsync(CancellationToken cancellationToken);

	/// <summary>Presses a control of one Teams window.</summary>
	Task<PressOutcome> PressAsync(nint window, string controlId, PressKind kind, CancellationToken cancellationToken);

	/// <summary>Opens the reaction menu, presses a button in it and closes the menu again.</summary>
	Task<PressOutcome> PressInReactionMenuAsync(nint window, string controlId, CancellationToken cancellationToken);

	/// <summary>Presses Leave, and Leave again when Teams asks for a confirmation.</summary>
	Task<PressOutcome> LeaveAsync(nint window, CancellationToken cancellationToken);

	/// <summary>Restores the window and asks Windows to focus it, which Windows may refuse.</summary>
	Task ShowWindowAsync(nint window, CancellationToken cancellationToken);
}

internal sealed class TeamsAutomationException : Exception
{
	public TeamsAutomationException()
	{
	}

	public TeamsAutomationException(string message)
		: base(message)
	{
	}

	public TeamsAutomationException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
