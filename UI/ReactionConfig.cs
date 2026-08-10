using Newtonsoft.Json;
using SuchByte.MacroDeck.GUI.CustomControls;
using SuchByte.MacroDeck.Plugins;
using System;
using System.Windows.Forms;

namespace FuSan21.MacroDeck.Teams.UI
{
    public class ReactionConfig : ActionConfigControl
    {
        public class ReactionSettings
        {
            public ReactionType Reaction { get; set; } = ReactionType.Like;
        }

        private readonly PluginAction _action;
        private readonly RoundedComboBox _reaction;

        public ReactionConfig(PluginAction action)
        {
            _action = action;
            Dock = DockStyle.Fill;

            _reaction = new RoundedComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 200
            };
            _reaction.Items.AddRange(Enum.GetNames(typeof(ReactionType)));
            _reaction.SelectedIndex = 0;

            var layout = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(10)
            };
            layout.Controls.Add(new Label { Text = "Reaction", AutoSize = true });
            layout.Controls.Add(_reaction);
            Controls.Add(layout);

            LoadConfig();
        }

        private void LoadConfig()
        {
            var config = LoadConfig(_action.Configuration);
            if (config == null)
            {
                return;
            }

            var index = _reaction.Items.IndexOf(config.Reaction.ToString());
            if (index >= 0)
            {
                _reaction.SelectedIndex = index;
            }
        }

        public override bool OnActionSave()
        {
            if (!Enum.TryParse<ReactionType>(_reaction.SelectedItem?.ToString(), out var reaction))
            {
                reaction = ReactionType.Like;
            }

            _action.Configuration = JsonConvert.SerializeObject(new ReactionSettings { Reaction = reaction });
            _action.ConfigurationSummary = reaction.ToString();
            return true;
        }

        public static ReactionSettings LoadConfig(string configuration)
        {
            if (string.IsNullOrWhiteSpace(configuration))
            {
                return null;
            }

            try
            {
                return JsonConvert.DeserializeObject<ReactionSettings>(configuration);
            }
            catch
            {
                return null;
            }
        }
    }
}
