using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace PixelBoardDesktop
{
    /// <summary>
    /// Localhost HTTP bridge for Google Chrome Web Speech (supports 46+ languages with NO API key).
    /// Automatically hides the Chrome app window via Win32 SW_HIDE so everything runs behind the scenes.
    /// </summary>
    public class VoiceBridgeServer : IDisposable
    {
        private const string WindowTitle = "Voice Typer Rambler";
        private const int SW_HIDE = 0;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        private HttpListener _listener;
        private Thread _listenThread;
        private int _port = 47832;
        private bool _running;
        private volatile bool _stopRequested;
        private Process _browserProcess;

        public event EventHandler<string> PhraseReceived;
        public event EventHandler<string> InterimReceived;
        public event EventHandler SessionStopped;

        public void StartServer()
        {
            if (_running) return;

            for (int p = 47832; p <= 47840; p++)
            {
                try
                {
                    HttpListener l = new HttpListener();
                    l.Prefixes.Add("http://localhost:" + p + "/");
                    l.Start();
                    _listener = l;
                    _port = p;
                    _running = true;
                    break;
                }
                catch
                {
                }
            }

            if (!_running)
            {
                throw new InvalidOperationException("Could not start local voice bridge port.");
            }

            _listenThread = new Thread(ListenLoop);
            _listenThread.IsBackground = true;
            _listenThread.Start();
        }

        public static string FindBrowserPath()
        {
            string[] candidates = new string[]
            {
                @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe"),
                @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Microsoft\Edge\Application\msedge.exe"
            };
            foreach (string path in candidates)
            {
                if (File.Exists(path)) return path;
            }
            return null;
        }

        public void LaunchVoiceWindow(string lang)
        {
            StartServer();
            string browser = FindBrowserPath();
            if (string.IsNullOrEmpty(browser))
            {
                throw new InvalidOperationException("Google Chrome or Microsoft Edge is required for multilingual voice typing.");
            }

            _stopRequested = false;
            string url = "http://localhost:" + _port + "/?lang=" + Uri.EscapeDataString(lang ?? "en-US");
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = browser,
                Arguments = "--app=\"" + url + "\" --window-position=-32000,-32000 --window-size=10,10 --no-first-run --no-default-browser-check",
                WindowStyle = ProcessWindowStyle.Minimized,
                UseShellExecute = false
            };
            _browserProcess = Process.Start(psi);

            // Hide the Chrome app window completely behind the scenes
            Thread hideThread = new Thread(HideVoiceWindowLoop);
            hideThread.IsBackground = true;
            hideThread.Start();
        }

        private void HideVoiceWindowLoop()
        {
            for (int i = 0; i < 100 && !_stopRequested; i++)
            {
                bool found = false;
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    StringBuilder sb = new StringBuilder(256);
                    GetWindowText(hWnd, sb, sb.Capacity);
                    string title = sb.ToString();
                    if (title.IndexOf(WindowTitle, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ShowWindow(hWnd, SW_HIDE);
                        found = true;
                    }
                    return true;
                }, IntPtr.Zero);

                if (found && i > 10) break;
                Thread.Sleep(50);
            }
        }

        public void CloseVoiceWindow()
        {
            _stopRequested = true;
            try
            {
                if (_browserProcess != null && !_browserProcess.HasExited)
                {
                    _browserProcess.CloseMainWindow();
                }
            }
            catch
            {
            }
            _browserProcess = null;
        }

        private void ListenLoop()
        {
            while (_running && _listener != null && _listener.IsListening)
            {
                try
                {
                    HttpListenerContext ctx = _listener.GetContext();
                    ThreadPool.QueueUserWorkItem(delegate { HandleRequest(ctx); });
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleRequest(HttpListenerContext ctx)
        {
            try
            {
                string path = ctx.Request.Url.AbsolutePath;
                if (path == "/" && ctx.Request.HttpMethod == "GET")
                {
                    string lang = ctx.Request.QueryString["lang"] ?? "en-US";
                    byte[] htmlBytes = Encoding.UTF8.GetBytes(BuildHtml(lang));
                    ctx.Response.ContentType = "text/html; charset=utf-8";
                    ctx.Response.ContentLength64 = htmlBytes.Length;
                    ctx.Response.OutputStream.Write(htmlBytes, 0, htmlBytes.Length);
                    ctx.Response.Close();
                    return;
                }

                if (path == "/state" && ctx.Request.HttpMethod == "GET")
                {
                    byte[] data = Encoding.UTF8.GetBytes(_stopRequested ? "{\"stop\":true}" : "{\"stop\":false}");
                    ctx.Response.ContentType = "application/json";
                    ctx.Response.ContentLength64 = data.Length;
                    ctx.Response.OutputStream.Write(data, 0, data.Length);
                    ctx.Response.Close();
                    return;
                }

                if (path == "/phrase" && ctx.Request.HttpMethod == "POST")
                {
                    string body = ReadBody(ctx.Request);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    var data = ser.Deserialize<System.Collections.Generic.Dictionary<string, object>>(body);
                    string text = (data != null && data.ContainsKey("text")) ? (data["text"] as string ?? "") : "";
                    bool isFinal = (data != null && data.ContainsKey("final")) && Convert.ToBoolean(data["final"]);

                    if (isFinal)
                    {
                        EventHandler<string> h = PhraseReceived;
                        if (h != null && !string.IsNullOrWhiteSpace(text)) h(this, text);
                    }
                    else
                    {
                        EventHandler<string> h = InterimReceived;
                        if (h != null) h(this, text);
                    }
                    RespondOk(ctx);
                    return;
                }

                if (path == "/stopped" && ctx.Request.HttpMethod == "POST")
                {
                    EventHandler h = SessionStopped;
                    if (h != null) h(this, EventArgs.Empty);
                    RespondOk(ctx);
                    return;
                }

                ctx.Response.StatusCode = 404;
                ctx.Response.Close();
            }
            catch
            {
                try { ctx.Response.Close(); } catch { }
            }
        }

        private static string ReadBody(HttpListenerRequest req)
        {
            using (StreamReader sr = new StreamReader(req.InputStream, Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static void RespondOk(HttpListenerContext ctx)
        {
            byte[] ok = Encoding.UTF8.GetBytes("{\"ok\":true}");
            ctx.Response.ContentType = "application/json";
            ctx.Response.ContentLength64 = ok.Length;
            ctx.Response.OutputStream.Write(ok, 0, ok.Length);
            ctx.Response.Close();
        }

        private static string BuildHtml(string lang)
        {
            string safeLang = (lang ?? "en-US").Replace("\"", "").Replace("<", "").Replace(">", "");
            return @"<!DOCTYPE html>
<html>
<head>
<meta charset='utf-8'>
<title>" + WindowTitle + @"</title>
</head>
<body style='background:#131318;color:#EEF0F8;font-family:sans-serif;'>
<script>
  const SpeechRec = window.SpeechRecognition || window.webkitSpeechRecognition;
  let rec = null;
  let manualStop = false;
  let queue = Promise.resolve();

  function post(path, obj) {
    queue = queue.then(() =>
      fetch(path, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(obj || {})
      }).catch(() => {})
    );
    return queue;
  }

  function stopNow() {
    manualStop = true;
    try { if (rec) rec.stop(); } catch(e){}
    post('/stopped', {});
    setTimeout(() => window.close(), 120);
  }

  setInterval(() => {
    if (manualStop) return;
    fetch('/state').then(r => r.json()).then(d => {
      if (d && d.stop) stopNow();
    }).catch(()=>{});
  }, 250);

  window.addEventListener('beforeunload', () => { post('/stopped', {}); });

  if (SpeechRec) {
    rec = new SpeechRec();
    rec.lang = '" + safeLang + @"';
    rec.continuous = true;
    rec.interimResults = true;
    rec.maxAlternatives = 1;

    rec.onresult = (ev) => {
      let finalBatch = '';
      let interim = '';
      for (let i = ev.resultIndex; i < ev.results.length; i++) {
        const t = ev.results[i][0].transcript;
        if (ev.results[i].isFinal) {
          finalBatch += (finalBatch ? ' ' : '') + t.trim();
        } else {
          interim += t;
        }
      }
      if (finalBatch) {
        post('/phrase', { text: finalBatch, final: true });
      }
      if (interim) {
        post('/phrase', { text: interim, final: false });
      }
    };

    rec.onend = () => {
      if (!manualStop) {
        setTimeout(() => {
          if (!manualStop) {
            try { rec.start(); } catch(e){}
          }
        }, 50);
      }
    };

    try { rec.start(); } catch(e) {}
  }
</script>
</body>
</html>";
        }

        public void Dispose()
        {
            _running = false;
            CloseVoiceWindow();
            if (_listener != null)
            {
                try { _listener.Stop(); } catch { }
                try { _listener.Close(); } catch { }
                _listener = null;
            }
        }
    }
}
