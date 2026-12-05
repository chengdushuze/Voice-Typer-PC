using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;

namespace PixelBoardDesktop
{
    public class LangItem
    {
        public string Name { get; set; }
        public string Code { get; set; }
        public override string ToString() { return Name; }
    }

    public class MainForm : Form
    {
        private AppConfig _config;
        private VoiceEngine _voiceEngine;
        private IntPtr _lastTargetWindow = IntPtr.Zero;
        private string _undoBackup = string.Empty;
        private string _baseTextBeforeVoice = string.Empty;

        private NotifyIcon _trayIcon;
        private Panel _topBar;
        private ComboBox _langCombo;
        private PillButton _voiceBtn;
        private PillButton _settingsBtn;
        private PillButton _minBtn;
        private PillButton _closeBtn;

        private RoundedCard _editorCard;
        private TextBox _editorBox;
        private Label _statusLabel;

        private PillButton _replaceBtn;
        private PillButton _copyBtn;
        private PillButton _undoBtn;
        private PillButton _clearBtn;

        private Panel _footerDivider;
        private Label _creditPrefixLabel;
        private LinkLabel _creditLinkLabel;

        private bool _resizing;
        private Point _resizeStartMouse;
        private Size _resizeStartSize;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        public MainForm()
        {
            _config = AppConfig.Load();
            _voiceEngine = new VoiceEngine();
            _voiceEngine.TranscriptUpdated += OnVoiceTranscriptUpdated;
            _voiceEngine.FinalPhraseReady += OnVoiceFinalPhraseReady;
            _voiceEngine.StatusChanged += OnVoiceStatusChanged;
            _voiceEngine.ListeningEnded += OnVoiceListeningEnded;

            InitializeUi();
            InitializeTray();
            LayoutResponsive();
        }

        private void InitializeUi()
        {
            Text = "Voice Typer";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ShowInTaskbar = true;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(710, 400);
            MinimumSize = new Size(640, 320);
            TopMost = true;
            Opacity = 0.94;
            BackColor = Color.FromArgb(16, 18, 26);
            ForeColor = Color.FromArgb(242, 245, 255);
            Font = new Font("Segoe UI", 9.5f);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);

            // Frosted Glass Header Bar
            _topBar = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(Width, 64),
                BackColor = Color.FromArgb(24, 27, 38)
            };
            _topBar.MouseDown += OnDragMouseDown;
            Controls.Add(_topBar);

            Label titleLabel = new Label
            {
                Text = "Voice Typer",
                Font = new Font("Segoe UI Semibold", 13.5f),
                ForeColor = Color.FromArgb(214, 198, 255),
                Location = new Point(22, 11),
                AutoSize = true,
                BackColor = Color.Transparent
            };
            titleLabel.MouseDown += OnDragMouseDown;
            _topBar.Controls.Add(titleLabel);

            Label subLabel = new Label
            {
                Text = "Multilingual Rambler Dictation",
                Font = new Font("Segoe UI", 8f),
                ForeColor = Color.FromArgb(148, 158, 188),
                Location = new Point(23, 37),
                AutoSize = true,
                BackColor = Color.Transparent
            };
            subLabel.MouseDown += OnDragMouseDown;
            _topBar.Controls.Add(subLabel);

            _langCombo = new ComboBox
            {
                Size = new Size(176, 26),
                DropDownStyle = ComboBoxStyle.DropDown,
                AutoCompleteMode = AutoCompleteMode.SuggestAppend,
                AutoCompleteSource = AutoCompleteSource.ListItems,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(36, 40, 56),
                ForeColor = Color.FromArgb(236, 240, 252),
                Font = new Font("Segoe UI", 8.8f)
            };
            PopulateLanguages();
            _langCombo.SelectedIndexChanged += delegate
            {
                LangItem item = _langCombo.SelectedItem as LangItem;
                if (item != null)
                {
                    _config.VoiceLanguage = item.Code;
                    _config.Save();
                }
            };
            _topBar.Controls.Add(_langCombo);

            _voiceBtn = new PillButton
            {
                Text = "Start Voice (Ctrl+Alt+V)",
                Size = new Size(158, 36),
                FillColor = Color.FromArgb(72, 92, 224),
                GradientEndColor = Color.FromArgb(50, 64, 178),
                BorderColor = Color.FromArgb(115, 170, 195, 255),
                CornerRadius = 18
            };
            _voiceBtn.Click += delegate { ToggleVoiceTyping(false); };
            _topBar.Controls.Add(_voiceBtn);

