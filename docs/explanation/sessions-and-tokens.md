# Sessions and tokens

Signing in to Hollow gives the client two tokens: an access token for every request, and a refresh token whose only use is to get the next pair. This page explains why there are two and what that means when one leaks. For the exact requests and fields, see the [protocol reference](../reference/protocol.md#authentication).

## Why two tokens

The access token is a signed JWT. The server can check it without a database lookup, but it also can't take one back: a leaked access token works until it expires. That is why it only lives for 15 minutes.

Nobody wants to sign in every 15 minutes, so the refresh token lasts 30 days. It can afford to, because the server keeps a record of each one and can revoke it. It is also sent far less often.

Administrator rights are deliberately not in the access token. The server looks them up when they matter, so the token only says who someone is.

## Why a refresh token works once

Every refresh revokes the token that was used and issues a new one. All the tokens that descend from one sign-in form a *family*, which is what a session is on the server.

This makes theft visible. If someone copies a refresh token, both they and the owner hold the same one. Whoever uses it second presents a token that has already been used. The server can't tell which of them is the thief, so it revokes the whole family: neither can refresh again, and the owner signs in anew. The owner's other devices have their own families and stay signed in.

The cost is that an honest client must not send the same refresh token twice, as that looks like theft. The desktop client therefore lets all concurrent callers share a single refresh request.

## When the answer gets lost

If the connection drops during a refresh, the server has used up the old token but the client never receives the new one. It can only send the old one again.

The server accepts that for 5 minutes, provided the new token hasn't been used. An unused successor is what a lost answer looks like. The server then replaces the successor, so a session never has more than one working refresh token.

This doesn't hide theft, but can delay noticing it. If a thief uses the old token within those minutes, the owner's token is the one that gets replaced. The owner's next refresh presents it, and the whole family is revoked as before.

## Where tokens are kept

The server stores only a SHA-256 hash of each refresh token, so a copy of the database contains nothing that can be used to sign in. A fast hash is enough here, unlike for passwords: the tokens are 32 random bytes and can't be guessed.

On the client, the refresh token is in the macOS Keychain or the Windows Credential Manager, and the access token only in memory. The webview's `localStorage` holds settings but no tokens.

## What signing out does

Signing out revokes the family, so the session can't be refreshed. An access token that was already issued stays valid until it expires.

Changing the password revokes every family of the user, on all devices, and starts a new one for the device that changed it. Someone who learned the old password then loses access at the latest when their access token expires.

The gateway checks the token only when a connection opens. An open connection carries on after its token expires, which avoids dropping everyone every 15 minutes. It also means that revoking a session doesn't close connections that are already open.

## Why issuing is separate from signing in

`TokenService` issues tokens for a user and doesn't know how that user proved who they are. Registering and logging in with a password both end in the same call, so the rules for lifetimes, rotation and revocation exist in one place.
