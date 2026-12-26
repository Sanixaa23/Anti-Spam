using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Sanixaa.Anti_Spam.Discord;
using Xunit;

namespace Sanixaa.Anti_Spam.Tests
{
    public class DiscordTests
    {
        private static JObject Json(string mention, string name = "Bob", string message = "hi")
        {
            var report = new DiscordReport { Title = "T", PlayerName = name, PlayerId = 76561198000000000 }.With("Message", message);
            return JObject.Parse(report.ToJson("Anti-Spam", mention, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)));
        }

        [Fact]
        public void Only_the_configured_role_can_be_pinged()
        {
            JObject json = Json("<@&123>", "@everyone", "<@&999>");
            Assert.Equal("<@&123>", (string)json["content"]);
            Assert.Empty(json["allowed_mentions"]["parse"]);
            Assert.Equal(new[] { "123" }, json["allowed_mentions"]["roles"].ToObject<string[]>());
        }

        [Fact]
        public void Without_a_mention_nothing_is_pinged()
        {
            JObject json = Json("");
            Assert.Null(json["content"]);
            Assert.Empty(json["allowed_mentions"]["parse"]);
            Assert.Empty(json["allowed_mentions"]["roles"]);
            Assert.Empty(json["allowed_mentions"]["users"]);
        }

        [Fact]
        public void Player_text_is_shown_literally_and_kept_within_discord_limits()
        {
            JToken fields = Json("", "**x**", "[click](http://evil)")["embeds"][0]["fields"];
            Assert.Equal(@"\*\*x\*\*", (string)fields[0]["value"]);
            Assert.Equal(@"\[click\]\(http\://evil\)", (string)fields[2]["value"]);

            Assert.True(((string)Json("", "x", new string('*', 512))["embeds"][0]["fields"][2]["value"]).Length <= 1024);
            Assert.Equal("-", (string)Json("", "")["embeds"][0]["fields"][0]["value"]);
        }

        [Theory]
        [InlineData("https://discord.com/api/webhooks/1/a", true)]
        [InlineData("", false)]
        [InlineData(null, false)]
        [InlineData("discord.com/api", false)]
        [InlineData("file:///etc/passwd", false)]
        public void Url_validation(string url, bool valid) => Assert.Equal(valid, DiscordWebhook.TryParseUrl(url, out _));

        [Fact]
        public void Sends_in_order_and_retries_when_rate_limited()
        {
            using var server = new FakeDiscord(429, 204, 204);
            var errors = new ConcurrentQueue<string>();
            using (var webhook = new DiscordWebhook(server.Url, errors.Enqueue))
            {
                webhook.Send("\"first ş\"");
                webhook.Send("\"second\"");
                server.WaitFor(3);
            }
            Assert.Equal(new[] { "\"first ş\"", "\"first ş\"", "\"second\"" }, server.Bodies);
            Assert.Empty(errors);
        }

        [Fact]
        public void Reports_errors_without_leaking_the_url_and_keeps_going()
        {
            using var server = new FakeDiscord(404, 204);
            var errors = new BlockingCollection<string>();
            using var webhook = new DiscordWebhook(server.Url, errors.Add);
            webhook.Send("1");
            webhook.Send("2");
            server.WaitFor(2);
            Assert.True(errors.TryTake(out string error, 5000));
            Assert.Contains("404", error);
            Assert.DoesNotContain("secret", error);
        }

        [Fact]
        public void Sending_and_stopping_never_block_and_the_queue_is_bounded()
        {
            // Accepts connections but never answers.
            var silent = new TcpListener(IPAddress.Loopback, 0);
            silent.Start();
            var webhook = new DiscordWebhook(new Uri("http://127.0.0.1:" + ((IPEndPoint)silent.LocalEndpoint).Port), _ => { });

            var time = Stopwatch.StartNew();
            int accepted = 0;
            for (int i = 0; i < 1000; i++) if (webhook.Send("x")) accepted++;
            webhook.Dispose();

            Assert.True(time.ElapsedMilliseconds < 1000);
            Assert.InRange(accepted, 50, 52);
            Assert.False(webhook.Send("x"));
            silent.Stop();
        }
    }

    public sealed class FakeDiscord : IDisposable
    {
        private readonly HttpListener _listener = new HttpListener();
        private readonly SemaphoreSlim _received = new SemaphoreSlim(0);
        private readonly Queue<int> _answers;

        public ConcurrentQueue<string> Bodies { get; } = new ConcurrentQueue<string>();
        public Uri Url { get; }

        public FakeDiscord(params int[] answers)
        {
            _answers = new Queue<int>(answers);
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            Url = new Uri($"http://127.0.0.1:{port}/api/webhooks/1/secret");
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            _listener.Start();
            Task.Run(Serve);
        }

        public void WaitFor(int requests)
        {
            for (int i = 0; i < requests; i++) Assert.True(_received.Wait(10000), "request " + (i + 1) + " never came");
        }

        private void Serve()
        {
            try
            {
                while (true)
                {
                    HttpListenerContext context = _listener.GetContext();
                    using (var reader = new StreamReader(context.Request.InputStream)) Bodies.Enqueue(reader.ReadToEnd());

                    int status = _answers.Count > 0 ? _answers.Dequeue() : 204;
                    context.Response.StatusCode = status;
                    if (status == 429) context.Response.Headers["Retry-After"] = "0.5";
                    context.Response.Close();
                    _received.Release();
                }
            }
            catch (Exception) when (!_listener.IsListening)
            {
            }
        }

        public void Dispose() => _listener.Close();
    }
}
