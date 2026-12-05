using System;
using System.Drawing;
using System.Windows.Forms;

namespace PixelBoardDesktop
{
    public class SettingsForm : Form
    {
        private AppConfig _config;
        private ComboBox _voiceModeCombo;
        private CheckBox _autoInsertCheck;
        private CheckBox _ramblerCleanupCheck;
        private TextBox _optionalGeminiBox;

        public SettingsForm(AppConfig config)
        {
            _config = config;
            InitializeUi();
            LoadValues();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win32Helper.EnableAcrylicGlass(Handle);
        }

        private void InitializeUi()
        {
            Text = "PixelBoard Options";
            Size = new Size(430, 300);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(18, 20, 30);
            ForeColor = Color.FromArgb(240, 242, 250);
            Font = new Font("Segoe UI", 9.5f);

            Label header = new Label
            {
                Text = "Voice & AI Options (No API Key Required)",
                Font = new Font("Segoe UI Semibold", 10.5f),
                ForeColor = Color.FromArgb(196, 181, 253),
                Location = new Point(20, 16),
                Size = new Size(380, 24)
            };
            Controls.Add(header);

            Label modeLbl = new Label
            {
                Text = "Voice Engine:",
                Location = new Point(20, 56),
                Size = new Size(105, 22),
                ForeColor = Color.FromArgb(204, 210, 228)
            };
            Controls.Add(modeLbl);

            _voiceModeCombo = new ComboBox
            {
                Location = new Point(130, 53),
                Size = new Size(265, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(32, 35, 48),
                ForeColor = Color.White
            };
            _voiceModeCombo.Items.AddRange(new object[]
            {
                "Multilingual (Every Language, Chrome Speech)",
                "Windows Offline (English Only)"
            });
            Controls.Add(_voiceModeCombo);

            _autoInsertCheck = new CheckBox
            {
                Text = "Auto-type dictated text into active app",
                Location = new Point(20, 96),
                Size = new Size(370, 24),
                ForeColor = Color.FromArgb(228, 232, 244)
            };
            Controls.Add(_autoInsertCheck);

            _ramblerCleanupCheck = new CheckBox
            {
                Text = "Rambler cleanup (strip um/uh, fix self-corrections)",
                Location = new Point(20, 126),
                Size = new Size(380, 24),
                ForeColor = Color.FromArgb(228, 232, 244)
            };
            Controls.Add(_ramblerCleanupCheck);

            Label gemLbl = new Label
            {
                Text = "Optional Gemini Key:",
                Location = new Point(20, 166),
                Size = new Size(130, 22),
                ForeColor = Color.FromArgb(172, 180, 204)
            };
            Controls.Add(gemLbl);

            _optionalGeminiBox = new TextBox
            {
                Location = new Point(155, 163),
                Size = new Size(240, 24),
                UseSystemPasswordChar = true,
                BackColor = Color.FromArgb(32, 35, 48),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            Controls.Add(_optionalGeminiBox);

            PillButton saveBtn = new PillButton
            {
                Text = "Save",
                Location = new Point(226, 212),
                Size = new Size(80, 32),
                FillColor = Color.FromArgb(124, 92, 255),
                GradientEndColor = Color.FromArgb(92, 68, 212),
                CornerRadius = 15
            };
            saveBtn.Click += OnSaveClick;
            Controls.Add(saveBtn);

            PillButton cancelBtn = new PillButton
            {
                Text = "Cancel",
                Location = new Point(314, 212),
                Size = new Size(80, 32),
                FillColor = Color.FromArgb(46, 50, 66),
                CornerRadius = 15
            };
            cancelBtn.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancelBtn);
        }

        private void LoadValues()
        {
            _voiceModeCombo.SelectedIndex = string.Equals(_config.VoiceMode, "Offline", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            _autoInsertCheck.Checked = _config.AutoInsertIntoApp;
            _ramblerCleanupCheck.Checked = _config.RamblerCleanupEnabled;
            _optionalGeminiBox.Text = _config.OptionalGeminiKey ?? "";
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            _config.VoiceMode = (_voiceModeCombo.SelectedIndex == 1) ? "Offline" : "Multilingual";
            _config.AutoInsertIntoApp = _autoInsertCheck.Checked;
            _config.RamblerCleanupEnabled = _ramblerCleanupCheck.Checked;
            _config.OptionalGeminiKey = _optionalGeminiBox.Text.Trim();
            _config.Save();
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
