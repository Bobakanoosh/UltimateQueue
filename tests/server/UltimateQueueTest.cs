using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Network;
using Newtonsoft.Json.Linq;
using Oxide.Core;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Ultimate Queue Test", "Bobakanoosh", "1.0.0")]
    [Description("Tests Ultimate Queue on a real server using simulated players. For disposable test servers only.")]
    public class UltimateQueueTest : RustPlugin
    {
        private const string DefaultPerm = "ultimatequeue.default";
        private const string VipPerm = "ultimatequeue.vip";
        private const string FirstConnectPerm = "ultimatequeue.firstconnect";

        private const string AutoRunSwitch = "-uqtest";
        private const string BannedName = "BannedByOtherPlugin";
        private const float ReloadTimeoutSeconds = 120f;

        // Chat messages sent to each simulated player.
        private static Dictionary<ulong, List<string>> chat;

        private readonly List<Connection> connections = new List<Connection>();
        private readonly List<BasePlayer> players = new List<BasePlayer>();
        private ulong nextUserId;
        private bool running;
        private int passed;
        private int failed;

        private Plugin Target => plugins.Find("UltimateQueue");
        private ConnectionQueue Queue => ServerMgr.Instance.connectionQueue;
        private string ConfigPath => Path.Combine(Interface.Oxide.ConfigDirectory, "UltimateQueue.json");
        private string GermanPath => Path.Combine(Interface.Oxide.LangDirectory, "de", "UltimateQueue.json");

        #region Running

        private void Init() => chat = new Dictionary<ulong, List<string>>();

        private void Unload() => chat = null;

        private void OnServerInitialized()
        {
            if (Facepunch.CommandLine.HasSwitch(AutoRunSwitch))
            {
                Run();
            }
        }

        [ConsoleCommand("uqtest.run")]
        private void RunCommand(ConsoleSystem.Arg arg)
        {
            if (arg.Connection == null)
            {
                Run();
            }
        }

        private void Run()
        {
            if (!running)
            {
                running = true;
                ServerMgr.Instance.StartCoroutine(RunAll());
            }
        }

        private IEnumerator RunAll()
        {
            int maxPlayers = ConVar.Server.maxplayers;
            int rejoinDelay = ConVar.Server.rejoin_delay;
            string config = File.Exists(ConfigPath) ? File.ReadAllText(ConfigPath) : null;
            passed = failed = 0;

            // Oxide saves players' permissions, so each run needs new IDs. These are lower than any real Steam ID.
            nextUserId = 76561100000000000 + (ulong)(DateTime.UtcNow - new DateTime(2020, 1, 1)).TotalSeconds * 100;

            // Nobody fits on the server, so everyone who can't skip the queue ends up in it.
            ConVar.Server.maxplayers = 0;

            // Rust also holds spots by itself, which would hide whether the plugin does.
            ConVar.Server.rejoin_delay = 0;

            // Unwrap nested coroutines here so an exception in any of them is reported.
            var stack = new Stack<IEnumerator>();
            stack.Push(Tests());

            while (stack.Count > 0)
            {
                bool moved;

                try
                {
                    moved = stack.Peek().MoveNext();
                }
                catch (Exception ex)
                {
                    failed++;
                    PrintError($"FAIL stopped by an exception: {ex}");
                    break;
                }

                if (!moved)
                {
                    stack.Pop();
                    continue;
                }

                IEnumerator nested = stack.Peek().Current as IEnumerator;

                if (nested != null)
                {
                    stack.Push(nested);
                }
                else
                {
                    yield return stack.Peek().Current;
                }
            }

            DisconnectAll();
            ConVar.Server.maxplayers = maxPlayers;
            ConVar.Server.rejoin_delay = rejoinDelay;

            if (config != null)
            {
                File.WriteAllText(ConfigPath, config);
            }

            running = false;
            Puts($"RESULT {passed} passed, {failed} failed");

            if (Facepunch.CommandLine.HasSwitch(AutoRunSwitch))
            {
                ConsoleSystem.Run(ConsoleSystem.Option.Server, "quit");
            }
        }

        private void Check(string name, object expected, object actual)
        {
            if (Equals(expected, actual))
            {
                passed++;
                Puts($"PASS {name}");
            }
            else
            {
                failed++;
                PrintError($"FAIL {name}: expected '{expected}' but got '{actual}'");
            }
        }

        #endregion

        #region Tests

        private IEnumerator Tests()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(GermanPath));
            File.WriteAllText(GermanPath, "{\"CapacityReached\":\"Voll\",\"FirstJoinMessage\":\"Hallo\",\"FirstJoinMessageGlobal\":\"Hallo {0}\"}");

            yield return LoadTarget();
            TestSkipping();
            TestFirstJoin();

            yield return LoadTarget(config => config["Number of minutes to allow a user to reconnect without a queue"] = 1);
            yield return TestHolding();

            yield return LoadTarget(config =>
            {
                config["Enable Queue Capacity?"] = true;
                config["Queue capacity"] = 2;
            });
            TestCapacity();

            yield return LoadTarget(config =>
                config["If a player has one of the listed permissions, they will skip the queue"] = new JArray("ultimatequeue.gold", "ultimatequeuevip"));
            Check("custom permission skips", "skipped", Enqueue(CreateConnection(FirstConnectPerm, "ultimatequeue.gold")));
            Check("custom permission without a dot skips", "skipped", Enqueue(CreateConnection(FirstConnectPerm, "ultimatequeuevip")));

            yield return LoadTarget(config => config["Enable first connect skip queue?"] = false);
            Connection player = CreateConnection();
            Check("new player waits when first connect skip is off", "queued", Enqueue(player));
            Connect(player);
            Check("no welcome when first connect skip is off", "", GetChat(player));
        }

        private void TestSkipping()
        {
            Check("new player skips", "skipped", Enqueue(CreateConnection()));
            Check("returning player waits", "queued", Enqueue(CreateConnection(FirstConnectPerm)));
            Check("vip skips", "skipped", Enqueue(CreateConnection(FirstConnectPerm, VipPerm)));

            Connection moderator = CreateConnection(FirstConnectPerm);
            moderator.authLevel = 1;
            Check("moderator skips", "skipped", Enqueue(moderator));

            Check("login is accepted", "accepted", Login(CreateConnection()));
            CheckOtherPluginRejection();
        }

        private void TestFirstJoin()
        {
            Connection english = CreateConnection();
            Connection german = CreateConnection();
            german.info.Set("global.language", "de");
            Connect(english);
            Connect(german);
            chat.Clear();

            Connection player = CreateConnection();
            player.username = "New{0}Guy";
            BasePlayer entity = Connect(player);

            Check("new player is welcomed", "Welcome to the server!", GetChat(player));
            Check("announcement in English", "Welcome New{0}Guy to the server!", GetChat(english));
            Check("announcement in German", "Hallo New{0}Guy", GetChat(german));
            Check("waits after having joined", "queued", Enqueue(player));

            Disconnect(entity);
            Check("spot isn't held without permission", "queued", Enqueue(player));
        }

        private IEnumerator TestHolding()
        {
            Connection player = CreateConnection(DefaultPerm);
            BasePlayer entity = Connect(player);
            Check("waits before disconnecting", "queued", Enqueue(player));

            Disconnect(entity);
            Check("spot is held after disconnecting", "skipped", Enqueue(player));

            yield return new WaitForSecondsRealtime(55f);
            Check("spot is held after 55 of 60 seconds", "skipped", Enqueue(player));

            yield return new WaitForSecondsRealtime(6f);
            Check("spot has expired after 61 of 60 seconds", "queued", Enqueue(player));
        }

        private void TestCapacity()
        {
            Check("login is accepted below capacity", "accepted", Login(CreateConnection(DefaultPerm)));

            JoinQueue(CreateConnection(FirstConnectPerm));
            JoinQueue(CreateConnection(FirstConnectPerm));
            Check("queue is filled", 2, Queue.Queued);

            Check("affected player is rejected at capacity", "rejected", Login(CreateConnection(DefaultPerm)));
            Check("unaffected player is accepted at capacity", "accepted", Login(CreateConnection()));

            Connection moderator = CreateConnection(DefaultPerm);
            moderator.authLevel = 1;
            Check("moderator is accepted at capacity", "accepted", Login(moderator));
            CheckOtherPluginRejection();
        }

        // This plugin plays the part of the other plugin.
        private object CanUserLogin(string name, string id, string ip) => name == BannedName ? "Banned" : null;

        private void CheckOtherPluginRejection()
        {
            Connection banned = CreateConnection();
            banned.username = BannedName;
            Check("rejection by another plugin is honored", "rejected", Login(banned));
        }

        #endregion

        #region Simulated players

        private Connection CreateConnection(params string[] perms)
        {
            ulong userId = ++nextUserId;
            var connection = new Connection
            {
                userid = userId,
                ownerid = userId,
                guid = userId,
                username = "Player",
                os = "windows",
                ipaddress = "127.0.0.1:1",
                active = true
            };

            foreach (string perm in perms)
            {
                permission.GrantUserPermission(userId.ToString(), perm, null);
            }

            connections.Add(connection);
            return connection;
        }

        // Rust calls this hook for each new connection, and stops if it returns a value.
        private string Login(Connection connection) =>
            Interface.CallHook("IOnUserApprove", connection) == null ? "accepted" : "rejected";

        private void JoinQueue(Connection connection) =>
            typeof(ConnectionQueue).GetMethod("Join", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Queue, new object[] { connection });

        private string Enqueue(Connection connection)
        {
            JoinQueue(connection);
            string result = Queue.IsJoining(connection.userid) ? "skipped" : Queue.IsQueued(connection.userid) ? "queued" : "neither";
            Queue.RemoveConnection(connection);
            return result;
        }

        private BasePlayer Connect(Connection connection)
        {
            connection.state = Connection.State.Connected;
            connection.connected = true;
            BasePlayer player = ServerMgr.Instance.SpawnNewPlayer(connection);
            players.Add(player);
            return player;
        }

        private void Disconnect(BasePlayer player) => ServerMgr.Instance.OnDisconnected("Disconnected", player.net.connection);

        private void DisconnectAll()
        {
            foreach (Connection connection in connections)
            {
                Queue.RemoveConnection(connection);
            }

            // Killing a connected player instead of disconnecting them crashes the server.
            foreach (BasePlayer player in players)
            {
                if (player != null && player.net?.connection != null)
                {
                    Disconnect(player);
                }
            }

            connections.Clear();
            players.Clear();
            chat.Clear();
        }

        private string GetChat(Connection connection)
        {
            List<string> messages;
            return chat.TryGetValue(connection.userid, out messages) ? string.Join("|", messages) : "";
        }

        // Records chat, and stops commands from being sent to clients that don't exist.
        [AutoPatch]
        [HarmonyPatch(typeof(ConsoleNetwork), nameof(ConsoleNetwork.SendClientCommand), new[] { typeof(Connection), typeof(string), typeof(object[]) })]
        private static class SendClientCommandPatch
        {
            private static bool Prefix(Connection cn, string strCommand, object[] args)
            {
                if (chat != null && cn != null && strCommand == "chat.add")
                {
                    List<string> messages;

                    if (!chat.TryGetValue(cn.userid, out messages))
                    {
                        chat[cn.userid] = messages = new List<string>();
                    }

                    messages.Add(args[args.Length - 1].ToString());
                }

                return false;
            }
        }

        #endregion

        #region Plugin loading

        // Reloads Ultimate Queue with its default configuration plus the given changes.
        private IEnumerator LoadTarget(Action<JObject> editConfig = null)
        {
            DisconnectAll();
            File.Delete(ConfigPath);
            yield return Reload();

            if (editConfig != null)
            {
                JObject config = JObject.Parse(File.ReadAllText(ConfigPath));
                editConfig(config);
                File.WriteAllText(ConfigPath, config.ToString());
                yield return Reload();
            }
        }

        private IEnumerator Reload()
        {
            Plugin previous = Target;
            float timeoutAt = Time.realtimeSinceStartup + ReloadTimeoutSeconds;
            Interface.Oxide.ReloadPlugin("UltimateQueue");

            while (Target == null || Target == previous || !Target.IsLoaded)
            {
                if (Time.realtimeSinceStartup > timeoutAt)
                {
                    throw new TimeoutException("UltimateQueue didn't load. Is it in the plugins folder?");
                }

                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        #endregion
    }
}
