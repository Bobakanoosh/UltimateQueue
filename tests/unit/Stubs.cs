// Minimal stand-ins for the parts of Rust, Unity and Oxide the plugin uses, so it can be
// compiled and tested without a server. Behavior is modeled on Oxide's own source; if the
// plugin starts using a new API, add it here.

using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;

namespace UnityEngine
{
    public static class Time
    {
        public static float realtimeSinceStartup;
    }
}

namespace Network
{
    public class Connection
    {
        public ulong userid;
        public uint authLevel;
    }
}

public class ConnectionQueue
{
    public int Queued;
}

public class ServerMgr
{
    public static readonly ServerMgr Instance = new ServerMgr();
    public ConnectionQueue connectionQueue = new ConnectionQueue();
}

public class BasePlayer
{
    public static readonly List<BasePlayer> activePlayerList = new List<BasePlayer>();

    public readonly List<string> Chat = new List<string>();
    public ulong userID;
    public string displayName;
    public string UserIDString => userID.ToString();
}

namespace Oxide.Plugins
{
    public class InfoAttribute : Attribute
    {
        public InfoAttribute(string title, string author, string version) { }
    }

    public class DescriptionAttribute : Attribute
    {
        public DescriptionAttribute(string description) { }
    }

    /// <summary>Like Oxide's, names are case-insensitive and unregistered permissions can't be granted.</summary>
    public class FakePermission
    {
        private readonly Dictionary<string, HashSet<string>> users = new Dictionary<string, HashSet<string>>();

        public readonly HashSet<string> Registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public void RegisterPermission(string perm, RustPlugin owner)
        {
            if (!Registered.Add(perm))
            {
                throw new InvalidOperationException($"Duplicate permission registered '{perm}'");
            }
        }

        public bool PermissionExists(string perm, RustPlugin owner = null) => Registered.Contains(perm);

        public bool UserHasPermission(string userId, string perm) => users.TryGetValue(userId, out var perms) && perms.Contains(perm);

        public void GrantUserPermission(string userId, string perm, RustPlugin owner)
        {
            if (PermissionExists(perm))
            {
                ForceGrant(userId, perm);
            }
        }

        /// <summary>Grants a permission registered by another plugin.</summary>
        public void ForceGrant(string userId, string perm)
        {
            if (!users.TryGetValue(userId, out var perms))
            {
                users[userId] = perms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            perms.Add(perm);
        }
    }

    /// <summary>Like Oxide's, falls back from the player's language to English.</summary>
    public class FakeLang
    {
        public readonly Dictionary<string, string> UserLanguages = new Dictionary<string, string>();
        public readonly Dictionary<string, Dictionary<string, string>> Messages = new Dictionary<string, Dictionary<string, string>>();

        public void RegisterMessages(Dictionary<string, string> messages, RustPlugin plugin) => Messages["en"] = messages;

        public string GetMessage(string key, RustPlugin plugin, string userId = null)
        {
            if (userId != null
                && UserLanguages.TryGetValue(userId, out var language)
                && Messages.TryGetValue(language, out var messages)
                && messages.TryGetValue(key, out var message))
            {
                return message;
            }

            return Messages["en"][key];
        }
    }

    public class FakeTimer
    {
        public readonly List<Action> Callbacks = new List<Action>();

        public void Every(float seconds, Action callback) => Callbacks.Add(callback);
    }

    public class FakeConfigFile
    {
        public string Json;

        public T ReadObject<T>() => JsonConvert.DeserializeObject<T>(Json);

        public void WriteObject(object value) => Json = JsonConvert.SerializeObject(value, Formatting.Indented);
    }

    public class RustPlugin
    {
        private readonly HashSet<string> unsubscribed = new HashSet<string>();

        public readonly FakePermission permission = new FakePermission();
        public readonly FakeLang lang = new FakeLang();
        public readonly FakeTimer timer = new FakeTimer();
        public readonly FakeConfigFile Config = new FakeConfigFile();
        public readonly List<string> Errors = new List<string>();

        public string Name => GetType().Name;

        /// <summary>Loads the plugin in the same order as Oxide. A null config means no file exists.</summary>
        public void Load(string configJson)
        {
            Config.Json = configJson;
            LoadConfig();
            LoadDefaultMessages();
            CallHook("Init");
        }

        public object CallHook(string name, params object[] args)
        {
            if (unsubscribed.Contains(name))
            {
                return null;
            }

            MethodInfo hook = GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

            if (hook == null)
            {
                throw new MissingMethodException(Name, name);
            }

            return hook.Invoke(this, args);
        }

        protected virtual void LoadConfig()
        {
            if (Config.Json == null)
            {
                LoadDefaultConfig();
                SaveConfig();
            }
        }

        protected virtual void LoadDefaultConfig() { }

        protected virtual void SaveConfig() { }

        protected virtual void LoadDefaultMessages() { }

        protected void Unsubscribe(string hook) => unsubscribed.Add(hook);

        protected void PrintError(string message) => Errors.Add(message);

        protected void PrintToChat(BasePlayer player, string format, params object[] args) =>
            player.Chat.Add(args.Length > 0 ? string.Format(format, args) : format);
    }
}
