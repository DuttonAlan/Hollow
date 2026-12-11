# Voice calls

Audio never passes through the Hollow server. Clients send it to LiveKit, which forwards it to the others in the call. The server decides who may join and tells everyone which calls are running.

## LiveKit knows who is in a call

A client can crash, lose its network or be closed at any moment. LiveKit notices, because it holds the connection, so the server doesn't ask clients to report that they joined or left. It listens to LiveKit's webhooks instead.

Webhooks can get lost, for example while the server restarts. The server therefore also compares its calls with LiveKit's rooms when it starts and once a minute after that. A missed webhook corrects itself within that minute, and restarting the server doesn't interrupt calls.

As LiveKit can always be asked again, running calls are only kept in memory. The database has no record of calls, and there is no call history.

## When a call starts and ends

LiveKit keeps an empty room open for a while. For people, a call is over when the last person leaves. So a call starts with the first participant and ends with the last one, whatever the room does. Calling again right away is a new call and rings again, even if LiveKit still has the old room.

## Membership

Tokens are only given to members and work for two minutes. Someone can still be removed from a group between getting a token and using it, so the server checks again when LiveKit reports that they joined, and disconnects them if they are no longer a member.

## Ringing

Ringing happens in the client. It starts with the `call.started` event and stops after 30 seconds, or when the user answers on any device. Declining only silences the device it happens on; the call goes on, and the user can still join it from the conversation.

Calls that were already running when the client connected don't ring, since they may have started long ago. Calls in muted conversations don't ring either.

While the user is in a call, a short sound rises when someone joins it and falls when someone leaves. It follows the server's `call.participant_joined` and `call.participant_left` events, and **Settings → Notifications** turns it off.

## Losing the connection

LiveKit's client repairs short interruptions by itself and gives up after about 40 seconds. Hollow's client then gets a new token and joins again, for up to another minute. The microphone stays muted if it was. A shared screen isn't shared again, because the webview only allows capturing one after a click.

Joining an empty room starts a new call, which would ring for everyone. So the client only rejoins while the server still lists the call, and otherwise reports that it ended.

Being removed from the call, or joining it on another device, also ends the connection. The client doesn't rejoin then.

## Testing the microphone

**Settings → Voice** can test the microphone outside a call. The test opens the microphone in the webview, without LiveKit, and releases it when it is stopped, when the settings are left, or when a call starts, so a call never competes with it for the device. It can't run during a call.

Reducing background noise is the browser's noise suppression for the microphone, which LiveKit passes on when it opens it. It is on by default and applies at once, also during a call.

## Speakers on macOS

WebKit, which shows the app on macOS, can't play call audio on a chosen device. Calls use the system's output there, and the choice of speakers only appears on Windows.
