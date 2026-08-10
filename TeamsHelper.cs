using FuSan21.MacroDeck.Teams.Uia;
using System;
using System.Threading;

namespace FuSan21.MacroDeck.Teams
{
    /// <summary>
    /// Reads and drives Microsoft Teams through UI Automation.
    ///
    /// This replaces the local WebSocket API Teams used to expose on port 8124, which
    /// Microsoft retired on 30 June 2026 (MC1266901) along with its privacy setting. UI
    /// Automation reaches the same controls — and a few the old API never offered, such as
    /// recording — and works while Teams is minimised, in compact view, or in the
    /// background, because Invoke activates a control without giving it focus.
    /// </summary>
    public static class TeamsHelper
    {
        private const string TeamsWindowClass = "TeamsWebView";
        private const string ChromiumRendererClass = "Chrome_RenderWidgetHostHWND";

        private const int PollInCallMs = 750;
        private const int PollIdleMs = 3000;

        // The reactions flyout animates in, so the buttons are not in the tree immediately.
        private const int ReactionAttempts = 8;
        private const int ReactionRetryMs = 120;

        private static readonly object Gate = new object();

        private static UiaControlSurface _surface;
        private static Timer _timer;
        private static TeamsState _last = TeamsState.Empty;
        private static bool _available;

        /// <summary>True when Teams' meeting controls are currently reachable.</summary>
        public static bool IsAvailable => _available;

        public static string LastError { get; private set; }

        /// <summary>Raised when availability changes, for the toolbar status icon.</summary>
        public static event EventHandler AvailabilityChanged;

        public static void Start(Configuration configuration)
        {
            Stop();

            lock (Gate)
            {
                try
                {
                    LastError = null;

                    if (configuration != null && configuration.ActivateAccessibility)
                    {
                        // Without this, Teams' WebView2 never builds an accessibility tree
                        // and every control is invisible to us.
                        AccessibilityActivator.Activate();
                    }

                    _surface = new UiaControlSurface(TeamsWindowClass, ChromiumRendererClass);
                    _timer = new Timer(_ => Poll(), null, 250, PollIdleMs);

                    PluginInstance.Logger.Info("Teams UI Automation watcher started");
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    PluginInstance.Logger.Error("Failed to start Teams watcher:\n{0}", ex);
                    AvailabilityChanged?.Invoke(null, EventArgs.Empty);
                }
            }
        }

        public static void Stop()
        {
            lock (Gate)
            {
                try
                {
                    _timer?.Dispose();
                    _timer = null;
                    _surface?.Dispose();
                    _surface = null;
                }
                catch (Exception ex)
                {
                    PluginInstance.Logger.Error("Error stopping Teams watcher:\n{0}", ex);
                }
                finally
                {
                    _available = false;
                    _last = TeamsState.Empty;
                    PluginInstance.Plugin?.ResetVariables();
                    AvailabilityChanged?.Invoke(null, EventArgs.Empty);
                }
            }
        }

        /// <summary>Activates a Teams control, guarding against it not being present.</summary>
        public static bool Invoke(string automationId, string description)
        {
            var surface = _surface;
            if (surface == null)
            {
                PluginInstance.Logger.Warning("Ignoring '{0}': watcher not running", description);
                return false;
            }

            try
            {
                surface.Refresh();
                if (!surface.Invoke(automationId))
                {
                    PluginInstance.Logger.Warning("Ignoring '{0}': control not available (are you in a call?)", description);
                    return false;
                }

                PluginInstance.Logger.Trace("Invoked '{0}'", description);

                // Reflect the change immediately rather than waiting for the next tick.
                Poll();
                return true;
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Error("Failed to invoke '{0}':\n{1}", description, ex);
                return false;
            }
        }

