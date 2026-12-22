using System;
using System.Collections.Generic;
using Network;
using Newtonsoft.Json.Linq;
using Oxide.Plugins;
using UnityEngine;
using Xunit;

public class UltimateQueueTests
{
    private const string DefaultPerm = "ultimatequeue.default";
    private const string VipPerm = "ultimatequeue.vip";
    private const string FirstConnectPerm = "ultimatequeue.firstconnect";

    private const ulong Player = 1;
    private const ulong OtherPlayer = 2;

    private UltimateQueue plugin;

    public UltimateQueueTests()
    {
        Time.realtimeSinceStartup = 1000f;
        ServerMgr.Instance.connectionQueue.Queued = 0;
        BasePlayer.activePlayerList.Clear();
        LoadPlugin();
    }

    #region Skipping

    [Fact]
    public void NewPlayerSkipsQueueOnlyUntilTheyHaveJoined()
    {
        Assert.True(SkipsQueue(Player));
        Connect(Player);
        Assert.False(SkipsQueue(Player));
    }

    [Fact]
    public void PlayerWithSkipPermissionSkipsQueue()
    {
        Grant(Player, FirstConnectPerm, VipPerm);
        Assert.True(SkipsQueue(Player));
    }

    [Fact]
    public void PermissionFromAnotherPluginCanSkipQueue()
    {
        LoadPlugin(config => config[ConfigKeys.SkipPerms] = new JArray("other.vip"));
        Grant(Player, FirstConnectPerm);
        plugin.permission.ForceGrant(Player.ToString(), "other.vip");
        Assert.True(SkipsQueue(Player));
    }

    [Fact]
    public void NobodySkipsQueueWhenFeaturesAreDisabled()
    {
        LoadPlugin(config =>
        {
            config[ConfigKeys.FirstConnect] = false;
            config[ConfigKeys.Skip] = false;
            config[ConfigKeys.Hold] = false;
        });
        Grant(Player, DefaultPerm, VipPerm);
        Disconnect(Connect(Player));
        Assert.False(SkipsQueue(Player));
    }

