# The desktop app

Hollow is a chat app among friends, so it is meant to stay running in the background like other chat apps: messages, calls and notifications only reach the user while the client is running.

## Closing and quitting

Closing the window only hides it. Hollow keeps running with its icon in the macOS menu bar or the Windows notification area, stays connected, and keeps any call going. The icon's menu opens the window again or quits Hollow. On Windows a click on the icon also opens the window; on macOS so does a click on the Dock icon. ⌘Q on macOS quits as usual.

The menu bar icon is a one-colour ghost (`icons/tray-template.png`) that macOS draws to suit a light or dark menu bar. Windows shows the app icon.

## Starting with the computer

**Settings → App → Start with your computer** registers Hollow with the system: a launch agent on macOS, the `Run` key in the registry on Windows. The system keeps this setting, not Hollow, so the switch shows what the system says. It is off until the user turns it on.

A Hollow started this way gets the `--autostart` argument and starts without its window, as if it had been closed. It signs in from the saved session like any other start.

## The unread badge

The Dock icon on macOS shows the number of unread messages in conversations that aren't muted. Windows can't put a number on a taskbar icon, so Hollow draws a small one (the count, or 9+) and sets it as the icon's overlay. Signing out removes the badge.

Muted conversations still have unread counts in the app, but they don't add to the badge, the same as they don't notify.

## Invite links

An admin copies an invite as a link, `https://<server>/invite/<code>`, from **Settings → Invites**. The link points at a page on the Hollow server rather than straight at the app: chat apps and mail make `https://` links clickable but usually not custom schemes, and a page can help someone who doesn't have Hollow yet. Its button opens `hollow://invite?…` with the server's address and the code, and it also links to the download and shows both for typing in. The format is in the [protocol reference](../reference/protocol.md#invite-links).

The installers register `hollow://` with the system (`tauri-plugin-deep-link`). The link takes Hollow to the register form for that server with the code filled in. What happens first depends on where the app is:

- **Signed out**: it switches to the link's server at once, and a saved session there signs in instead.
- **Signed in to that server**: nothing more; the window comes to the front.
- **Signed in to another server**: it asks first, because Hollow is signed in to one server at a time and switching signs out of the current one.

Windows starts a new Hollow for each link. `tauri-plugin-single-instance` hands the link to the Hollow that is already running and quits the new one, so there is never a second copy. On macOS the running app gets the link directly. Either way, a hidden window comes back.

A development build on Windows registers `hollow://` for itself when it starts, so links open the development build until Hollow is installed again. On macOS only a bundled app can receive links, the same as for microphone permissions: build one with `npm run tauri build -- --bundles app`.

## Updates

Installed apps update themselves with Tauri's updater. They look for a new version when they start and every six hours, and **Settings → App** can check at once. A new version is downloaded in the background, and then the sidebar offers to restart Hollow with it. Restarting is the user's choice and isn't offered during a call, so an update never cuts one off. On Windows the installer runs without questions and starts Hollow again.

The versions come from the project's GitHub releases: each release has a `latest.json` that lists the version and a download for each platform, and the app reads it from the newest release. Hollow servers have nothing to do with it, so all of a server's members update from the same place, whichever server they use.

Each download is signed with a key that only the release workflow has, and the app only installs what matches the public key built into it. This is separate from code signing for macOS and Windows, which Hollow doesn't do: friends allow the app once when they install it the first time, and updates replace it without asking again.

Development builds (`npm run tauri dev`) don't look for updates. To publish a version, see [release a new version](../how-to/release-a-new-version.md).
