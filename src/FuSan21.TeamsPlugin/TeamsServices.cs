using FuSan21.TeamsPlugin.Actions;
using FuSan21.TeamsPlugin.Teams;
using FuSan21.TeamsPlugin.Teams.Uia;
using FuSan21.TeamsPlugin.Widgets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FuSan21.TeamsPlugin;

internal static class TeamsServices
{
	public static IServiceCollection AddTeams(this IServiceCollection services)
	{
		services.TryAddSingleton(TimeProvider.System);
		return services
			.AddSingleton<ITeamsAutomation, UiaTeamsAutomation>()
			.AddSingleton<TeamsWatcher>()
			.AddSingleton<CallController>()
			.AddSingleton<CallStatusWidget>()
			.AddSingleton<CallAction, MicrophoneAction>()
			.AddSingleton<CallAction, CameraAction>()
			.AddSingleton<CallAction, RaiseHandAction>()
			.AddSingleton<CallAction, ScreenShareAction>()
			.AddSingleton<CallAction, ChatPanelAction>()
			.AddSingleton<CallAction, PeoplePanelAction>()
			.AddSingleton<CallAction, ReactionAction>()
			.AddSingleton<CallAction, LeaveCallAction>();
	}
}
