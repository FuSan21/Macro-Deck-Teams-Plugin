using SuchByte.MacroDeck.GUI.CustomControls;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace FuSan21.MacroDeck.Teams.UI
{
    public class ConfigurationForm : DialogForm
    {
        private readonly Configuration _config;

        /// <summary>
        /// Wrap width for the wordy labels. Everything else sizes to content, so this is
        /// effectively what sets the dialog's width.
        /// </summary>
        private const int TextWidth = 430;

        private readonly FlowLayoutPanel _layout;

        private readonly Label _status = new Label { AutoSize = true };
        private readonly Label _error = new Label { AutoSize = true, MaximumSize = new Size(TextWidth, 0), ForeColor = Color.OrangeRed };
        private readonly Label _calibration = new Label { AutoSize = true, MaximumSize = new Size(TextWidth, 0) };
        private readonly CheckBox _activate = new CheckBox { Text = "Allow Teams accessibility activation", AutoSize = true };
        private readonly CheckBox _enabled = new CheckBox { Text = "Enable Teams integration", AutoSize = true };

        public ConfigurationForm(Configuration config)
        {
            _config = config;

            Text = "Teams Plugin";
            StartPosition = FormStartPosition.CenterParent;

            // Sized from its content rather than hardcoded, so the dialog stays correct
            // across DPI scaling and however long the status and calibration text turns out.
            var layout = new FlowLayoutPanel
            {
                Location = new Point(0, 0),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(16),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            _layout = layout;

            // Kept deliberately short — the reasoning behind these settings lives in the
            // README rather than in a dialog people read once.
            layout.Controls.Add(_status);
            layout.Controls.Add(_error);
            layout.Controls.Add(Spacer());

            layout.Controls.Add(_enabled);
            layout.Controls.Add(_activate);
            layout.Controls.Add(Hint("Required — Teams only reveals its controls to assistive software."));
            layout.Controls.Add(Spacer());

            layout.Controls.Add(_calibration);
            layout.Controls.Add(Hint("Calibrate only if Teams is not in English. Do it in a call, unmuted, camera off."));

            var buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                Margin = new Padding(0, 6, 0, 0)
            };

            var calibrate = new ButtonPrimary { Text = "Calibrate", AutoSize = true };
            calibrate.Click += Calibrate_Click;
            buttons.Controls.Add(calibrate);

            var reset = new ButtonPrimary { Text = "Reset", AutoSize = true };
            reset.Click += Reset_Click;
            buttons.Controls.Add(reset);

            var save = new ButtonPrimary { Text = "Save", AutoSize = true };
            save.Click += Save_Click;
            buttons.Controls.Add(save);

            layout.Controls.Add(buttons);
            Controls.Add(layout);

            _enabled.Checked = _config?.Enabled ?? true;
            _activate.Checked = _config?.ActivateAccessibility ?? false;
            _enabled.CheckedChanged += (s, e) => UpdateStatus();

            TeamsHelper.AvailabilityChanged += TeamsHelper_AvailabilityChanged;
            UpdateStatus();
            FitToContent();
        }

        /// <summary>
        /// Matches the window to whatever the layout actually needs. Called again after
        /// status text changes, since the error line appears and disappears.
        /// </summary>
        private void FitToContent()
        {
            if (IsDisposed || _layout == null)
            {
                return;
            }

            var preferred = _layout.PreferredSize;
            ClientSize = new Size(preferred.Width + Padding.Horizontal, preferred.Height + Padding.Vertical);
        }

        private static Control Spacer() => new Label { Height = 8, Width = 1 };

        private static Label Hint(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(TextWidth - 20, 0),
            ForeColor = Color.Gray,
            Margin = new Padding(20, 0, 0, 4)
        };

        private void TeamsHelper_AvailabilityChanged(object sender, EventArgs e) => UpdateStatus();

        private void UpdateStatus()
        {
            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                // Reflect the checkbox rather than the saved value, so the dialog stays
                // honest between ticking the box and pressing Save.
                var enabled = _enabled.Checked;
                _activate.Enabled = enabled;

                _status.Text = !enabled
                    ? "Status: disabled"
                    : TeamsHelper.IsAvailable
                        ? "Status: in a Teams call — controls detected"
                        : "Status: no Teams call detected";

                var error = TeamsHelper.LastError;
                _error.Visible = !string.IsNullOrWhiteSpace(error);
                _error.Text = string.IsNullOrWhiteSpace(error) ? string.Empty : $"Last error: {error}";

                var labels = _config?.Labels;
                _calibration.Text = labels == null || labels.IsDefault
                    ? "Language: English (built in)"
                    : $"Language: calibrated (\"{labels.MicUnmuted}\")";

                // The error line toggles visibility, so the window has to re-fit.
                FitToContent();
            }));
        }

        /// <summary>
        /// Records the control names for the inactive state. Only the inactive label is
        /// needed — any other label the control shows means the feature is active — so one
        /// capture is enough for any language.
        /// </summary>
        private void Calibrate_Click(object sender, EventArgs e)
        {
            if (_config == null)
            {
                return;
            }

            if (!_config.Enabled)
            {
                Notify("Enable the Teams integration and press Save first, then calibrate.");
                return;
            }

            if (!TeamsHelper.IsAvailable)
            {
                Notify("Join a Teams call first, then calibrate.");
                return;
            }

            var mic = TeamsHelper.ReadControlName(TeamsControls.Microphone);
            var video = TeamsHelper.ReadControlName(TeamsControls.Video);
            var hand = TeamsHelper.ReadControlName(TeamsControls.RaiseHand);
            var share = TeamsHelper.ReadControlName(TeamsControls.Share);
            var record = TeamsHelper.ReadControlName(TeamsControls.Record);

            if (string.IsNullOrWhiteSpace(mic) || string.IsNullOrWhiteSpace(video))
            {
                Notify("Could not read the Teams controls. Make sure you are in a call and that " +
                       "accessibility activation is enabled above.");
                return;
            }

            var labels = _config.Labels ?? new StateLabels();
            labels.MicUnmuted = mic;
            labels.VideoOff = video;
            if (!string.IsNullOrWhiteSpace(hand)) labels.HandLowered = hand;
            if (!string.IsNullOrWhiteSpace(share)) labels.NotSharing = share;
            if (!string.IsNullOrWhiteSpace(record)) labels.NotRecording = record;
            _config.Labels = labels;
            _config.Save();

            UpdateStatus();
            Notify($"Calibrated.\n\nMic: \"{mic}\"\nCamera: \"{video}\"");
        }

        private static void Notify(string message)
        {
            using var box = new SuchByte.MacroDeck.GUI.CustomControls.MessageBox();
            box.ShowDialog("Teams Plugin", message, MessageBoxButtons.OK);
        }

        private void Reset_Click(object sender, EventArgs e)
        {
            if (_config == null)
            {
                return;
            }

            _config.Labels = new StateLabels();
            _config.Save();
            UpdateStatus();
        }

        private void Save_Click(object sender, EventArgs e)
        {
            if (_config == null)
            {
                return;
            }

            _config.Enabled = _enabled.Checked;
            _config.ActivateAccessibility = _activate.Checked;
            _config.Save();

            // Starts or stops the watcher and refreshes the toolbar icon to match.
            PluginInstance.Plugin?.ApplyEnabledState();
            UpdateStatus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            TeamsHelper.AvailabilityChanged -= TeamsHelper_AvailabilityChanged;
            base.OnFormClosed(e);
        }
    }
}
