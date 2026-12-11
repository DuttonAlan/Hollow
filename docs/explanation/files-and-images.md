# Files and images

Why uploads, downloads, image metadata and pictures work the way they do. The endpoints are in the [protocol reference](../reference/protocol.md#attachments).

## Upload first, then send

A file uploads as soon as it is picked, and the message only carries its ID. Sending is then instant, a failed upload can be retried without retyping the message, and one request never mixes a large file with everything that can go wrong in a chat message.

The price is files that nobody sends. The server deletes them after a day. Deleting a message takes the same path: its files lose their message and are then deleted, so if the server stops halfway, the next cleanup finishes the job.

## Two ways to open a file

Only members of a conversation may open its files, so every request has to prove who is asking. An `<img>` tag and the webview's own download can't send an access token, which leaves two approaches:

- **Images are fetched with the token** and shown from memory. Membership is checked each time, and no address exists that could be passed on.
- **Saving a file uses a signed link.** Large files then stream to the disk instead of through the app's memory. Whoever has the link can use it, so it works for one file and one minute only.

Putting the access token itself into the address would be simpler, but addresses end up in logs, and the token opens the whole account.

## Metadata is cut out, not re-encoded

Photos carry the camera, the time and often the GPS position. The usual way to remove this is to decode the image and save it again, which costs quality and turns animations into still images. Hollow instead copies the file block by block and leaves out everything that isn't needed to show it. The pixels stay exactly the same.

Two details follow from this:

- Phones store photos unrotated and note the orientation in the EXIF data. Hollow writes that one value back; otherwise those photos would lie on their side.
- Data after the end of an image is dropped too. Some phones append a short video there, and some editing tools have left the cropped-out part of a screenshot behind.

An image whose structure can't be read is refused rather than stored with its metadata. Formats other than JPEG, PNG, GIF and WebP are stored unchanged, so a HEIC photo keeps its position.

## Files can't run in the app

Someone could upload an HTML page with a script. The server never serves such a file for display: only images it has decoded itself are shown, everything else is offered for saving, and browsers are told not to guess a different type.

## Profile and group pictures are made anew

Pictures are the exception to cutting metadata out: the server decodes the upload, cuts the chosen square and saves it as a small WebP image. The result has none of the original's metadata, because a new file is written. It is also small enough to show in every list, and it is never larger than it needs to be for the biggest place it appears.

The square is chosen in the app, which shows the picture the way the webview displays it, already turned upright. Its coordinates are therefore in the turned picture, and the server turns the picture the same way before cutting.

Every new picture gets a new ID, and the old file is deleted. A picture with a given ID never changes, so clients fetch it once, with the token like other images, and keep it in memory for as long as they run. Unlike attachments, any signed-in user may fetch any picture: a group's picture is only seen by its members, but the IDs are random enough that nobody else finds one.