            _settingsBtn = new PillButton
            {
                Text = "...",
                Size = new Size(28, 30),
                FillColor = Color.FromArgb(38, 42, 58),
                BorderColor = Color.FromArgb(60, 255, 255, 255),
                CornerRadius = 15
            };
            _settingsBtn.Click += delegate { OpenSettings(); };
            _topBar.Controls.Add(_settingsBtn);

            _minBtn = new PillButton
            {
                Text = "_",
                Size = new Size(24, 30),
                FillColor = Color.FromArgb(38, 42, 58),
                BorderColor = Color.FromArgb(60, 255, 255, 255),
                CornerRadius = 12
            };
            _minBtn.Click += delegate { HideToTray(); };
            _topBar.Controls.Add(_minBtn);

            _closeBtn = new PillButton
            {
                Text = "x",
                Size = new Size(24, 30),
                FillColor = Color.FromArgb(72, 38, 50),
                BorderColor = Color.FromArgb(75, 255, 130, 150),
                CornerRadius = 12
            };
            _closeBtn.Click += delegate { ExitApp(); };
            _topBar.Controls.Add(_closeBtn);

            // Frosted Glass Transcript Card
            _editorCard = new RoundedCard
            {
                CardColor = Color.FromArgb(25, 28, 40),
                CardBorderColor = Color.FromArgb(75, 255, 255, 255),
                CornerRadius = 18
            };
            Controls.Add(_editorCard);

