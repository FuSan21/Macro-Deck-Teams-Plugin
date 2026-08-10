using SuchByte.MacroDeck.ActionButton;
using SuchByte.MacroDeck.Plugins;
using System;

namespace FuSan21.MacroDeck.Teams.Actions
{
    /// <summary>
    /// Base for the Teams actions. Each one activates a single control by its
    /// AutomationId, which works regardless of Teams' display language and without
    /// bringing Teams to the foreground.
    /// </summary>
    public abstract class TeamsActionBase : PluginAction
    {
        public override bool CanConfigure => false;

        /// <summary>AutomationId of the control this action activates.</summary>
        protected abstract string AutomationId { get; }

        public override void Trigger(string clientId, ActionButton actionButton)
        {
            try
            {
                TeamsHelper.Invoke(AutomationId, Name);
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Error("Unexpected Exception:\n{0}", ex);
            }
        }
    }
}
