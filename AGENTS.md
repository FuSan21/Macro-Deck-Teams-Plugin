# Agent guidance

This file must be kept up to date. When a rule here stops matching reality, or a new rule emerges from
work in this repository, update this file as part of that change rather than leaving it to drift.

This repository is the Microsoft Teams plugin for Macro Deck 3. It controls calls in the new Teams client
(`ms-teams.exe`, Windows only) through Windows UI Automation. [README.md](README.md) is the human-facing
guide; this file is the rule set for changing the code.

## Orientation

```
src/FuSan21.TeamsPlugin/
  Program.cs             builder chain, a few lines and a RunAsync
  PluginIntegration.cs   the integration: lifecycle and capability opt-ins
  manifest.json          identity, icon, entrypoint, bundled icon pack
  macrodeck-build.json   one publish target per declared entrypoint
  Teams/                 readings, the pure state reader and the watcher
  Teams/Uia/             everything that touches UI Automation or Win32
  Actions/ Variables/ Events/ Settings/ Widgets/   one capability each
  Localization/Strings.resx   default-culture strings; Strings.<tag>.resx per language
  icon-packs/            the bundled `call` pack, built by scripts/build-icon-pack.py from assets/lucide
tests/FuSan21.TeamsPlugin.Tests/   behaviour tests with Teams faked at ITeamsAutomation
```

Documentation: <https://docs.macro-deck.app>. Use the pages and SDK source of the pinned SDK version, and look
there rather than guessing.

## Teams rules

These come from live tests. Repeat the test before changing one.

- Press controls only by AutomationId and only in the call window. Teams shows a "Meet now" button in chats,
  so pressing by name or in another window can ring people.
- Read the `Chrome_RenderWidgetHostHWND` child of a Teams window. The window element itself is nearly empty
  while Teams is minimized.
- Never derive "the call ended" from a missing toolbar alone. The reaction menu and the share picker remove
  the whole toolbar while they are open.
- The reaction menu does not close itself. Take its ExpandCollapse pattern before opening it and collapse
  through that; once it is open the menu button is gone from the tree.
- `share-button` uses Expand both to open the picker and to stop a share. Check the sharing state first.
- The picker does not always cover the toolbar. `share-button` being expanded also means that it is open.
- Teams ignores a hand press that follows the previous one too soon, so `RaiseHandAction` spaces them out.
- A disabled button throws `0x80040200` and was not pressed, so that press may be repeated. No other failure may.
- Names and descriptions are translated. Read state from them only through `TeamsLabels`.
- The meeting toolbar is customizable, so any button except Leave can be missing.
- No FlaUI, WinForms, WPF or `System.Windows.Automation`: they need the Windows Desktop runtime, which Macro
  Deck does not ship.
- Never log or store window titles, meeting names, participant names or chat text.
- Action, state, event and variable ids are persisted in user profiles. Never rename a released one.
- `macrodeck-plugin test` executes the real actions. Run it only while Teams is not in a call.

## Store gate

A plugin is published through the Macro Deck Store, and the Creator Portal refuses a build that breaks
its policy. The policy changes over time, so never rely on a copy, on memory or on an earlier fetch in
the same session. **Fetch every document below again before you start a change and again before you call
it done.** If one cannot be fetched, say so and stop rather than assuming it still says what it said last
time.

| What | Where |
| --- | --- |
| Creator Guidelines (Markdown) | <https://api.macro-deck.app/api/v1/public/creator-guidelines> |
| Blocked packages (JSON) | <https://api.macro-deck.app/api/v1/public/dependency-policy/blocked-packages> |
| Minimum SDK version and allowed Macro Deck packages (JSON) | <https://api.macro-deck.app/api/v1/public/dependency-policy/sdk> |

A change is not done until all six hold:

1. **The plugin follows the Creator Guidelines.** Read the whole document, not just the part that seems
   relevant, and check the change against every rule in it. Where a rule here and the guidelines
   disagree, the guidelines win. Point out the conflict so this file can be corrected.
2. **No blocked package is used.** Check every entry in `blockedPackages` against the full dependency
   graph (`dotnet list package --include-transitive`), not only the packages referenced directly. An
   entry matches by `packagePattern`. A `versionPattern` of `null` blocks every version. Otherwise only
   the matching versions are blocked. `reason` says why. Replace the package or restructure the code
   that needs it. Never work around a block by vendoring, renaming or loading the package some other
   way.
3. **The Macro Deck SDK is at least `minimumSdkVersion`.** The Macro Deck packages are pinned through `MacroDeckSdkVersion` in `Directory.Packages.props`. The CLI version
in the workflows must be the same. Never build against a local package feed.

## Packing a plugin release

```bash
macrodeck-plugin build --source src/FuSan21.TeamsPlugin --output ./artifacts
macrodeck-plugin inspect --artifact ./artifacts/<id>-<version>.macroDeckPlugin
```

`build` reads `macrodeck-build.json`, publishes each runtime identifier the manifest declares into its
`runtimes/<rid>/` slot and packs the result. `--rid <rid>` builds one platform, for a CI matrix job.

A `dotnet build -c Release` output is *not* packable: the manifest points at `runtimes/<rid>/`, which
only `build` assembles, so `validate`/`pack` against `bin/Release/net10.0` fails on a missing entrypoint.
Adding a platform means adding it to `entrypoints` **and** `macrodeck-build.json`.

Plugins are **framework-dependent** by default: each entrypoint names `runtimes/<rid>/<Name>.dll` with
`"runtime": { "kind": "FrameworkDependent", "dotnetVersion": "10.0" }`, and each target publishes with
`--self-contained false -p:UseAppHost=false`. Macro Deck ships a .NET 10 runtime (ASP.NET Core
included) with the host and runs the plugin on it, which is also why it appears as `dotnet` in process
lists. Go self-contained only for a runtime Macro Deck does not ship: remove the `runtime` block, point
`executable` at the apphost (no `.dll`; `.exe` on Windows) and publish with `--self-contained true`.
Keep the manifest and `macrodeck-build.json` on the same pairing; mixing them fails validation.

Packing validates first, recomputes every `files[]` digest from disk and fills in `languages` from
`Localization/`, discarding whatever the source manifest declared - so never hand-maintain either.
Signing happens *after* packing, against the packed manifest; sign earlier and the digest will not
match.

## Workflow

- Work on a branch, not directly on `main`. Use `feature/`, `fix/`, `refactor/`, `chore/`, `docs/` or
  `ci/` with a short kebab-case description, and an issue number where one exists.
- Keep changes focused; no unrelated reformatting.
- Do not push or open a pull request unless asked.
- Do not add AI attribution or co-author trailers.
- Update `README.md` when the build, run, packaging or capability story changes. Update this file when a
  rule here stops being true.
