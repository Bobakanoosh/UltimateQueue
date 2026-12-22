# Ultimate Queue

An Oxide plugin for Rust servers. `UltimateQueue.cs` is the whole plugin and the only file uploaded to OxideMod.

## Changing the plugin

- Follow Oxide's [reviewer guidelines](https://github.com/OxideMod/Oxide.Docs/tree/main/docs/guides/reviewers/guidelines).
- Don't rename config keys, permissions or language keys. Existing servers depend on them.
- For each release, update the version in `[Info]`, `CHANGELOG.md`, and `README.md` if options or permissions changed.

## Testing

See `tests/README.md` for details.

- Run `dotnet test tests/unit` after every change. It also runs on every PR.
- Run the server test before a release, or when hooks or Rust/Oxide APIs change.

## Test data

A test server takes over 5 GB, so don't leave one behind.

- Put everything a server test needs (server, downloads, tools, logs) in `/tmp/ultimatequeue-test`, and nowhere else.
- Bind the server to `127.0.0.1` on ports that aren't in use. Other Rust servers may be running on this machine, so never stop or modify them.
- Use the `clean-test-data` skill as soon as you're done with the server, without being asked. Also use it when a PR is merged or closed.
