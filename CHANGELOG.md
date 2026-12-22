# Changelog

## 1.1.1

* Code style cleanup for OxideMod's code inspection. No changes in behavior.

## 1.1.0

Updated for the current OxideMod plugin guidelines. Existing configuration, permissions and language files keep working.

### Fixed

* Login rejections from other plugins using `CanUserLogin` were ignored while this plugin was loaded.
* Held spots could last up to a minute longer than configured.
* The first join welcome message and announcement always used the server's default language instead of each player's own.
* An invalid configuration file stopped the plugin from loading. Defaults are now used and the file is left untouched.
* The documented default for the auth level option didn't match the actual default (`1`).

### Changed

* Hooks and timers for disabled features are no longer active.
* Checking the queue size no longer collects all server statistics on every login.
* Granting the first connect permission is no longer logged to the console.
* Expanded the documentation of permissions and configuration options.
