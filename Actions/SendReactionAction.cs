using FuSan21.MacroDeck.Teams.UI;
using SuchByte.MacroDeck.ActionButton;
using SuchByte.MacroDeck.GUI;
using SuchByte.MacroDeck.GUI.CustomControls;
using SuchByte.MacroDeck.Plugins;
using System;

namespace FuSan21.MacroDeck.Teams.Actions
{
    public class SendReactionAction : PluginAction
    {
        public override string Name => "Send Reaction";

        public override string Description => "Send a reaction (Like, Love, Applause, Laugh or Surprised) in Microsoft Teams";

        public override bool CanConfigure => true;

        public override ActionConfigControl GetActionConfigControl(ActionConfigurator actionConfigurator)
        {
            return new ReactionConfig(this);
        }

        public override void Trigger(string clientId, ActionButton actionButton)
        {
            try
            {
                var reaction = ReactionConfig.LoadConfig(Configuration)?.Reaction ?? ReactionType.Like;
                TeamsHelper.SendReaction(reaction, $"{Name} ({reaction})");
            }
            catch (Exception ex)
            {
                PluginInstance.Logger.Error("Unexpected Exception:\n{0}", ex);
            }
        }
    }
}
