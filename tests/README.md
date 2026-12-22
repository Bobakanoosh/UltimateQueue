# Tests

Neither of these is needed to use the plugin. Only `UltimateQueue.cs` goes on OxideMod.

## Unit tests

Fast tests of the plugin's logic, using stand-ins for Rust and Oxide. Run them after every change. They also run on every pull request. They need the [.NET 9 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet test tests/unit
```

If the plugin starts using a new Rust or Oxide API, add it to `unit/Stubs.cs`. The stand-ins can't tell you when the real API changes, which is what the server test is for.

## Server test

Runs the plugin on a real server, passing simulated players through Rust's own login, queue, connect and disconnect code. Run it before a release, or after a Rust or Oxide update. It takes about two minutes.

**Only use a disposable server.** The test changes the plugin's configuration and German messages, blocks messages to real players, and leaves simulated players and permissions behind.

1. Install a Rust server with Oxide, ideally in `/tmp/ultimatequeue-test` (`%TEMP%\ultimatequeue-test` on Windows).
2. Copy `UltimateQueue.cs` and `tests/server/UltimateQueueTest.cs` to `oxide/plugins`.
3. Run `uqtest.run` in the server console, or start the server with `-uqtest` to run the test and then shut down.
4. Look for `PASS`, `FAIL` and the final `RESULT` line in the server log.

Steam and anti-cheat checks are skipped, as no real game client connects.

The server takes over 5 GB. To delete it and the unit tests' build output, stop the server and run:

```sh
bash .claude/skills/clean-test-data/clean.sh
```
