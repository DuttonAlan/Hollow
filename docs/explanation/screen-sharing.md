# Screen sharing

A shared screen is another track in the [voice call's](voice-calls.md) LiveKit room, next to the microphones. The Hollow server allows it in the join token, and learns who shares from LiveKit's webhooks and its regular comparison with LiveKit's rooms, the same way it learns who is in a call. The running call lists them, so members see who shares before they join, for example on Home.

## Only the watched screen is received

Video needs far more bandwidth than voices. Clients therefore don't subscribe to everything in the room, but to all microphones and to the one screen the user is watching, with its audio. Stopping watching or switching to another screen ends the download of the previous one.

The first share opens by itself if the user isn't watching anything. Later ones only appear in the list, so a new share never replaces what someone is looking at.

## Quality

| Choice | Largest size | Full size bitrate | Gives way on a bad connection |
|---|---|---|---|
| 720p, 30 fps | 1280 × 720 | 2.5 Mbit/s | Frame rate |
| 1080p, 30 fps | 1920 × 1080 | 5 Mbit/s | Frame rate |
| 1080p, 60 fps | 1920 × 1080 | 8 Mbit/s | Resolution |

At 30 fps text should stay readable, so the picture keeps its size. At 60 fps motion matters more.

The bitrates are upper limits, and a still screen needs much less. The sharing client also sends a copy at half the width and height, which takes up to another quarter of the bitrate. Viewers get the size that fits the space they show it in, and fullscreen switches to the full size. Sizes that nobody watches aren't sent.

## Choosing what to share

The webview only hands out a screen after the user picked it in the system's own dialog, so Hollow can't show a list itself. Sharing can also end outside Hollow, through the system's "stop sharing" control or because the shared window was closed. Hollow ends the share in the call then too.

## The pop-out window

The pop-out is the webview's picture-in-picture window. It stays on top of other apps and uses the call's existing connection. A second Hollow window would need a connection of its own, and LiveKit would count it as another participant.

Picture-in-picture closes when its video leaves the page. The pop-out therefore has its own invisible video outside the conversation, so it stays open while the user reads other chats. The button is missing in webviews without picture-in-picture.

## System audio

On Windows, a share can include what the computer plays. That would normally include the call, and everyone would hear themselves. Hollow asks the webview to leave out its own sound, and doesn't offer system audio if the webview can't do that.

WebKit, which shows the app on macOS, can't capture system audio, so the choice doesn't appear there.
