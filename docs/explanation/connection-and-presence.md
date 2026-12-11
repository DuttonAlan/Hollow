# Connection, presence and notifications

Each client keeps one WebSocket open to the server, the gateway. New messages, presence, statuses and notifications all depend on it.

## Noticing a lost connection

A connection can die without either side being told, for example when a laptop sleeps or changes networks. The client therefore sends a `ping` regularly, and gives the connection up if no answer comes within 10 seconds. It also checks right away when its window gets the focus or the system reports that the network is back.

It then reconnects after 1, 2, 5, 10 and finally every 30 seconds. The delays vary a little at random, so that clients don't all return in the same moment after a server restart. The counter only starts over once the server has sent `ready`, so a server that accepts connections but can't serve them isn't flooded.

## Catching up

The server doesn't keep events for clients that are away. After reconnecting, the client gets its conversations with their unread counts in `ready`, and loads the messages of the conversations it had open again. That finds edits and deletions as well as new messages, which a list of "messages since" would not.

## Who counts as online

A user is online while any of their devices has a gateway connection. There is nothing to set, and being idle doesn't matter.

Going offline is announced 10 seconds late. Most lost connections are back within that time, and without the delay people would appear to leave and return each time.

Presence is visible to everyone on the server, not only to people who share a conversation. Hollow's servers are invite-only and meant for people who know each other, and Home lists everyone on the server anyway.

Presence is only kept in memory: after a restart, the server learns it from the clients that reconnect.

## Online, away and do not disturb

Whether someone is connected and whether they want to be reached are two different things, so Hollow keeps them apart. Presence is measured; availability is chosen. A user picks Online, Away or Do not disturb from their own picture at the bottom of the sidebar or in **Settings → Profile**, and it stays until they change it. Hollow doesn't switch to Away by itself when the computer is idle.

Others only see the availability while the user is online: someone who is offline shows no dot at all, whatever they picked. Each one has its own shape as well as its color, so it doesn't depend on telling colors apart: a full dot for Online, a crescent in the warning color for Away, and a dot with a bar for Do not disturb.

The availability and the custom status belong to the user, not to a device, so the server stores them and tells everyone, the user's other devices included. A custom status can clear itself after a chosen time. The client turns "Today" into the coming midnight in its own time zone before sending it, as the server doesn't know the user's time zone.

## When notifications appear

The client shows them, not the server, so they need Hollow to be running. They appear while its window isn't focused, for messages from others and for calls that ring. After a lost connection, each conversation with missed messages gets one notification with the latest message.

Closing the window doesn't stop Hollow: it keeps running in the menu bar or notification area, so notifications still come. See [the desktop app](desktop-app.md).

New messages from others also play a short sound, whether or not the window is focused, except for the conversation that is open in the focused window. The sound is Hollow's own and generated in the app, like the ringtone, and plays on the speakers chosen for calls. Notifications themselves are silent, so a message isn't heard twice. Muted conversations play no sound unless the message mentions the user.

**Settings → Notifications** turns notifications off, hides their message text so they only say who wrote, and turns off the sounds for new messages and for people joining or leaving the user's call. These choices belong to the device and are stored with the other settings in the webview.

**Do not disturb** silences everything on all of the user's devices: no notifications, and calls don't ring, not even in the app. Messages still arrive and count as unread, and running calls still show, so nothing is missed by looking.

Muting belongs to the user and not to the device, so the server stores it. A muted conversation doesn't ring or notify, but keeps its unread count and shows running calls. A message that mentions the user still notifies: muting quiets a busy group, and a mention is someone asking for that user in particular. Do not disturb silences mentions too.

Removing a conversation from the list with its × works the same way: the server stores it per member, so it disappears on all of the user's devices, and nothing is deleted. The next message in it brings it back for everyone who removed it, and so does opening it, from search, Home or a notification.

On macOS, webviews are suspended when their window has been hidden for a while. Hollow turns this off for its window, or the gateway would disconnect and notifications would stop.

Clicking a notification opens its conversation. Windows only reports clicks while the notification is on screen, not from the notification center.