        /// <summary>
        /// Sends a reaction. The reaction buttons only exist while the flyout is open, so
        /// this expands the menu first and then waits for the button to appear — the flyout
        /// animates in, so it is not there on the first look.
        /// </summary>
        public static bool SendReaction(ReactionType reaction, string description)
        {
            var surface = _surface;
            if (surface == null)
            {
                PluginInstance.Logger.Warning("Ignoring '{0}': watcher not running", description);
                return false;
            }

            var reactionId = TeamsControls.ReactionId(reaction);

            try
            {
                surface.Refresh();

                if (!surface.IsPresent(reactionId) && !surface.Expand(TeamsControls.Reaction))
                {
                    PluginInstance.Logger.Warning("Ignoring '{0}': reactions menu unavailable (are you in a call?)", description);
                    return false;
                }

                for (var attempt = 0; attempt < ReactionAttempts; attempt++)
                {
                    // Quiet: the first attempt or two normally miss while the flyout
                    // animates in. Only a total failure is worth reporting.
                    if (surface.Invoke(reactionId, quiet: true))
                    {
                        PluginInstance.Logger.Info("Sent reaction {0}", reaction);
                        return true;
                    }

                    Thread.Sleep(ReactionRetryMs);
                    surface.Refresh();
                }

                PluginInstance.Logger.Warning("Reaction '{0}' did not appear after opening the menu", reaction);
                return false;
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Error("Failed to send reaction '{0}':\n{1}", reaction, ex);
                return false;
            }
        }

        /// <summary>Expands a menu-style Teams control such as the reactions flyout.</summary>
        public static bool Expand(string automationId, string description)
        {
            var surface = _surface;
            if (surface == null)
            {
                PluginInstance.Logger.Warning("Ignoring '{0}': watcher not running", description);
                return false;
            }

            try
            {
                surface.Refresh();
                return surface.Expand(automationId);
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Error("Failed to expand '{0}':\n{1}", description, ex);
                return false;
            }
        }

        private static void Poll()
        {
            var surface = _surface;
            if (surface == null)
            {
                return;
            }

            try
            {
                surface.Refresh();

                var inCall = surface.IsPresent(TeamsControls.InCallMarker);
                var state = inCall ? ReadState(surface) : TeamsState.Empty;

                SetAvailability(inCall);
                RetuneTimer(inCall);

                if (!state.Equals(_last))
                {
                    var previous = _last;
                    _last = state;
                    PluginInstance.Plugin?.ApplyState(previous, state);
                }
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Trace("Poll failed: {0}", ex.Message);
            }
        }

        private static TeamsState ReadState(UiaControlSurface surface)
        {
            var labels = PluginInstance.Plugin?.configuration?.Labels ?? new StateLabels();

            var state = new TeamsState
            {
                InMeeting = true,
                // The mic button reads "Mute mic" while live, so anything else means muted.
                IsMuted = StateLabels.IsActive(surface.ReadName(TeamsControls.Microphone), labels.MicUnmuted),
                IsVideoOn = StateLabels.IsActive(surface.ReadName(TeamsControls.Video), labels.VideoOff),
                IsHandRaised = StateLabels.IsActive(surface.ReadName(TeamsControls.RaiseHand), labels.HandLowered),
                IsSharing = StateLabels.IsActive(surface.ReadName(TeamsControls.Share), labels.NotSharing),
                IsRecording = StateLabels.IsActive(surface.ReadName(TeamsControls.Record), labels.NotRecording)
            };

            return state;
        }

        private static void SetAvailability(bool available)
        {
            if (_available == available)
            {
                return;
            }

            _available = available;
            PluginInstance.Logger.Info(available ? "Teams call detected" : "No Teams call");
            AvailabilityChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>Poll quickly during a call, slowly the rest of the time.</summary>
        private static void RetuneTimer(bool inCall)
        {
            try
            {
                _timer?.Change(inCall ? PollInCallMs : PollIdleMs, inCall ? PollInCallMs : PollIdleMs);
            }
            catch { }
        }

        /// <summary>
        /// Reads the current name of a control, for the configurator's calibration step on
        /// non-English installs.
        /// </summary>
        public static string ReadControlName(string automationId)
        {
            var surface = _surface;
            if (surface == null)
            {
                return null;
            }

            surface.Refresh();
            return surface.ReadName(automationId);
        }
    }
}
