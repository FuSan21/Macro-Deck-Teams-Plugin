using SuchByte.MacroDeck.GUI.CustomControls;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace FuSan21.MacroDeck.Teams.UI
{
    public class ConfigurationForm : DialogForm
    {
        private readonly Configuration _config;

        private readonly Label _status = new Label { AutoSize = true };
        private readonly Label _error = new Label { AutoSize = true, MaximumSize = new Size(400, 0), ForeColor = Color.OrangeRed };
        private readonly Label _calibration = new Label { AutoSize = true, MaximumSize = new Size(400, 0) };
        private readonly CheckBox _activate = new CheckBox { Text = "Allow Teams accessibility activation", AutoSize = true };

        public ConfigurationForm(Configuration config)
        {
            _config = config;

            Text = "Teams Plugin";
            Width = 470;
            Height = 480;
            StartPosition = FormStartPosition.CenterParent;

            var layout = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(16),
                AutoScroll = true
            };

            layout.Controls.Add(_status);
            layout.Controls.Add(_error);
            layout.Controls.Add(Spacer());

            layout.Controls.Add(_activate);
            layout.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(400, 0),
                ForeColor = Color.Gray,
                Text = "Teams is built on a browser engine that only exposes its controls once it " +
                       "believes assistive software is running. To trigger that, the plugin briefly " +
                       "sets the Windows \"screen reader present\" flag and then puts it straight back. " +
                       "The flag is system-wide for the moment it is set, which is why this is opt-in. " +
                       "It only needs doing once each time Teams starts."
            });
            layout.Controls.Add(Spacer());

            layout.Controls.Add(new Label { Text = "Language calibration", AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
            layout.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(400, 0),
                ForeColor = Color.Gray,
                Text = "Teams reports mute and camera state only through its button labels, which are " +
                       "translated. English is built in. On any other language, join a call, make sure " +
                       "you are UNMUTED with your camera OFF and your hand DOWN, then press Calibrate."
            });
            layout.Controls.Add(_calibration);

            var calibrate = new ButtonPrimary { Text = "Calibrate from current state", AutoSize = true };
            calibrate.Click += Calibrate_Click;
            layout.Controls.Add(calibrate);

            var reset = new ButtonPrimary { Text = "Reset to English", AutoSize = true };
            reset.Click += Reset_Click;
            layout.Controls.Add(reset);
            layout.Controls.Add(Spacer());

            var save = new ButtonPrimary { Text = "Save", AutoSize = true };
            save.Click += Save_Click;
            layout.Controls.Add(save);

            Controls.Add(layout);

            _activate.Checked = _config?.ActivateAccessibility ?? false;

            TeamsHelper.AvailabilityChanged += TeamsHelper_AvailabilityChanged;
            UpdateStatus();
        }

        private static Control Spacer() => new Label { Height = 10, Width = 1 };

        private void TeamsHelper_AvailabilityChanged(object sender, EventArgs e) => UpdateStatus();

        private void UpdateStatus()
        {
            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                _status.Text = TeamsHelper.IsAvailable
                    ? "Status: in a Teams call — controls detected"
                    : "Status: no Teams call detected";

                var error = TeamsHelper.LastError;
                _error.Visible = !string.IsNullOrWhiteSpace(error);
                _error.Text = string.IsNullOrWhiteSpace(error) ? string.Empty : $"Last error: {error}";

                var labels = _config?.Labels;
                _calibration.Text = labels == null || labels.IsDefault
                    ? "Using built-in English labels."
                    : $"Calibrated: mic \"{labels.MicUnmuted}\", camera \"{labels.VideoOff}\", hand \"{labels.HandLowered}\".";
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
            Notify($"Calibrated.\n\nMicrophone (live): \"{mic}\"\nCamera (off): \"{video}\"");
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

            _config.ActivateAccessibility = _activate.Checked;
            _config.Save();
            TeamsHelper.Start(_config);
            UpdateStatus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            TeamsHelper.AvailabilityChanged -= TeamsHelper_AvailabilityChanged;
            base.OnFormClosed(e);
        }
    }
}
