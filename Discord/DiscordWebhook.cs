using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace Sanixaa.Anti_Spam.Discord
{
    /// <summary>
    /// Sends webhook messages one at a time from a background thread, so the server never waits for
    /// Discord. Uses HttpWebRequest because it needs no extra DLL in Rocket's Libraries folder.
    /// </summary>
    public sealed class DiscordWebhook : IDisposable
    {
        private const int MaxQueued = 50;
        private const int MaxAttempts = 3;
        private const int TimeoutMs = 10000;
        private const double MaxRetrySeconds = 30;

        private readonly Uri _url;
        private readonly Action<string> _onError;
        private readonly Queue<string> _queue = new Queue<string>();
        private readonly ManualResetEvent _stop = new ManualResetEvent(false);
        private readonly Thread _thread;
        private bool _stopping;

        /// <param name="onError">Called from the background thread.</param>
        public DiscordWebhook(Uri url, Action<string> onError)
        {
            _url = url;
            _onError = onError;
            _thread = new Thread(Run) { IsBackground = true, Name = "Anti-Spam Discord" };
            _thread.Start();
        }

        public static bool TryParseUrl(string text, out Uri url)
        {
            return Uri.TryCreate(text?.Trim(), UriKind.Absolute, out url)
                   && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);
        }

        /// <summary>Queues a message. False if too many are waiting already, in which case it is dropped.</summary>
        public bool Send(string json)
        {
            lock (_queue)
            {
                if (_stopping || _queue.Count >= MaxQueued) return false;

                _queue.Enqueue(json);
                Monitor.Pulse(_queue);
                return true;
            }
        }

        /// <summary>Returns at once. Queued messages get one last try in the background.</summary>
        public void Dispose()
        {
            lock (_queue)
            {
                _stopping = true;
                Monitor.Pulse(_queue);
            }
            _stop.Set();
        }

        private void Run()
        {
            while (true)
            {
                string json;
                lock (_queue)
                {
                    while (_queue.Count == 0 && !_stopping) Monitor.Wait(_queue);
                    if (_queue.Count == 0) return;
                    json = _queue.Dequeue();
                }

                try
                {
                    Deliver(json);
                }
                catch (Exception ex)
                {
                    _onError(ex.Message);
                }
            }
        }

        private void Deliver(string json)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Post(json);
                    return;
                }
                catch (WebException ex) when (ex.Response is HttpWebResponse response)
                {
                    using (response)
                    {
                        // 429: too many messages. Discord says how long to wait.
                        if ((int)response.StatusCode == 429 && attempt < MaxAttempts && !_stop.WaitOne(RetryDelay(response)))
                            continue;

                        throw new Exception("Discord answered " + (int)response.StatusCode + " " + response.StatusDescription);
                    }
                }
            }
        }

        private void Post(string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);

            var request = (HttpWebRequest)WebRequest.Create(_url);
            request.Method = "POST";
            request.ContentType = "application/json";
            request.UserAgent = "Anti-Spam (RocketMod plugin)";
            request.Timeout = TimeoutMs;
            request.ReadWriteTimeout = TimeoutMs;
            request.ContentLength = body.Length;
            request.ServicePoint.Expect100Continue = false;

            using (Stream stream = request.GetRequestStream()) stream.Write(body, 0, body.Length);
            using (request.GetResponse()) { }
        }

        private static TimeSpan RetryDelay(HttpWebResponse response)
        {
            if (!double.TryParse(response.Headers["Retry-After"], NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds))
                seconds = 2;

            return TimeSpan.FromSeconds(Math.Min(Math.Max(seconds, 0.5), MaxRetrySeconds));
        }
    }
}
