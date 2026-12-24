# Microsoft Teams Plugin for Macro Deck

Control your Microsoft Teams calls from [Macro Deck 3](https://macro-deck.app): microphone, camera, raised hand,
screen sharing, reactions, chat and people panels, and leave. Buttons show the real state of the call, also when you
change something in Teams itself.

<a href="https://macro-deck.app/store/com.fusan21.microsoft-teams">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://assets.macro-deck.app/branding/Open%20in%20the%20Macro%20Deck%20Store%20Badge%20Dark.png">
    <img alt="Open in the Macro Deck Store" src="https://assets.macro-deck.app/branding/Open%20in%20the%20Macro%20Deck%20Store%20Badge%20Light.png" height="56">
  </picture>
</a>

This is an independent project. It is not made, endorsed or supported by Microsoft or Macro Deck.

## Requirements

- Windows with the new Microsoft Teams app (`ms-teams.exe`). Teams in a browser and classic Teams are not supported.
- Macro Deck 3.1 or newer.

No account, sign-in or API key is needed. Install the plugin, join a call and add a button.

## Actions

| Action | Choices |
| --- | --- |
| Microphone | Toggle, Mute, Unmute |
| Camera | Toggle, Turn on, Turn off |
| Raise hand | Toggle, Raise, Lower |
| Screen sharing | Stop sharing or open the Teams picker, Stop sharing |
| Chat panel, People panel | Toggle, Open, Close |
| Send reaction | Like, Love, Applause, Laugh, Surprised |
| Leave call | Also while sharing, and when Teams is set to ask for confirmation |

Every action can drive the state and the icon of its button. In the button editor, use the action as the state
provider, and as the icon provider if you want the matching icon.

A fixed choice such as **Mute** is safe to press twice: if you are already muted, nothing happens. An action reports a
failure when Teams did not do what was asked.

## Variables

| Variable | Value |
| --- | --- |
| `teams_status` | `not_running`, `idle`, `in_call` or `controls_hidden` |
| `teams_in_meeting` | true or false |
| `teams_is_muted`, `teams_is_video_on`, `teams_is_hand_raised`, `teams_is_sharing` | true or false during a call |
| `teams_call_duration` | seconds since the call started |

A value that is not known is unavailable, not `false`. Outside a call that applies to all of them except
`teams_status` and `teams_in_meeting`.

## Events

**Teams call started** and **Teams call ended** can start an automation, for example to open your meeting folder. The
second one carries the call's `duration` in seconds when the start is known. For everything else, use Macro Deck's
own Variable Changed trigger.

## Widget

**Teams call status** shows the call time with your microphone and camera state.

## Teams in another language

Teams shows whether you are muted, whether your camera is on and whether your hand is raised only in words. English
works out of the box. For any other language, open the plugin's settings during a call and follow the two calibration
steps. A meeting with only you in it is enough. Repeat it after changing the language of Teams, and after pinning or
unpinning **Raise hand** on the meeting toolbar.

Everything else works in every language without calibration.

## Limitations

- Starting a share opens the Teams picker. You choose what to share there.
- While the share picker or the reaction menu is open, Teams can hide its toolbar. Actions then fail with a message until
  you close it.
- Sending a reaction, or raising your hand, opens the reaction menu in Teams for a moment.
- Buttons you removed from the Teams meeting toolbar cannot be pressed.
- Teams shows its own call timer only some time into a call, for example when a second person joins. From then on the
  duration follows that timer, so it can jump back once. If Macro Deck starts during a call, the duration is available
  once that timer is running and the meeting window is not minimized.
- With two calls at once, the plugin stays with the one it saw first.
- Recording is not supported.

## Privacy

The plugin reads the buttons of the Teams call window through Windows UI Automation, the interface screen readers use,
and presses them for you. It does not read chats, names or meeting titles, does not change Teams' settings and makes no
network requests of its own. Calibration stores the texts of three Teams buttons in Macro Deck.

## Development

Needs the .NET 10 SDK and the plugin CLI in the version named in `Directory.Packages.props`.

```bash
dotnet build -c Release -warnaserror
dotnet test -c Release
macrodeck-plugin run --project src/FuSan21.TeamsPlugin
macrodeck-plugin build --source src/FuSan21.TeamsPlugin --output ./artifacts
```

`macrodeck-plugin test` runs the real actions, so leave your Teams calls first. The rules for changing the code are in
[AGENTS.md](AGENTS.md).

## License

[MIT](LICENSE). Third-party components are listed in [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES).
