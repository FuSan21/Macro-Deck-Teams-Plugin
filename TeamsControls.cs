using Newtonsoft.Json;
using System.Collections.Generic;

namespace FuSan21.MacroDeck.Teams
{
    /// <summary>
    /// AutomationIds of the Teams meeting controls. These are stable across display
    /// languages and are identical in the full meeting window and the compact view, so a
    /// single lookup works for both.
    /// </summary>
    internal static class TeamsControls
    {
        public const string Microphone = "microphone-button";
        public const string Video = "video-button";
        public const string RaiseHand = "raisehands-button";
        public const string Share = "share-button";
        public const string Record = "recording-button";
        public const string Reaction = "reaction-menu-button";
        public const string Chat = "chat-button";
        public const string Roster = "roster-button";
        public const string Leave = "hangup-button";
        public const string More = "callingButtons-showMoreBtn";
        public const string ViewMode = "view-mode-button";

        /// <summary>
        /// Presence of the leave button is what tells us a call is running. The meeting
        /// window itself is not a usable signal: after hanging up it lingers, minimised,
        /// still titled "Meeting with …", but with all call controls gone.
        /// </summary>
        public const string InCallMarker = Leave;

        /// <summary>
        /// Reaction buttons live inside the reactions flyout and only exist in the tree
        /// while it is open, so sending one means expanding <see cref="Reaction"/> first.
        /// </summary>
        public static string ReactionId(ReactionType reaction)
        {
            switch (reaction)
            {
                case ReactionType.Love: return "heart-button";
                case ReactionType.Applause: return "applause-button";
                case ReactionType.Laugh: return "laugh-button";
                case ReactionType.Surprised: return "surprised-button";
                case ReactionType.Like:
                default: return "like-button";
            }
        }
    }

    public enum ReactionType
    {
        Like,
        Love,
        Applause,
        Laugh,
        Surprised
    }

    /// <summary>
    /// Teams encodes control state in the control's display name — there is no toggle
    /// pattern, no aria-pressed and no MSAA pressed/checked bit to read instead.
    ///
    /// Rather than storing both labels per control, only the *inactive* label is kept and
    /// state is "the name is something other than that". A control that is not muted, not
    /// sharing, not recording shows one predictable label; the moment it becomes active
    /// the label changes to something else, whatever that something is. That halves what
    /// has to be known per language and makes calibration a single step.
    /// </summary>
    public class StateLabels
    {
        /// <summary>Name shown when the microphone is live (not muted).</summary>
        public string MicUnmuted { get; set; } = "Mute mic";

        /// <summary>Name shown when the camera is off.</summary>
        public string VideoOff { get; set; } = "Turn camera on";

        /// <summary>Name shown when the hand is lowered.</summary>
        public string HandLowered { get; set; } = "Raise your hand";

        /// <summary>Name shown when nothing is being shared.</summary>
        public string NotSharing { get; set; } = "Share content";

        /// <summary>Name shown when not recording.</summary>
        public string NotRecording { get; set; } = "Record";

        [JsonIgnore]
        public bool IsDefault =>
            MicUnmuted == "Mute mic" &&
            VideoOff == "Turn camera on" &&
            HandLowered == "Raise your hand" &&
            NotSharing == "Share content" &&
            NotRecording == "Record";

        /// <summary>
        /// True when the control is in its active state, i.e. its name is present but is
        /// not the known inactive label. An absent name means "unknown", not "active".
        /// </summary>
        public static bool IsActive(string observedName, string inactiveLabel)
        {
            if (string.IsNullOrWhiteSpace(observedName))
            {
                return false;
            }

            return !string.Equals(observedName.Trim(), inactiveLabel?.Trim(), System.StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Snapshot of everything the plugin tracks about the current call.</summary>
    public class TeamsState
    {
        public bool InMeeting { get; set; }
        public bool IsMuted { get; set; }
        public bool IsVideoOn { get; set; }
        public bool IsHandRaised { get; set; }
        public bool IsSharing { get; set; }
        public bool IsRecording { get; set; }

        public static TeamsState Empty => new TeamsState();

        public bool Equals(TeamsState other)
        {
            if (other == null) return false;
            return InMeeting == other.InMeeting &&
                   IsMuted == other.IsMuted &&
                   IsVideoOn == other.IsVideoOn &&
                   IsHandRaised == other.IsHandRaised &&
                   IsSharing == other.IsSharing &&
                   IsRecording == other.IsRecording;
        }

        public IEnumerable<(string Name, bool Value)> TrackedFlags()
        {
            yield return ("in_meeting", InMeeting);
            yield return ("is_muted", IsMuted);
            yield return ("is_video_on", IsVideoOn);
            yield return ("is_hand_raised", IsHandRaised);
            yield return ("is_sharing", IsSharing);
            yield return ("is_recording_on", IsRecording);
        }
    }
}
