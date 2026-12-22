using Network;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Ultimate Queue", "Bobakanoosh", "1.1.1")]
    [Description("Lets players skip the server queue, keep their spot after disconnecting, or be turned away when the queue is full.")]
    public class UltimateQueue : RustPlugin
    {
        #region Fields

        private const string PermissionPrefix = "ultimatequeue.";
        private const string PermissionDefault = PermissionPrefix + "default";
        private const string PermissionVip = PermissionPrefix + "vip";

        // Granted after a player's first connection, so players WITHOUT it are treated as new.
        private const string PermissionFirstConnect = PermissionPrefix + "firstconnect";

        private const float CleanupIntervalSeconds = 60f;

        private PluginConfig _config;

        // Player ID -> server uptime (in seconds) at which their held queue spot expires.
        private readonly Dictionary<ulong, float> _heldSpots = new();
        private readonly List<ulong> _expiredSpots = new();

        #endregion

        #region Hooks

        private void Init()
        {
            permission.RegisterPermission(PermissionFirstConnect, this);
            RegisterPermissions(_config.PermsAffectedByQueueCapacity);
            RegisterPermissions(_config.PermsGrantingHoldQueue);
            RegisterPermissions(_config.PermsGrantingSkipQueue);

            if (!_config.EnableQueueCapacity)
            {
                Unsubscribe(nameof(CanClientLogin));
            }

            if (!_config.EnableFirstConnectSkip)
            {
                Unsubscribe(nameof(OnPlayerConnected));
            }

            if (_config.EnableHoldQueue)
            {
                timer.Every(CleanupIntervalSeconds, RemoveExpiredSpots);
            }
            else
            {
                Unsubscribe(nameof(OnPlayerDisconnected));
            }
        }

        private object CanBypassQueue(Connection connection)
        {
            if (connection.authLevel >= _config.IgnoreWithAuthLevel)
            {
                return true;
            }

            string userId = connection.userid.ToString();

            if (_config.EnableFirstConnectSkip && !permission.UserHasPermission(userId, PermissionFirstConnect))
            {
                return true;
            }

            if (_config.EnableHoldQueue && HasHeldSpot(connection.userid))
            {
                return true;
            }

            if (_config.EnableQueueSkip && UserHasAnyPermission(userId, _config.PermsGrantingSkipQueue))
            {
                return true;
            }

            return null;
        }

        // Only a rejection is ever returned. Returning true would stop Oxide from
        // honoring a rejection made by another plugin through CanUserLogin.
        private object CanClientLogin(Connection connection)
        {
            if (connection.authLevel >= _config.IgnoreWithAuthLevel)
            {
                return null;
            }

            if (ServerMgr.Instance.connectionQueue.Queued < _config.QueueCapacity)
            {
                return null;
            }

            string userId = connection.userid.ToString();

            if (!UserHasAnyPermission(userId, _config.PermsAffectedByQueueCapacity))
            {
                return null;
            }

            return GetMessage(MessageKeys.CapacityReached, userId);
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            if (permission.UserHasPermission(player.UserIDString, PermissionFirstConnect))
            {
                return;
            }

            permission.GrantUserPermission(player.UserIDString, PermissionFirstConnect, this);

            if (_config.EnableGlobalFirstJoinMessage)
            {
                AnnounceFirstJoin(player);
            }

            if (_config.EnablePersonalFirstJoinMessage)
            {
                PrintToChat(player, GetMessage(MessageKeys.FirstJoinMessage, player.UserIDString));
            }
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            if (UserHasAnyPermission(player.UserIDString, _config.PermsGrantingHoldQueue))
            {
                _heldSpots[player.userID] = Time.realtimeSinceStartup + _config.HoldTimeMinutes * 60f;
            }
        }

        #endregion

        #region Helpers

        private void RegisterPermissions(List<string> perms)
        {
            foreach (string perm in perms)
            {
                // Permissions belonging to other plugins are registered by those plugins.
                if (perm.StartsWith(Name, StringComparison.OrdinalIgnoreCase) && !permission.PermissionExists(perm, this))
                {
                    permission.RegisterPermission(perm, this);
                }
            }
        }

        private bool UserHasAnyPermission(string userId, List<string> perms)
        {
            foreach (string perm in perms)
            {
                if (permission.UserHasPermission(userId, perm))
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasHeldSpot(ulong userId)
        {
            return _heldSpots.TryGetValue(userId, out float expiresAt) && Time.realtimeSinceStartup < expiresAt;
        }

        private void RemoveExpiredSpots()
        {
            float now = Time.realtimeSinceStartup;

            foreach (KeyValuePair<ulong, float> spot in _heldSpots)
            {
                if (now >= spot.Value)
                {
                    _expiredSpots.Add(spot.Key);
                }
            }

            foreach (ulong userId in _expiredSpots)
            {
                _heldSpots.Remove(userId);
            }

            _expiredSpots.Clear();
        }

        private void AnnounceFirstJoin(BasePlayer newPlayer)
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
            {
                if (player != newPlayer)
                {
                    PrintToChat(player, GetMessage(MessageKeys.FirstJoinMessageGlobal, player.UserIDString), newPlayer.displayName);
                }
            }
        }

        #endregion

        #region Configuration

        // The fields are set when the configuration file is read.
        // ReSharper disable FieldCanBeMadeReadOnly.Local
        private class PluginConfig
        {
            [JsonProperty("Auth Level required to skip queue no matter what (3 = none, 2 = admin, 1 = moderator)")]
            public int IgnoreWithAuthLevel = 1;

            [JsonProperty("Enable first connect skip queue?")]
            public bool EnableFirstConnectSkip = true;

            [JsonProperty("Enable Queue Capacity?")]
            public bool EnableQueueCapacity = false;

            [JsonProperty("If a player has one of the listed permissions, they are affected by queue capacity.", ObjectCreationHandling = ObjectCreationHandling.Replace)]
            public List<string> PermsAffectedByQueueCapacity = new() { PermissionDefault };

            [JsonProperty("Queue capacity")]
            public int QueueCapacity = 50;

            [JsonProperty("Enable Queue Holding?")]
            public bool EnableHoldQueue = true;

            [JsonProperty("If a player has one of the listed permissions, their queue spot is held on disconnect", ObjectCreationHandling = ObjectCreationHandling.Replace)]
            public List<string> PermsGrantingHoldQueue = new() { PermissionDefault, PermissionVip };

            [JsonProperty("Number of minutes to allow a user to reconnect without a queue")]
            public int HoldTimeMinutes = 5;

            [JsonProperty("Enable Queue Skipping?")]
            public bool EnableQueueSkip = true;

            [JsonProperty("If a player has one of the listed permissions, they will skip the queue", ObjectCreationHandling = ObjectCreationHandling.Replace)]
            public List<string> PermsGrantingSkipQueue = new() { PermissionVip };

            [JsonProperty("When a user joins for the first time, message the new user. Only works with first connect queue skip enabled")]
            public bool EnablePersonalFirstJoinMessage = true;

            [JsonProperty("When a user joins for the first time, announce it to all users. Only works with first connect queue skip enabled")]
            public bool EnableGlobalFirstJoinMessage = true;
        }
        // ReSharper restore FieldCanBeMadeReadOnly.Local

        protected override void LoadDefaultConfig() => _config = new PluginConfig();

        protected override void LoadConfig()
        {
            base.LoadConfig();

            try
            {
                _config = Config.ReadObject<PluginConfig>();

                if (_config == null)
                {
                    throw new JsonException("The file is empty.");
                }
            }
            catch (JsonException ex)
            {
                // Don't save here, so the owner's file is left intact for them to fix.
                PrintError($"The configuration file is invalid, using the default configuration instead. {ex.Message}");
                LoadDefaultConfig();
                return;
            }

            SaveConfig();
        }

        protected override void SaveConfig() => Config.WriteObject(_config);

        #endregion

        #region Localization

        private static class MessageKeys
        {
            public const string CapacityReached = "CapacityReached";
            public const string FirstJoinMessage = "FirstJoinMessage";
            public const string FirstJoinMessageGlobal = "FirstJoinMessageGlobal";
        }

        protected override void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
                [MessageKeys.CapacityReached] = "The server's queue is full.",
                [MessageKeys.FirstJoinMessage] = "Welcome to the server!",
                [MessageKeys.FirstJoinMessageGlobal] = "Welcome {0} to the server!"
            }, this);
        }

        private string GetMessage(string key, string userId) => lang.GetMessage(key, this, userId);

        #endregion
    }
}
