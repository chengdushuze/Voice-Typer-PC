using System;
using System.Globalization;
using System.Speech.Recognition;
using System.Text;
using System.Threading.Tasks;

namespace PixelBoardDesktop
{
    public class VoiceTranscriptEventArgs : EventArgs
    {
        public string Text { get; set; }
        public bool IsFinal { get; set; }
    }

    /// <summary>
    /// Coordinates PixelBoard Voice Typing:
    /// - Default "Multilingual": Google Chrome Web Speech bridge (accurate across 46 languages + Hinglish, no API key)
    /// - "Offline": In-app Windows SpeechRecognitionEngine
    /// - Optional Gemini Audio if an optional Gemini key is configured
    /// </summary>
    public class VoiceEngine : IDisposable
    {
        private SpeechRecognitionEngine _speechEngine;
        private VoiceBridgeServer _bridge;
        private AudioRecorder _audioRecorder;
        private StringBuilder _offlineBuffer = new StringBuilder();
        private StringBuilder _bridgeBuffer = new StringBuilder();
        private bool _isListening;
        private bool _usingBridge;
        private bool _usingGeminiAudio;

        public event EventHandler<VoiceTranscriptEventArgs> TranscriptUpdated;
        public event EventHandler<string> FinalPhraseReady;
        public event EventHandler<string> StatusChanged;
        public event EventHandler ListeningEnded;

        public bool IsListening
        {
            get { return _isListening; }
        }

        public void Start(AppConfig config)
        {
            if (_isListening) return;

            bool hasGeminiKey = config != null && !string.IsNullOrWhiteSpace(config.OptionalGeminiKey);
            if (hasGeminiKey && config != null && string.Equals(config.VoiceMode, "GeminiAudio", StringComparison.OrdinalIgnoreCase))
            {
                StartGeminiAudio(config);
                return;
            }

            bool useMultilingual = (config == null || !string.Equals(config.VoiceMode, "Offline", StringComparison.OrdinalIgnoreCase))
                && !string.IsNullOrEmpty(VoiceBridgeServer.FindBrowserPath());

            if (useMultilingual)
            {
                StartMultilingualBridge(config);
            }
            else
            {
                StartInAppSpeech(config);
            }
        }

        private void StartMultilingualBridge(AppConfig config)
        {
            _usingBridge = true;
            _usingGeminiAudio = false;
            _bridgeBuffer.Clear();

            if (_bridge == null)
            {
                _bridge = new VoiceBridgeServer();
                _bridge.InterimReceived += delegate(object s, string text)
                {
                    string combined = (_bridgeBuffer.ToString() + " " + text).Trim();
                    RaiseTranscript(combined, false);
                };
                _bridge.PhraseReceived += delegate(object s, string text)
                {
                    string cleaned = (config == null || config.RamblerCleanupEnabled)
                        ? RamblerCleaner.Clean(text)
                        : text.Trim();
                    if (!string.IsNullOrWhiteSpace(cleaned))
                    {
                        if (_bridgeBuffer.Length > 0) _bridgeBuffer.Append(" ");
                        _bridgeBuffer.Append(cleaned);
                    }
                    RaiseTranscript(_bridgeBuffer.ToString(), true);
                    EventHandler<string> fp = FinalPhraseReady;
                    if (fp != null && !string.IsNullOrWhiteSpace(cleaned)) fp(this, cleaned);
                };
                _bridge.SessionStopped += delegate
                {
                    _isListening = false;
                    RaiseStatus("Ready");
                    RaiseEnded();
                };
            }

            string rawLang = (config != null && !string.IsNullOrWhiteSpace(config.VoiceLanguage)) ? config.VoiceLanguage : "en-US";
            string speechLang = string.Equals(rawLang, "hi-Latn", StringComparison.OrdinalIgnoreCase) ? "en-IN" : rawLang;

            _bridge.LaunchVoiceWindow(speechLang);
            _isListening = true;
            RaiseStatus("Rambler Listening (" + rawLang + ") — Speak naturally!");
        }

        private void StartGeminiAudio(AppConfig config)
        {
            _usingBridge = false;
            _usingGeminiAudio = true;
            _audioRecorder = new AudioRecorder();
            _audioRecorder.Start();
            _isListening = true;
            string lang = (config != null && !string.IsNullOrWhiteSpace(config.VoiceLanguage)) ? config.VoiceLanguage : "en-US";
            RaiseStatus("Rambler Listening (" + lang + ", AI Audio)... Speak naturally, click Stop Voice when done.");
        }

