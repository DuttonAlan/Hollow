# Time-ordered IDs

Every entity in Hollow has a UUIDv7 as its ID. These start with a timestamp, so sorting by ID sorts by creation time. This page explains what Hollow gets from that and why it has its own generator.

## What the order is for

Message history is loaded in pages, going backwards: "the 50 messages before this one". The obvious approach, skipping a number of rows, breaks in a chat. When a message arrives while someone scrolls up, every position shifts and they see a message twice.

Hollow uses the oldest loaded message as the cursor instead, and asks for messages with a smaller ID. New messages don't move it. Because the ID carries the order, it is the only cursor needed. A timestamp would need a second value to separate messages sent at the same moment.

Read state works the same way. Each member has one read position per conversation, the ID of the newest message they have read, and everything with a greater ID is unread. The position is only compared, never looked up, so it stays valid when that message is deleted.

It also suits the database. One index on conversation and ID answers both queries directly, however long the history is.

## Why not numbers or random UUIDs

Counting numbers are ordered too, but the database has to hand them out. With UUIDs the server knows the ID before it saves anything, which makes it easy to create a conversation and its members together. Random UUIDs (version 4) have that advantage but no order.

The price is that an ID reveals when something was created. In Hollow, the people who can see an ID can generally see that anyway.

## Why Hollow has its own generator

.NET's `Guid.CreateVersion7()` is precise to the millisecond and fills the rest with random bits. Two IDs from the same millisecond can therefore come out in the wrong order, and two quick messages could swap places.

`Ids.New()` starts from the same value but remembers the last ID it gave out. If the new one isn't greater, it uses the last one plus one. Every ID is then greater than the one before.

This holds within one server process, which is how Hollow runs. Between several processes, the order would only be as good as their clocks. `Guid.NewGuid()` would break the order entirely, so entities always use `Ids.New()`.
