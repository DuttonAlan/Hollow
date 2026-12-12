---
name: pr-description
description: Write the title and description of a Hollow pull request for the current branch, in the style of the existing PRs. Use when asked for a PR title, PR description, PR body or PR text, or before opening a PR.
---

# PR title and description

Write the title and description for the current branch's pull request against `main`. Match the earlier PRs. If you are unsure of the style, read one or two with `gh pr view <n> --json title,body`.

## 1. Gather what changed

- `git log --oneline main..HEAD` and `git diff --stat main...HEAD` for the scope.
- Read the diff of what matters: controllers and services, contracts, migrations, new client modules and components, `docs/reference/protocol.md`, `CLAUDE.md`, and settings in `docs/reference/configuration.md`. Don't describe a file from its name alone.
- List the new or changed tests (their method names say what they cover).
- If the branch has an open PR already (`gh pr view --json title,body`), start from its text and update it.

## 2. Check what you will claim

Run what you can, and only report as passed what actually passed:

- From `client/`: `npm run check` and `npm run build`.
- From `server/`: `dotnet build`. Run `dotnet test` too if Docker is running.
- If the Tauri side changed: `cargo clippy` in `client/src-tauri/`.

If a check fails or can't run, say so. Don't leave it out silently.

## 3. Title

A Conventional Commit, lowercase after the type: `feat: …`, `fix: …`, `chore: …`. Name the features a user would notice, joined with commas and "and", for example `feat: reactions, replies, typing indicator, emoji picker and mentions`. Don't name modules, and don't use the branch name.

## 4. Description

```markdown
## Summary

<One paragraph, for the friends who use Hollow: what they can do now that they couldn't before, in plain words. No file names.>

### Server
- **<Feature>**: <the endpoints or events, what they do, the limits and the rules>. <Which service or class, in backticks.>
- New setting `<Section:Key>`, by default `<value>`.   (only if there is one)
- Migration: `<Name>` <what it adds, in a few words>.

### Desktop (Tauri)
- <plugins, capabilities, `tauri.conf.json`, Rust changes>   (only if `src-tauri/` changed)

### Client
- **<Feature>** (`module.svelte.ts`): <what the user sees and how it behaves, including edge cases such as being offline, events arriving out of order, or reconnecting>.
- Smaller changes as plain bullets.

### Docs
- `<page>`: <what was added or changed>.

## Testing
- New `<TestClass>` covers <the cases, in words>.
- `npm run check` and `npm run build` pass. The server builds with no warnings.
- [ ] `dotnet test` (Docker must be running)
- [ ] <A manual check that a person must do in the app, one per line>
```

### Rules

- Keep the section order: Summary, Server, Desktop (Tauri), Client, Docs, then Testing. Leave out a section with nothing in it. Add another `###` section only for a large area of its own, such as `### Release`.
- Start a bullet with a **bold name** when it introduces a feature. Changes that aren't a feature get a plain bullet.
- Put code names in backticks: endpoints, events, settings, files, classes. Write them exactly as they appear in the code.
- Say why when it isn't obvious, for example "on a click rather than automatically, because Safari shows an error…".
- Describe only what the branch contains. Leave out plans, follow-ups and anything you didn't confirm in the diff.
- Under Testing, a checkbox `[ ]` is a check that a person still has to do, such as manual checks in a bundled app on macOS and Windows, or `dotnet test` if you couldn't run it. Things you ran and saw pass are plain bullets.
- End the description with the attribution line that the session asks for, if it asks for one.

## 5. Hand it over

Give the title and then the description in a fenced `markdown` block, ready to paste. Note any check that failed or couldn't run. Don't push or open the PR unless asked. If asked, use `gh pr create --title … --body-file …` (or `gh pr edit` for an existing PR), with the body written to a file in the scratchpad.
