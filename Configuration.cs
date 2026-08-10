using Newtonsoft.Json;
using SuchByte.MacroDeck.Plugins;

namespace FuSan21.MacroDeck.Teams
{
    public class Configuration
    {
        [JsonIgnore]
        private readonly TeamsPlugin _plugin;

        /// <summary>
        /// Whether the integration runs at all. Turning it off stops the watcher, clears
        /// the variables and leaves Teams alone, without having to uninstall the plugin.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Whether the plugin may briefly raise the system "screen reader present" flag so
        /// Teams' WebView2 builds an accessibility tree. Without it Teams exposes no
        /// controls at all, but it is a system-wide flag while set, so it stays opt-in.
        /// </summary>
        public bool ActivateAccessibility { get; set; } = false;

        /// <summary>
        /// The control names that mean "inactive" in the user's Teams display language.
        /// Defaults are English; the configurator can calibrate them for any locale.
        /// </summary>
        public StateLabels Labels { get; set; } = new StateLabels();

        public Configuration(TeamsPlugin plugin)
        {
            if (plugin != null)
            {
                _plugin = plugin;
                Reload();
            }
        }

        public void Save()
        {
            PluginConfiguration.SetValue(_plugin, "config", JsonConvert.SerializeObject(this));
        }

        public void Reload()
        {
            var json = PluginConfiguration.GetValue(_plugin, "config");
            if (string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            try
            {
                var config = JsonConvert.DeserializeObject<Configuration>(json);
                if (config == null)
                {
                    return;
                }

                Enabled = config.Enabled;
                ActivateAccessibility = config.ActivateAccessibility;
                Labels = config.Labels ?? new StateLabels();
            }
            catch { }
        }
    }
}
