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

Calls that were already running when the client connected don't ring, since they may have started long ago.

## Speakers on macOS

WebKit, which shows the app on macOS, can't play call audio on a chosen device. Calls use the system's output there, and the choice of speakers only appears on Windows.