        private void StartInAppSpeech(AppConfig config)
        {
            _usingBridge = false;
            _usingGeminiAudio = false;
            _offlineBuffer.Clear();

            string targetLang = (config != null && !string.IsNullOrWhiteSpace(config.VoiceLanguage))
                ? config.VoiceLanguage
                : CultureInfo.CurrentUICulture.Name;

            RecognizerInfo selected = null;
            var installed = SpeechRecognitionEngine.InstalledRecognizers();
            foreach (RecognizerInfo ri in installed)
            {
                if (string.Equals(ri.Culture.Name, targetLang, StringComparison.OrdinalIgnoreCase))
                {
                    selected = ri;
                    break;
                }
            }

            _speechEngine = (selected != null)
                ? new SpeechRecognitionEngine(selected)
                : new SpeechRecognitionEngine();

            try
            {
                _speechEngine.UpdateRecognizerSetting("CFGConfidenceRejectionThreshold", 70);
                _speechEngine.UpdateRecognizerSetting("AdaptationOn", 0);
            }
            catch
            {
            }

            _speechEngine.BabbleTimeout = TimeSpan.FromSeconds(1.0);
            _speechEngine.InitialSilenceTimeout = TimeSpan.FromSeconds(15);
            _speechEngine.EndSilenceTimeout = TimeSpan.FromSeconds(0.5);
            _speechEngine.EndSilenceTimeoutAmbiguous = TimeSpan.FromSeconds(0.7);

            _speechEngine.LoadGrammar(new DictationGrammar());
            _speechEngine.SetInputToDefaultAudioDevice();
            _speechEngine.SpeechRecognized += OnSpeechRecognized;
            _speechEngine.RecognizeAsync(RecognizeMode.Multiple);

            _isListening = true;
            string activeCulture = _speechEngine.RecognizerInfo != null ? _speechEngine.RecognizerInfo.Culture.Name : "default";
            RaiseStatus("Rambler Listening (" + activeCulture + ", Offline) — Speak clearly into mic.");
        }

        private void OnSpeechRecognized(object sender, SpeechRecognizedEventArgs e)
        {
            if (e.Result == null || string.IsNullOrWhiteSpace(e.Result.Text)) return;
            if (e.Result.Confidence < 0.72f) return;

            string rawPhrase = e.Result.Text.Trim();
            if (rawPhrase.Length < 2) return;
            if (rawPhrase.IndexOf(' ') < 0 && rawPhrase.Length <= 3 && e.Result.Confidence < 0.85f) return;

            string cleanedPhrase = RamblerCleaner.Clean(rawPhrase);
            if (string.IsNullOrWhiteSpace(cleanedPhrase)) return;

            if (_offlineBuffer.Length > 0) _offlineBuffer.Append(" ");
            _offlineBuffer.Append(cleanedPhrase);

            RaiseTranscript(_offlineBuffer.ToString(), true);

            EventHandler<string> fp = FinalPhraseReady;
            if (fp != null) fp(this, cleanedPhrase);
        }

        public async Task<string> StopAsync(AppConfig config)
        {
            if (!_isListening) return string.Empty;
            _isListening = false;

            if (_usingBridge)
            {
                if (_bridge != null) _bridge.CloseVoiceWindow();
                RaiseStatus("Ready");
                RaiseEnded();
                return string.Empty;
            }
            else if (_usingGeminiAudio)
            {
                RaiseStatus("Transcribing with Rambler AI...");
                try
                {
                    byte[] wavBytes = _audioRecorder != null ? _audioRecorder.StopAndGetWavBytes() : new byte[0];
                    if (_audioRecorder != null) { _audioRecorder.Dispose(); _audioRecorder = null; }

                    string text = await AiClient.TranscribeRamblerAudioAsync(config, wavBytes);
                    if (config == null || config.RamblerCleanupEnabled)
                    {
                        text = RamblerCleaner.Clean(text);
                    }
                    RaiseTranscript(text, true);
                    EventHandler<string> fp = FinalPhraseReady;
                    if (fp != null && !string.IsNullOrWhiteSpace(text)) fp(this, text);
                    RaiseStatus("Ready");
                    RaiseEnded();
                    return text;
                }
                catch (Exception ex)
                {
                    RaiseStatus("Voice error: " + ex.Message);
                    RaiseEnded();
                    return string.Empty;
                }
            }
            else
            {
                try
                {
                    if (_speechEngine != null)
                    {
                        _speechEngine.RecognizeAsyncStop();
                        _speechEngine.SpeechRecognized -= OnSpeechRecognized;
                        _speechEngine.Dispose();
                        _speechEngine = null;
                    }
                }
                catch
                {
                }

                string raw = _offlineBuffer.ToString().Trim();
                string final = (config == null || config.RamblerCleanupEnabled)
                    ? RamblerCleaner.Clean(raw)
                    : raw;

                RaiseStatus("Ready");
                RaiseEnded();
                return final;
            }
        }

        private void RaiseTranscript(string text, bool isFinal)
        {
            EventHandler<VoiceTranscriptEventArgs> handler = TranscriptUpdated;
            if (handler != null)
            {
                handler(this, new VoiceTranscriptEventArgs { Text = text, IsFinal = isFinal });
            }
        }

        private void RaiseStatus(string status)
        {
            EventHandler<string> handler = StatusChanged;
            if (handler != null)
            {
                handler(this, status);
            }
        }

        private void RaiseEnded()
        {
            EventHandler h = ListeningEnded;
            if (h != null) h(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            _isListening = false;
            if (_speechEngine != null)
            {
                try { _speechEngine.RecognizeAsyncCancel(); } catch { }
                try { _speechEngine.Dispose(); } catch { }
                _speechEngine = null;
            }
            if (_bridge != null)
            {
                _bridge.Dispose();
                _bridge = null;
            }
            if (_audioRecorder != null)
            {
                try { _audioRecorder.Dispose(); } catch { }
                _audioRecorder = null;
            }
        }
    }
}
