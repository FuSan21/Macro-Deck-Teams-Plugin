using FuSan21.MacroDeck.Teams.Actions;
using SuchByte.MacroDeck.Events;
using SuchByte.MacroDeck.GUI;
using SuchByte.MacroDeck.GUI.CustomControls;
using SuchByte.MacroDeck.Plugins;
using SuchByte.MacroDeck.Profiles;
using SuchByte.MacroDeck.Variables;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FuSan21.MacroDeck.Teams
{
    public static class PluginInstance
    {
        public static AppLogger Logger;
        public static TeamsPlugin Plugin;
    }

    public class TeamsPlugin : MacroDeckPlugin
    {
        public Configuration configuration;

        public override bool CanConfigure => true;

        private ContentSelectorButton statusButton = new ContentSelectorButton();
        private readonly ToolTip statusToolTip = new ToolTip();
        private MainWindow mainWindow;

        private readonly MeetingStateChangedEvent _stateChangedEvent = new MeetingStateChangedEvent();

        public class VariableState
        {
            public string Name { get; set; }
            public VariableType Type { get; set; } = VariableType.Bool;
            public object Value { get; set; } = false;
        }

        public TeamsPlugin()
        {
            PluginInstance.Plugin ??= this;
            PluginInstance.Logger ??= new AppLogger();
            SuchByte.MacroDeck.MacroDeck.OnMainWindowLoad += MacroDeck_OnMainWindowLoad;
        }

        public override void Enable()
        {
            try
            {
                configuration ??= new Configuration(this);
                ResetVariables();

                Actions = new List<PluginAction>
                {
                    new ToggleMuteAction(),
                    new ToggleVideoAction(),
                    new ToggleHandAction(),
                    new ToggleSharingAction(),
                    new ToggleRecordingAction(),
                    new ToggleChatAction(),
                    new ToggleRosterAction(),
                    new SendReactionAction(),
                    new LeaveCallAction(),
                };

                EventManager.RegisterEvent(_stateChangedEvent);
                TeamsHelper.AvailabilityChanged += TeamsHelper_AvailabilityChanged;

                if (SuchByte.MacroDeck.MacroDeck.MainWindow != null && !SuchByte.MacroDeck.MacroDeck.MainWindow.IsDisposed)
                {
                    MacroDeck_OnMainWindowLoad(SuchByte.MacroDeck.MacroDeck.MainWindow, EventArgs.Empty);
                }

                ApplyEnabledState();
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Error("Unexpected Exception:\n{0}", ex);
            }
        }

        /// <summary>
        /// Starts or stops the watcher to match the configured state. Safe to call
        /// repeatedly — the configurator uses it when the setting is toggled.
        /// </summary>
        public void ApplyEnabledState()
        {
            if (configuration != null && configuration.Enabled)
            {
                TeamsHelper.Start(configuration);
            }
            else
            {
                PluginInstance.Logger.Info("Teams integration is disabled");
                TeamsHelper.Stop();
            }

            UpdateStatusButton();
        }

        #region Variables

        public void SetVariable(VariableState variableState)
        {
            VariableManager.SetValue($"teams_{variableState.Name}", variableState.Value, variableState.Type, this, null);
        }

        public void SetVariable(VariableState[] variableStates)
        {
            foreach (var state in variableStates)
            {
                SetVariable(state);
            }
        }

        /// <summary>Applies a new state snapshot to variables and fires change events.</summary>
        public void ApplyState(TeamsState previous, TeamsState current)
        {
            if (current == null)
            {
                return;
            }

            SetVariable(new[]
            {
                new VariableState { Name = "in_meeting", Value = current.InMeeting },
                new VariableState { Name = "is_muted", Value = current.IsMuted },
                new VariableState { Name = "is_video_on", Value = current.IsVideoOn },
                new VariableState { Name = "is_hand_raised", Value = current.IsHandRaised },
                new VariableState { Name = "is_sharing", Value = current.IsSharing },
                new VariableState { Name = "is_recording_on", Value = current.IsRecording },
            });

            if (current.InMeeting)
            {
                SetSharedVariables(current);
            }
            else if (previous != null && previous.InMeeting)
            {
                ClearSharedVariables();
            }

            FireChangedEvents(previous, current);
        }

        /// <summary>
        /// Platform-neutral variables so one button layout can serve Teams, Zoom and Meet.
        /// Only written during an active call, so the other plugins can own them the rest
        /// of the time.
        /// </summary>
        private void SetSharedVariables(TeamsState state)
        {
            VariableManager.SetValue("meeting_platform", "teams", VariableType.String, this, null);
            VariableManager.SetValue("meeting_in_meeting", true, VariableType.Bool, this, null);
            VariableManager.SetValue("meeting_is_muted", state.IsMuted, VariableType.Bool, this, null);
            VariableManager.SetValue("meeting_camera_on", state.IsVideoOn, VariableType.Bool, this, null);
        }

        private void ClearSharedVariables()
        {
            // Only surrender the shared slot if this plugin is the one holding it —
            // otherwise leaving a Teams call would clobber an in-progress Zoom or Meet call.
            var platform = Array.Find(VariableManager.Variables, v => v.Name == "meeting_platform")?.Value;
            if (!string.IsNullOrEmpty(platform) && !platform.Equals("teams", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            VariableManager.SetValue("meeting_platform", "none", VariableType.String, this, null);
            VariableManager.SetValue("meeting_in_meeting", false, VariableType.Bool, this, null);
            VariableManager.SetValue("meeting_is_muted", false, VariableType.Bool, this, null);
            VariableManager.SetValue("meeting_camera_on", false, VariableType.Bool, this, null);
        }

        public void ResetVariables()
        {
            ApplyState(null, TeamsState.Empty);
            ClearSharedVariables();
        }

        #endregion

        #region Events

        private void FireChangedEvents(TeamsState previous, TeamsState current)
        {
            if (previous == null)
            {
                return;
            }

            var before = new Dictionary<string, bool>();
            foreach (var flag in previous.TrackedFlags())
            {
                before[flag.Name] = flag.Value;
            }

            foreach (var flag in current.TrackedFlags())
            {
                if (before.TryGetValue(flag.Name, out var was) && was != flag.Value)
                {
                    _stateChangedEvent.Trigger(flag.Name);
                }
            }
        }

        public class MeetingStateChangedEvent : IMacroDeckEvent
        {
            public string Name => "Teams meeting state changed";

            public EventHandler<MacroDeckEventArgs> OnEvent { get; set; }

            public List<string> ParameterSuggestions
            {
                get
                {
                    var suggestions = new List<string>();
                    foreach (var flag in TeamsState.Empty.TrackedFlags())
                    {
                        suggestions.Add(flag.Name);
                    }
                    return suggestions;
                }
                set { }
            }

            public void Trigger(string parameter)
            {
                if (OnEvent == null)
                {
                    return;
                }

                try
                {
                    foreach (var profile in ProfileManager.Profiles)
                    {
                        foreach (var folder in profile.Folders)
                        {
                            if (folder.ActionButtons == null)
                            {
                                continue;
                            }

                            var buttons = folder.ActionButtons.FindAll(actionButton =>
                                actionButton.EventListeners != null &&
                                actionButton.EventListeners.Find(listener =>
                                    listener.EventToListen != null &&
                                    listener.EventToListen.Equals(Name)) != null);

                            foreach (var actionButton in buttons)
                            {
                                OnEvent(this, new MacroDeckEventArgs
                                {
                                    ActionButton = actionButton,
                                    Parameter = parameter,
                                });
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    PluginInstance.Logger.Error("Failed to dispatch state changed event:\n{0}", ex);
                }
            }
        }

        #endregion

        #region Status button

        private void MacroDeck_OnMainWindowLoad(object sender, EventArgs e)
        {
            try
            {
                mainWindow = sender as MainWindow;
                statusButton = new ContentSelectorButton
                {
                    BackgroundImageLayout = ImageLayout.Zoom
                };
                statusButton.Click += StatusButton_Click;
                mainWindow?.contentButtonPanel.Controls.Add(statusButton);
                UpdateStatusButton();
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Error("Unexpected Exception:\n{0}", ex);
            }
        }

        private void TeamsHelper_AvailabilityChanged(object sender, EventArgs e) => UpdateStatusButton();

        private void UpdateStatusButton()
        {
            try
            {
                if (mainWindow == null || !mainWindow.IsHandleCreated || statusButton == null || statusButton.IsDisposed)
                {
                    return;
                }

                mainWindow.BeginInvoke(new Action(() =>
                {
                    // The icon reports whether the integration is switched on; call state
                    // goes in the tooltip, since "off" is the more important thing to spot.
                    var enabled = configuration != null && configuration.Enabled;
                    statusButton.BackgroundImage = enabled ? Icons.Enabled : Icons.Disabled;

                    string tooltip;
                    if (!enabled)
                    {
                        tooltip = "Teams — disabled";
                    }
                    else
                    {
                        tooltip = TeamsHelper.IsAvailable ? "Teams — in a call" : "Teams — no call detected";
                        if (!string.IsNullOrWhiteSpace(TeamsHelper.LastError))
                        {
                            tooltip += $" — {TeamsHelper.LastError}";
                        }
                    }

                    statusToolTip.SetToolTip(statusButton, tooltip);
                }));
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Error("Unexpected Exception:\n{0}", ex);
            }
        }

        private void StatusButton_Click(object sender, EventArgs e) => OpenConfigurator();

        #endregion

        public override void OpenConfigurator()
        {
            using var configurator = new UI.ConfigurationForm(configuration);
            configurator.ShowDialog();
        }
    }
}
