using FuSan21.TeamsPlugin.Teams;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Events;

namespace FuSan21.TeamsPlugin.Events;

internal static class TeamsEvents
{
	private const string CallStarted = "call-started";
	private const string CallEnded = "call-ended";
	private const string Duration = "duration";

	public static IReadOnlyList<EventDefinition> Definitions { get; } =
	[
		new()
		{
			Id = CallStarted,
			Name = Strings.Events.CallStarted.Name(),
			Description = Strings.Events.CallStarted.Description(),
			Category = Strings.Events.Category()
		},
		new()
		{
			Id = CallEnded,
			Name = Strings.Events.CallEnded.Name(),
			Description = Strings.Events.CallEnded.Description(),
			Category = Strings.Events.Category(),
			PayloadParameters = [ActionParameter.Number(Duration, label: Strings.Events.CallEnded.Duration())]
		}
	];

	public static void Publish(IEventPublisher events, CallEvent callEvent)
	{
		if (callEvent.Kind == CallEventKind.Started)
		{
			events.Publish(CallStarted);
		}
		else if (callEvent.Duration is { } duration)
		{
			events.Publish(CallEnded, new Dictionary<string, object?> { [Duration] = Math.Floor(duration.TotalSeconds) });
		}
		else
		{
			events.Publish(CallEnded);
		}
	}
}