            _editorBox = new TextBox
            {
                Location = new Point(16, 14),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(25, 28, 40),
                ForeColor = Color.FromArgb(242, 245, 255),
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10.5f)
            };
            _editorCard.Controls.Add(_editorBox);

            // Bottom Glass Action Bar
            _replaceBtn = new PillButton
            {
                Text = "Insert into App",
                Size = new Size(144, 35),
                FillColor = Color.FromArgb(32, 128, 92),
                GradientEndColor = Color.FromArgb(20, 92, 66),
                BorderColor = Color.FromArgb(100, 110, 231, 183),
                CornerRadius = 17
            };
            _replaceBtn.Click += delegate { InsertOrReplaceInTargetApp(); };
            Controls.Add(_replaceBtn);

            _copyBtn = new PillButton
            {
                Text = "Copy",
                Size = new Size(76, 35),
                FillColor = Color.FromArgb(40, 44, 60),
                BorderColor = Color.FromArgb(65, 255, 255, 255),
                CornerRadius = 17
            };
            _copyBtn.Click += delegate
            {
                if (!string.IsNullOrEmpty(_editorBox.Text))
                {
                    Clipboard.SetText(_editorBox.Text);
                    SetStatus("Copied to clipboard.");
                }
            };
            Controls.Add(_copyBtn);

            _undoBtn = new PillButton
            {
                Text = "Undo",
                Size = new Size(74, 35),
                FillColor = Color.FromArgb(40, 44, 60),
                BorderColor = Color.FromArgb(65, 255, 255, 255),
                CornerRadius = 17
            };
            _undoBtn.Click += delegate
            {
                if (!string.IsNullOrEmpty(_undoBackup))
                {
                    _editorBox.Text = _undoBackup;
                    SetStatus("Restored previous text.");
                }
            };
            Controls.Add(_undoBtn);

            _clearBtn = new PillButton
            {
                Text = "Clear",
                Size = new Size(74, 35),
                FillColor = Color.FromArgb(40, 44, 60),
                BorderColor = Color.FromArgb(65, 255, 255, 255),
                CornerRadius = 17
            };
            _clearBtn.Click += delegate
            {
                _undoBackup = _editorBox.Text;
                _editorBox.Clear();
                SetStatus("Cleared.");
            };
            Controls.Add(_clearBtn);

            _statusLabel = new Label
            {
                Text = "Ready — Press Ctrl+Alt+V anywhere to dictate in your selected language",
                ForeColor = Color.FromArgb(158, 168, 198),
                Font = new Font("Segoe UI", 8.2f),
                BackColor = Color.Transparent
            };
            Controls.Add(_statusLabel);

            // Professional Attribution Footer
            _footerDivider = new Panel
            {
                Height = 1,
                BackColor = Color.FromArgb(38, 42, 58)
            };
            Controls.Add(_footerDivider);

            _creditPrefixLabel = new Label
            {
                Text = "Created by Chengdu Shuze International",
                Font = new Font("Segoe UI Semibold", 8.2f),
                ForeColor = Color.FromArgb(172, 180, 208),
                AutoSize = true,
                BackColor = Color.Transparent
            };
            Controls.Add(_creditPrefixLabel);

            _creditLinkLabel = new LinkLabel
            {
                Text = "www.chengdushuze.com",
                Font = new Font("Segoe UI", 8.2f),
                LinkColor = Color.FromArgb(156, 178, 255),
                ActiveLinkColor = Color.White,
                LinkBehavior = LinkBehavior.HoverUnderline,
                AutoSize = true,
                BackColor = Color.Transparent
            };
            _creditLinkLabel.LinkClicked += delegate
            {
                try { System.Diagnostics.Process.Start("https://www.chengdushuze.com"); } catch { }
            };
            Controls.Add(_creditLinkLabel);

            MouseDown += OnFormMouseDown;
            MouseMove += OnFormMouseMove;
            MouseUp += OnFormMouseUp;
        }

        private void LayoutResponsive()
        {
            if (_topBar == null || _editorCard == null) return;

            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int pad = 22;

            _topBar.Width = w;
            _closeBtn.Location = new Point(w - 34, 17);
            _minBtn.Location = new Point(w - 62, 17);
            _settingsBtn.Location = new Point(w - 94, 17);

            int voiceW = Math.Max(168, TextRenderer.MeasureText(_voiceBtn.Text, _voiceBtn.Font).Width + 30);
            _voiceBtn.Size = new Size(voiceW, 36);
            _voiceBtn.Location = new Point(w - 102 - voiceW, 14);

            int langX = Math.Max(206, _voiceBtn.Left - 184);
            int langW = Math.Max(140, _voiceBtn.Left - langX - 8);
            _langCombo.Size = new Size(langW, 26);
            _langCombo.Location = new Point(langX, 19);

            int editorTop = 78;
            int bottomAreaHeight = 104;
            int editorHeight = Math.Max(80, h - editorTop - bottomAreaHeight);

            _editorCard.Location = new Point(pad, editorTop);
            _editorCard.Size = new Size(w - pad * 2, editorHeight);
            _editorBox.Size = new Size(_editorCard.Width - 32, _editorCard.Height - 28);

            int btnY = editorTop + editorHeight + 12;
            int repW = Math.Max(140, TextRenderer.MeasureText(_replaceBtn.Text, _replaceBtn.Font).Width + 28);
            int copyW = Math.Max(72, TextRenderer.MeasureText(_copyBtn.Text, _copyBtn.Font).Width + 28);
            int undoW = Math.Max(72, TextRenderer.MeasureText(_undoBtn.Text, _undoBtn.Font).Width + 28);
            int clrW = Math.Max(72, TextRenderer.MeasureText(_clearBtn.Text, _clearBtn.Font).Width + 28);

            _replaceBtn.Size = new Size(repW, 35);
            _copyBtn.Size = new Size(copyW, 35);
            _undoBtn.Size = new Size(undoW, 35);
            _clearBtn.Size = new Size(clrW, 35);

            _replaceBtn.Location = new Point(pad, btnY);
            _copyBtn.Location = new Point(_replaceBtn.Right + 8, btnY);
            _undoBtn.Location = new Point(_copyBtn.Right + 8, btnY);
            _clearBtn.Location = new Point(_undoBtn.Right + 8, btnY);

            _statusLabel.Location = new Point(pad, btnY + 42);
            _statusLabel.Size = new Size(w - pad * 2, 18);

            _footerDivider.Location = new Point(pad, h - 32);
            _footerDivider.Size = new Size(w - pad * 2, 1);

            _creditPrefixLabel.Location = new Point(pad, h - 24);
            _creditLinkLabel.Location = new Point(w - pad - _creditLinkLabel.Width - 10, h - 24);

            ApplyRoundedWindowRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutResponsive();
        }

        private void OnFormMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.X >= Width - 22 && e.Y >= Height - 22)
            {
                _resizing = true;
                _resizeStartMouse = PointToScreen(e.Location);
                _resizeStartSize = Size;
            }
        }

        private void OnFormMouseMove(object sender, MouseEventArgs e)
        {
            if (_resizing)
            {
                Point cur = PointToScreen(e.Location);
                int nw = Math.Max(MinimumSize.Width, _resizeStartSize.Width + (cur.X - _resizeStartMouse.X));
                int nh = Math.Max(MinimumSize.Height, _resizeStartSize.Height + (cur.Y - _resizeStartMouse.Y));
                Size = new Size(nw, nh);
            }
            else if (e.X >= Width - 22 && e.Y >= Height - 22)
            {
                Cursor = Cursors.SizeNWSE;
            }
            else
            {
                Cursor = Cursors.Default;
            }
        }

        private void OnFormMouseUp(object sender, MouseEventArgs e)
        {
            _resizing = false;
        }

        private void PopulateLanguages()
        {
            var langs = new List<LangItem>
            {
                new LangItem { Name = "English (US)", Code = "en-US" },
                new LangItem { Name = "English (India)", Code = "en-IN" },
                new LangItem { Name = "English (UK)", Code = "en-GB" },
                new LangItem { Name = "Hinglish (Hindi + English)", Code = "hi-Latn" },
                new LangItem { Name = "Hindi (हिन्दी)", Code = "hi-IN" },
                new LangItem { Name = "Marathi (मराठी)", Code = "mr-IN" },
                new LangItem { Name = "Gujarati (ગુજરાતી)", Code = "gu-IN" },
                new LangItem { Name = "Tamil (தமிழ்)", Code = "ta-IN" },
                new LangItem { Name = "Telugu (తెలుగు)", Code = "te-IN" },
                new LangItem { Name = "Bengali (বাংলা)", Code = "bn-IN" },
                new LangItem { Name = "Kannada (ಕನ್ನಡ)", Code = "kn-IN" },
                new LangItem { Name = "Malayalam (മലയാളം)", Code = "ml-IN" },
                new LangItem { Name = "Punjabi (ਪੰਜਾਬੀ)", Code = "pa-IN" },
                new LangItem { Name = "Odia (ଓଡ଼ିଆ)", Code = "or-IN" },
                new LangItem { Name = "Urdu (اردو)", Code = "ur-PK" },
                new LangItem { Name = "Nepali (नेपाली)", Code = "ne-NP" },
                new LangItem { Name = "Arabic (العربية)", Code = "ar-SA" },
                new LangItem { Name = "Spanish (Español)", Code = "es-ES" },
                new LangItem { Name = "Spanish (Mexico)", Code = "es-MX" },
                new LangItem { Name = "French (Français)", Code = "fr-FR" },
                new LangItem { Name = "German (Deutsch)", Code = "de-DE" },
                new LangItem { Name = "Italian (Italiano)", Code = "it-IT" },
                new LangItem { Name = "Portuguese (Brasil)", Code = "pt-BR" },
                new LangItem { Name = "Portuguese (Portugal)", Code = "pt-PT" },
                new LangItem { Name = "Russian (Русский)", Code = "ru-RU" },
                new LangItem { Name = "Ukrainian (Українська)", Code = "uk-UA" },
                new LangItem { Name = "Polish (Polski)", Code = "pl-PL" },
                new LangItem { Name = "Dutch (Nederlands)", Code = "nl-NL" },
                new LangItem { Name = "Swedish (Svenska)", Code = "sv-SE" },
                new LangItem { Name = "Norwegian (Norsk)", Code = "nb-NO" },
                new LangItem { Name = "Danish (Dansk)", Code = "da-DK" },
                new LangItem { Name = "Finnish (Suomi)", Code = "fi-FI" },
                new LangItem { Name = "Greek (Ελληνικά)", Code = "el-GR" },
                new LangItem { Name = "Turkish (Türkçe)", Code = "tr-TR" },
                new LangItem { Name = "Persian (فارسی)", Code = "fa-IR" },
                new LangItem { Name = "Hebrew (עברית)", Code = "he-IL" },
                new LangItem { Name = "Japanese (日本語)", Code = "ja-JP" },
                new LangItem { Name = "Korean (한국어)", Code = "ko-KR" },
                new LangItem { Name = "Chinese (Simplified)", Code = "zh-CN" },
                new LangItem { Name = "Chinese (Traditional)", Code = "zh-TW" },
                new LangItem { Name = "Indonesian (Bahasa)", Code = "id-ID" },
                new LangItem { Name = "Malay (Bahasa Melayu)", Code = "ms-MY" },
                new LangItem { Name = "Vietnamese (Tiếng Việt)", Code = "vi-VN" },
                new LangItem { Name = "Thai (ไทย)", Code = "th-TH" },
                new LangItem { Name = "Filipino (Tagalog)", Code = "fil-PH" },
                new LangItem { Name = "Swahili (Kiswahili)", Code = "sw-KE" }
            };

            _langCombo.Items.AddRange(langs.ToArray());
            int idx = 0;
            for (int i = 0; i < langs.Count; i++)
            {
                if (string.Equals(langs[i].Code, _config.VoiceLanguage, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            _langCombo.SelectedIndex = idx;
        }

        private void ApplyRoundedWindowRegion()
        {
            using (GraphicsPath path = RoundHelper.CreateRoundRect(new Rectangle(0, 0, Width, Height), 24))
            {
                Region = new Region(path);
            }
        }

        private void InitializeTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Toggle Voice Typing (Ctrl+Alt+V)", null, delegate { ToggleVoiceTyping(true); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Show Voice Typer", null, delegate { ShowAndFocus(); });
            menu.Items.Add("Options", null, delegate { OpenSettings(); });
            menu.Items.Add("Exit", null, delegate { ExitApp(); });

            _trayIcon = new NotifyIcon
            {
                Icon = Icon ?? SystemIcons.Application,
                Text = "Voice Typer — Created by Chengdu Shuze International",
                ContextMenuStrip = menu,
                Visible = true
            };
            _trayIcon.DoubleClick += delegate { ShowAndFocus(); };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            PromptCertificateConsentOnce();
        }

        private void PromptCertificateConsentOnce()
        {
            if (_config.CertificatePromptShown) return;
            _config.CertificatePromptShown = true;
            _config.Save();

            try
            {
                X509Certificate cert = X509Certificate.CreateFromSignedFile(Application.ExecutablePath);
                if (cert == null) return;

                X509Chain chain = new X509Chain();
                bool alreadyTrusted = chain.Build(new X509Certificate2(cert));
                if (alreadyTrusted) return;

                DialogResult ans = MessageBox.Show(
                    this,
                    "Voice Typer is signed by:\n" + cert.Subject + "\n\nWould you like to open the publisher certificate in Windows Certificate Viewer to review and optionally trust it?",
                    "Voice Typer — Publisher Certificate Consent",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );
                if (ans == DialogResult.Yes)
                {
                    string cerPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "PixelBoardDesktop",
                        "ChengduShuze_CodeSigning.cer"
                    );
                    string dir = Path.GetDirectoryName(cerPath);
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllBytes(cerPath, cert.Export(X509ContentType.Cert));
                    Process.Start(cerPath);
                }
            }
            catch
            {
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win32Helper.EnableAcrylicGlass(Handle);
            Win32Helper.RegisterHotKey(Handle, Win32Helper.HOTKEY_VOICE_ID,
                Win32Helper.MOD_CONTROL | Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT, (uint)Keys.V);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Win32Helper.UnregisterHotKey(Handle, Win32Helper.HOTKEY_VOICE_ID);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32Helper.WM_HOTKEY && m.WParam.ToInt32() == Win32Helper.HOTKEY_VOICE_ID)
            {
                ToggleVoiceTyping(true);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundHelper.CreateRoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 24))
            using (Pen borderPen = new Pen(Color.FromArgb(85, 255, 255, 255), 1.5f))
            {
                e.Graphics.DrawPath(borderPen, path);
            }
            using (SolidBrush gripBrush = new SolidBrush(Color.FromArgb(90, 255, 255, 255)))
            {
                e.Graphics.FillEllipse(gripBrush, Width - 14, Height - 14, 3, 3);
                e.Graphics.FillEllipse(gripBrush, Width - 19, Height - 14, 3, 3);
                e.Graphics.FillEllipse(gripBrush, Width - 14, Height - 19, 3, 3);
            }
        }

        private void OnDragMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
            }
        }

        private async void ToggleVoiceTyping(bool fromHotkey)
        {
            if (!_voiceEngine.IsListening)
            {
                if (fromHotkey)
                {
                    IntPtr fg = Win32Helper.GetForegroundWindow();
                    if (fg != IntPtr.Zero && fg != Handle)
                    {
                        _lastTargetWindow = fg;
                    }
                }

                try
                {
                    _baseTextBeforeVoice = _editorBox.Text.Trim();
                    _voiceEngine.Start(_config);
                    if (fromHotkey && _lastTargetWindow != IntPtr.Zero && _lastTargetWindow != Handle)
                    {
                        Win32Helper.SetForegroundWindow(_lastTargetWindow);
                    }
                    else
                    {
                        Activate();
                    }
                    _voiceBtn.Text = "Stop Voice";
                    _voiceBtn.FillColor = Color.FromArgb(224, 62, 92);
                    _voiceBtn.GradientEndColor = Color.FromArgb(176, 38, 66);
                    _voiceBtn.BorderColor = Color.FromArgb(140, 255, 160, 180);
                }
                catch (Exception ex)
                {
                    SetStatus("Voice error: " + ex.Message);
                }
            }
            else
            {
                _voiceBtn.Enabled = false;
                _voiceBtn.Text = "Finishing...";
                try
                {
                    await _voiceEngine.StopAsync(_config);
                }
                finally
                {
                    _voiceBtn.Enabled = true;
                    ResetVoiceButton();
                }
            }
        }

        private void ResetVoiceButton()
        {
            _voiceBtn.Text = "Start Voice (Ctrl+Alt+V)";
            _voiceBtn.FillColor = Color.FromArgb(72, 92, 224);
            _voiceBtn.GradientEndColor = Color.FromArgb(50, 64, 178);
            _voiceBtn.BorderColor = Color.FromArgb(115, 170, 195, 255);
        }

        private void OnVoiceFinalPhraseReady(object sender, string phrase)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(delegate { OnVoiceFinalPhraseReady(sender, phrase); }));
                return;
            }
            if (_config.AutoInsertIntoApp && _lastTargetWindow != IntPtr.Zero && _lastTargetWindow != Handle)
            {
                Win32Helper.PasteTextIntoWindow(_lastTargetWindow, phrase + " ");
                SetStatus("Typed: " + phrase);
            }
        }

        private void OnVoiceListeningEnded(object sender, EventArgs e)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(delegate { OnVoiceListeningEnded(sender, e); }));
                return;
            }
            ResetVoiceButton();
        }

        private void InsertOrReplaceInTargetApp()
        {
            string text = _editorBox.Text;
            if (string.IsNullOrWhiteSpace(text)) return;

            if (_lastTargetWindow != IntPtr.Zero && _lastTargetWindow != Handle)
            {
                Win32Helper.PasteTextIntoWindow(_lastTargetWindow, text);
                SetStatus("Inserted into active app.");
            }
            else
            {
                Clipboard.SetText(text);
                SetStatus("Copied to clipboard (no external app tracked).");
            }
        }

        private void OnVoiceTranscriptUpdated(object sender, VoiceTranscriptEventArgs e)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(delegate { OnVoiceTranscriptUpdated(sender, e); }));
                return;
            }
            _editorBox.Text = string.IsNullOrEmpty(_baseTextBeforeVoice)
                ? e.Text
                : (_baseTextBeforeVoice + " " + e.Text).Trim();
        }

        private void OnVoiceStatusChanged(object sender, string status)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(delegate { OnVoiceStatusChanged(sender, status); }));
                return;
            }
            SetStatus(status);
        }

        private void SetStatus(string msg)
        {
            _statusLabel.Text = msg;
        }

        private void OpenSettings()
        {
            using (SettingsForm dlg = new SettingsForm(_config))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SetStatus("Options saved.");
                }
            }
        }

        private void ShowAndFocus()
        {
            if (!Visible) Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void HideToTray()
        {
            Hide();
            _trayIcon.ShowBalloonTip(1500, "Voice Typer", "Running in tray. Press Ctrl+Alt+V to dictate.", ToolTipIcon.Info);
        }

        private void ExitApp()
        {
            _voiceEngine.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            Application.Exit();
        }
    }
}
