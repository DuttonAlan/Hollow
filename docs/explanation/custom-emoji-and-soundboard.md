# Custom emoji and the soundboard

Why the server's own emoji and the soundboard work the way they do. The endpoints and events are in the [protocol reference](../reference/protocol.md#custom-emoji).

## Anyone can add and delete

Hollow is for one group of friends, and admins only exist to keep strangers out with invites. Emoji and sounds are the group's shared jokes, so everyone gets to add them and to tidy up. The list in the settings shows who added each one.

## An emoji is its name in the text

A message or reaction writes a custom emoji as `:name:`, like a mention writes `@username`. The server stores the text as it is and never rewrites it, so:

- Searching, editing and quoting a message see the same text the author wrote.
- When an emoji is deleted, messages and reactions that used it show its name instead of a broken picture.
- An emoji added later with the same name takes its place in old messages too. For a group that reuses a name on purpose, that is usually what they meant.

Names are unique, so a name points at one emoji at a time. Clients only turn `:name:` into a picture when an emoji with that name exists; anything else stays text, and code in backticks is never touched.

## Still pictures are made small, animations are kept

A still image is decoded and saved again as a small WebP, which drops its metadata on the way and keeps every emoji light to load. The server can't write animated WebP, and re-encoding a GIF frame by frame would lose its timing, so an animated GIF is stored as it was uploaded, with its metadata [cut out](files-and-images.md#metadata-is-cut-out-not-re-encoded). Because it isn't made smaller, it has to be small already: 256 KB and 256 pixels on each side at most.

## The app converts sounds before uploading

The server would need an audio library to read MP3, AAC or Ogg, only to find out how long a sound is. The webview already decodes all the formats it can play, so the app does the work instead: it decodes the file the user picks, lets them choose which 5 seconds to keep, mixes it down to mono and uploads it as a WAV. A WAV's header says exactly how many samples follow, so the server checks the length without decoding anything, and it writes a clean copy with only the format and the samples.

## Every client plays the sound itself

Playing a sound could mean mixing it into the player's microphone, so others hear it through the call. Hollow sends a short event instead, and each client in the call plays the sound from the file:

- The sound arrives as it was made, not through voice processing and the voice codec, which are tuned for speech and treat music and effects as noise.
- It plays even while the player is muted, and nothing about the microphone has to change.
- Everyone sets their own soundboard volume, separately from voices.

The cost is that a sound reaches clients at slightly different moments, which a few hundred milliseconds of a joke can afford. The server passes on one sound per person per second, so a held-down button doesn't flood the call.
