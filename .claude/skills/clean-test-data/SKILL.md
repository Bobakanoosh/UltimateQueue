---
name: clean-test-data
description: Deletes leftover Ultimate Queue test data, mainly the 5+ GB disposable Rust server. Use after finishing a server test, when a PR is merged or closed, or when the user asks to clean up or free disk space.
---

# Clean test data

From the repository root, run:

```sh
bash .claude/skills/clean-test-data/clean.sh
```

It deletes `/tmp/ultimatequeue-test` (`%TEMP%\ultimatequeue-test` on Windows) and the unit tests' `bin` and `obj` folders. Add `--dry-run` to only list them.

- If it says the test server is still running, check whether a test is in progress. Only stop that server if you started it, then run the script again.
- Never delete or stop other Rust servers, such as those in `rdc-dev`. They aren't test data.
- Tell the user how much space was freed.
