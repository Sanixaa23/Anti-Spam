// Minimal stand-ins for the Unturned and Rocket types the plugin uses. Rocket.API itself is real.
// Behaviour that matters is copied from the originals: configurations go through XML, commands
// reach the chat event, and the console is a player too.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using Rocket.API;
using Rocket.API.Collections;
using Rocket.Unturned.Player;
using SDG.Unturned;
using UnityEngine;

namespace UnityEngine
{
    public struct Color { }
}

namespace SDG.Unturned
{
    public enum EChatMode { GLOBAL }
}

namespace Rocket.API
{
    public static class FakePermissions
    {
        public static bool HasPermission(this IRocketPlayer player, string permission)
            => player.IsAdmin || player is UnturnedPlayer p && p.Permissions.Contains(permission);
    }
}

namespace Rocket.Core.Logging
{
    public static class Logger
    {
        public static readonly List<string> Lines = new List<string>();
        public static void Log(string text) => Lines.Add(text);
        public static void LogWarning(string text) => Lines.Add("WARN " + text);
    }
}

namespace Rocket.Core.Utils
{
    public static class TaskDispatcher
    {
        public static void QueueOnMainThread(Action action) => action();
    }
}

namespace Rocket.Core.Plugins
{
    public class FakeAsset<T> where T : class, IRocketPluginConfiguration, new()
    {
        public string Xml;
        public T Instance { get; private set; }

        public void Load()
        {
            var serializer = new XmlSerializer(typeof(T));
            if (Xml != null)
            {
                using (var reader = new StringReader(Xml)) Instance = (T)serializer.Deserialize(reader);
            }
            else
            {
                Instance = new T();
                Instance.LoadDefaults();
            }

            using (var writer = new StringWriter())
            {
                serializer.Serialize(writer, Instance);
                Xml = writer.ToString();
            }
        }
    }

    public class RocketPlugin<T> where T : class, IRocketPluginConfiguration, new()
    {
        public FakeAsset<T> Configuration { get; } = new FakeAsset<T>();
        public virtual TranslationList DefaultTranslations => new TranslationList();
        public string Translate(string key, params object[] args) => DefaultTranslations.Translate(key, args);

        public void Start(string xml = null) { Configuration.Xml = xml; Configuration.Load(); Load(); }
        public void Stop() => Unload();

        protected virtual void Load() { }
        protected virtual void Unload() { }
    }
}

namespace Rocket.Unturned.Player
{
    public struct CSteamID
    {
        public ulong m_SteamID;
        public override string ToString() => m_SteamID.ToString();
    }

    public class UnturnedPlayer : IRocketPlayer
    {
        public static readonly List<UnturnedPlayer> Online = new List<UnturnedPlayer>();

        public CSteamID CSteamID;
        public string CharacterName;
        public readonly HashSet<string> Permissions = new HashSet<string>();
        public readonly List<string> Inbox = new List<string>();

        public string Id => CSteamID.ToString();
        public string DisplayName => CharacterName;
        public bool IsAdmin { get; set; }
        public int CompareTo(object obj) => 0;

        public static UnturnedPlayer FromName(string name) => Online.FirstOrDefault(p => p.CharacterName == name || p.Id == name);
    }
}

namespace Rocket.Unturned.Events
{
    public static class UnturnedPlayerEvents
    {
        public delegate void PlayerChatted(UnturnedPlayer player, ref Color color, string message, EChatMode chatMode, ref bool cancel);
        public static event PlayerChatted OnPlayerChatted;

        /// <summary>True if the message was blocked.</summary>
        public static bool Fire(UnturnedPlayer player, string message, bool cancel = false)
        {
            var color = new Color();
            OnPlayerChatted?.Invoke(player, ref color, message, EChatMode.GLOBAL, ref cancel);
            return cancel;
        }
    }
}

namespace Rocket.Unturned.Chat
{
    public static class UnturnedChat
    {
        public static readonly List<string> Console = new List<string>();
        public static void Say(IRocketPlayer player, string message)
            => (player is UnturnedPlayer p ? p.Inbox : Console).Add(message);
    }
}