    [Theory]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 2, true)]
    [InlineData(2, 1, false)]
    [InlineData(2, 2, true)]
    [InlineData(3, 2, false)]
    public void AuthLevelSkipsQueueFromConfiguredLevel(int required, uint actual, bool expected)
    {
        LoadPlugin(config => config[ConfigKeys.AuthLevel] = required);
        Grant(Player, FirstConnectPerm);
        Assert.Equal(expected, SkipsQueue(Player, actual));
    }

    #endregion

    #region Holding

    [Theory]
    [InlineData(0, true)]
    [InlineData(299, true)]
    [InlineData(300, false)]
    public void SpotIsHeldForConfiguredTime(int secondsAway, bool expected)
    {
        BasePlayer player = Connect(Player);
        Grant(Player, DefaultPerm);
        Disconnect(player);

        Time.realtimeSinceStartup += secondsAway;
        Assert.Equal(expected, SkipsQueue(Player));

        // The periodic cleanup must never change the outcome.
        RunTimers();
        Assert.Equal(expected, SkipsQueue(Player));
    }

    [Fact]
    public void SpotIsNotHeldWithoutPermission()
    {
        Disconnect(Connect(Player));
        Assert.False(SkipsQueue(Player));
    }

    [Fact]
    public void DisconnectingAgainRenewsHeldSpot()
    {
        BasePlayer player = Connect(Player);
        Grant(Player, DefaultPerm);
        Disconnect(player);
        Time.realtimeSinceStartup += 200;
        Disconnect(player);
        Time.realtimeSinceStartup += 200;
        Assert.True(SkipsQueue(Player));
    }

    [Fact]
    public void CleanupOnlyRemovesExpiredSpots()
    {
        BasePlayer first = Connect(Player);
        BasePlayer second = Connect(OtherPlayer);
        Grant(Player, DefaultPerm);
        Grant(OtherPlayer, DefaultPerm);

        Disconnect(first);
        Time.realtimeSinceStartup += 200;
        Disconnect(second);
        Time.realtimeSinceStartup += 150;
        RunTimers();

        Assert.False(SkipsQueue(Player));
        Assert.True(SkipsQueue(OtherPlayer));
    }

    #endregion

    #region Capacity

    [Theory]
    [InlineData(49, null)]
    [InlineData(50, "The server's queue is full.")]
    public void AffectedPlayerIsRejectedOnceQueueIsFull(int queued, string expected)
    {
        LoadPlugin(config => config[ConfigKeys.Capacity] = true);
        Grant(Player, DefaultPerm);
        ServerMgr.Instance.connectionQueue.Queued = queued;
        Assert.Equal(expected, Login(Player));
    }

    // Returning anything but null for an accepted player makes Oxide ignore
    // rejections from other plugins that use CanUserLogin.
    [Fact]
    public void ExemptPlayersAreLeftToOtherPlugins()
    {
        LoadPlugin(config => config[ConfigKeys.Capacity] = true);
        Grant(Player, DefaultPerm);
        ServerMgr.Instance.connectionQueue.Queued = 50;
        Assert.Null(Login(Player, authLevel: 1));
        Assert.Null(Login(OtherPlayer));
    }

    [Fact]
    public void CapacityIsIgnoredWhenDisabled()
    {
        Grant(Player, DefaultPerm);
        ServerMgr.Instance.connectionQueue.Queued = 999;
        Assert.Null(Login(Player));
    }

    #endregion

    #region Messages

    [Fact]
    public void FirstJoinIsWelcomedAndAnnouncedOnce()
    {
        BasePlayer other = Connect(OtherPlayer);
        other.Chat.Clear();

        // Braces in a name must not be treated as a format placeholder.
        BasePlayer player = Connect(Player, "A{0}b");
        plugin.CallHook("OnPlayerConnected", player);

        Assert.Equal(new[] { "Welcome to the server!" }, player.Chat);
        Assert.Equal(new[] { "Welcome A{0}b to the server!" }, other.Chat);
    }

    [Theory]
    [InlineData(true, false, 1, 0)]
    [InlineData(false, true, 0, 1)]
    [InlineData(false, false, 0, 0)]
    public void WelcomeMessagesCanBeDisabled(bool personal, bool global, int expectedPersonal, int expectedGlobal)
    {
        LoadPlugin(config =>
        {
            config[ConfigKeys.PersonalMessage] = personal;
            config[ConfigKeys.GlobalMessage] = global;
        });
        BasePlayer other = Connect(OtherPlayer);
        other.Chat.Clear();
        BasePlayer player = Connect(Player);
        Assert.Equal(expectedPersonal, player.Chat.Count);
        Assert.Equal(expectedGlobal, other.Chat.Count);
    }

    [Fact]
    public void MessagesUseThePlayersLanguage()
    {
        LoadPlugin(config => config[ConfigKeys.Capacity] = true);
        plugin.lang.UserLanguages[OtherPlayer.ToString()] = "de";
        plugin.lang.Messages["de"] = new Dictionary<string, string>
        {
            ["CapacityReached"] = "Voll",
            ["FirstJoinMessage"] = "Hallo",
            ["FirstJoinMessageGlobal"] = "Hallo {0}"
        };

        BasePlayer german = Connect(OtherPlayer);
        BasePlayer english = Connect(Player, "Bob");
        Assert.Equal(new[] { "Hallo", "Hallo Bob" }, german.Chat);
        Assert.Equal(new[] { "Welcome to the server!" }, english.Chat);

        Grant(OtherPlayer, DefaultPerm);
        ServerMgr.Instance.connectionQueue.Queued = 50;
        Assert.Equal("Voll", Login(OtherPlayer));
    }

    #endregion

    #region Configuration

    // Renaming a key would silently reset that setting on every existing server.
    [Fact]
    public void ConfigKeysAndDefaultsAreStable()
    {
        var expected = new JObject
        {
            [ConfigKeys.AuthLevel] = 1,
            [ConfigKeys.FirstConnect] = true,
            [ConfigKeys.Capacity] = false,
            [ConfigKeys.CapacityPerms] = new JArray(DefaultPerm),
            [ConfigKeys.CapacitySize] = 50,
            [ConfigKeys.Hold] = true,
            [ConfigKeys.HoldPerms] = new JArray(DefaultPerm, VipPerm),
            [ConfigKeys.HoldMinutes] = 5,
            [ConfigKeys.Skip] = true,
            [ConfigKeys.SkipPerms] = new JArray(VipPerm),
            [ConfigKeys.PersonalMessage] = true,
            [ConfigKeys.GlobalMessage] = true
        };
        Assert.Equal(expected.ToString(), plugin.Config.Json);
    }

    [Fact]
    public void CustomizedConfigIsPreserved()
    {
        string customized = null;
        LoadPlugin(config =>
        {
            config[ConfigKeys.HoldMinutes] = 9;
            config[ConfigKeys.HoldPerms] = new JArray();
            config[ConfigKeys.SkipPerms] = new JArray("other.vip");
            customized = config.ToString();
        });
        Assert.Equal(customized, plugin.Config.Json);
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("")]
    public void InvalidConfigUsesDefaultsAndIsNotOverwritten(string json)
    {
        plugin = new UltimateQueue();
        plugin.Load(json);
        Assert.Equal(json, plugin.Config.Json);
        Assert.Single(plugin.Errors);
        Assert.True(SkipsQueue(Player));
    }

    [Fact]
    public void OnlyOwnPermissionsAreRegistered()
    {
        LoadPlugin(config => config[ConfigKeys.SkipPerms] = new JArray("ultimatequeue.gold", "ultimatequeuevip", "other.vip"));
        Assert.True(plugin.permission.Registered.SetEquals(new[]
        {
            FirstConnectPerm, DefaultPerm, VipPerm, "ultimatequeue.gold", "ultimatequeuevip"
        }));
    }

    #endregion

    #region Helpers

    private static class ConfigKeys
    {
        public const string AuthLevel = "Auth Level required to skip queue no matter what (3 = none, 2 = admin, 1 = moderator)";
        public const string FirstConnect = "Enable first connect skip queue?";
        public const string Capacity = "Enable Queue Capacity?";
        public const string CapacityPerms = "If a player has one of the listed permissions, they are affected by queue capacity.";
        public const string CapacitySize = "Queue capacity";
        public const string Hold = "Enable Queue Holding?";
        public const string HoldPerms = "If a player has one of the listed permissions, their queue spot is held on disconnect";
        public const string HoldMinutes = "Number of minutes to allow a user to reconnect without a queue";
        public const string Skip = "Enable Queue Skipping?";
        public const string SkipPerms = "If a player has one of the listed permissions, they will skip the queue";
        public const string PersonalMessage = "When a user joins for the first time, message the new user. Only works with first connect queue skip enabled";
        public const string GlobalMessage = "When a user joins for the first time, announce it to all users. Only works with first connect queue skip enabled";
    }

    private void LoadPlugin(Action<JObject> editConfig = null)
    {
        plugin = new UltimateQueue();
        plugin.Load(null);

        if (editConfig != null)
        {
            JObject config = JObject.Parse(plugin.Config.Json);
            editConfig(config);
            plugin = new UltimateQueue();
            plugin.Load(config.ToString());
        }
    }

    private void Grant(ulong userId, params string[] perms)
    {
        foreach (string perm in perms)
        {
            plugin.permission.GrantUserPermission(userId.ToString(), perm, plugin);
            Assert.True(plugin.permission.UserHasPermission(userId.ToString(), perm), $"'{perm}' is not registered");
        }
    }

    private bool SkipsQueue(ulong userId, uint authLevel = 0) =>
        plugin.CallHook("CanBypassQueue", new Connection { userid = userId, authLevel = authLevel }) is true;

    private object Login(ulong userId, uint authLevel = 0) =>
        plugin.CallHook("CanClientLogin", new Connection { userid = userId, authLevel = authLevel });

    private BasePlayer Connect(ulong userId, string name = "Bob")
    {
        var player = new BasePlayer { userID = userId, displayName = name };
        BasePlayer.activePlayerList.Add(player);
        plugin.CallHook("OnPlayerConnected", player);
        return player;
    }

    private void Disconnect(BasePlayer player)
    {
        BasePlayer.activePlayerList.Remove(player);
        plugin.CallHook("OnPlayerDisconnected", player, "Disconnected");
    }

    private void RunTimers() => plugin.timer.Callbacks.ForEach(callback => callback());

    #endregion
}
