using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PixelBoardDesktop
{
    /// <summary>
    /// Lightweight native Windows WAV microphone recorder using winmm.dll mciSendString.
    /// </summary>
    public class AudioRecorder : IDisposable
    {
        [DllImport("winmm.dll", EntryPoint = "mciSendStringW", CharSet = CharSet.Unicode)]
        private static extern int mciSendString(string command, StringBuilder buffer, int bufferSize, IntPtr hwndCallback);

        private string _tempFile;
        private bool _isRecording;

        public bool IsRecording
        {
            get { return _isRecording; }
        }

        public void Start()
        {
            if (_isRecording) return;

            _tempFile = Path.Combine(Path.GetTempPath(), "pixelboard_voice_" + Guid.NewGuid().ToString("N") + ".wav");
            mciSendString("close recsound", null, 0, IntPtr.Zero);

            int openRes = mciSendString("open new Type waveaudio Alias recsound", null, 0, IntPtr.Zero);
            if (openRes != 0)
            {
                throw new InvalidOperationException("Could not access microphone (MCI open error " + openRes + ").");
            }

            mciSendString("set recsound time format ms bitspersample 16 channels 1 samplespersec 16000 bytespersec 32000 alignment 2", null, 0, IntPtr.Zero);
            int recRes = mciSendString("record recsound", null, 0, IntPtr.Zero);
            if (recRes != 0)
            {
                mciSendString("close recsound", null, 0, IntPtr.Zero);
                throw new InvalidOperationException("Could not start microphone recording (error " + recRes + ").");
            }

            _isRecording = true;
        }

        public byte[] StopAndGetWavBytes()
        {
            if (!_isRecording) return new byte[0];

            _isRecording = false;
            try
            {
                mciSendString("stop recsound", null, 0, IntPtr.Zero);
                mciSendString("save recsound \"" + _tempFile + "\"", null, 0, IntPtr.Zero);
                mciSendString("close recsound", null, 0, IntPtr.Zero);

                if (File.Exists(_tempFile))
                {
                    return File.ReadAllBytes(_tempFile);
                }
            }
            finally
            {
                CleanupTempFile();
            }

            return new byte[0];
        }

        private void CleanupTempFile()
        {
            try
            {
                if (!string.IsNullOrEmpty(_tempFile) && File.Exists(_tempFile))
                {
                    File.Delete(_tempFile);
                }
            }
            catch
            {
            }
            _tempFile = null;
        }

        public void Dispose()
        {
            if (_isRecording)
            {
                try { StopAndGetWavBytes(); } catch { }
            }
            CleanupTempFile();
        }
    }
}
