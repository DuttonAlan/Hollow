# Release a new version

Installed apps update themselves from the newest GitHub release, see [the desktop app](../explanation/desktop-app.md#updates). The [release workflow](../../.github/workflows/release.yml) builds and publishes one for each version tag.

## Once: the update signing key

The app only installs updates signed with the key whose public half is in its config. Create the pair on your own machine:

```bash
cd client
npx tauri signer generate -w ~/.tauri/hollow.key
```

It asks for a password and writes `~/.tauri/hollow.key` (private) and `~/.tauri/hollow.key.pub` (public).

1. Put the content of `hollow.key.pub` in `client/src-tauri/tauri.conf.json` as `plugins.updater.pubkey`, and commit it. Only apps built after this can install updates.
2. In the repository's **Settings → Secrets and variables → Actions**, add `TAURI_SIGNING_PRIVATE_KEY` with the content of `hollow.key` and `TAURI_SIGNING_PRIVATE_KEY_PASSWORD` with the password.
3. Keep `hollow.key` and its password somewhere safe, such as a password manager. Without them, installed apps can't be updated anymore: friends would have to install a new app by hand.

## Each release

1. Set the new version, for example `0.2.0`, in `client/src-tauri/tauri.conf.json`, `client/src-tauri/Cargo.toml` and `client/package.json`. The app compares versions, so it must be higher than the last release.
2. Commit the change on `main`.
3. Tag the commit and push the tag:

   ```bash
   git tag v0.2.0
   git push origin v0.2.0
   ```

The workflow checks that the tag matches the version in `tauri.conf.json` and that the config has a public key, then creates a draft release, builds the macOS app (one for Apple silicon and Intel) and the Windows installer into it, and publishes it once both are uploaded. Running apps find it within six hours, or at once from **Settings → App → Check now**.

For a first install, friends download `Hollow_<version>_universal.dmg` or `Hollow_<version>_x64-setup.exe` from the release.

If a build fails, the release stays a draft and apps don't see it. Delete the draft and the tag on GitHub, fix the problem, and tag again.
