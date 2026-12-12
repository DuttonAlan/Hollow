// Shapes of the server's JSON. See docs/reference/protocol.md.

/** Whether a user wants to be reached. Only shown while they are online. */
export type Availability = "online" | "away" | "doNotDisturb";

/** What a user wrote about themselves, such as "🎮 Playing until 10". Has an emoji, a text or both. */
export interface CustomStatus {
  emoji: string | null;
  text: string | null;
  /** When it clears itself, or null if it stays until changed. */
  expiresAt: string | null;
}

export interface User {
  id: string;
  username: string;
  displayName: string;
  /** The profile picture, from `/avatars/{id}`. A new picture gets a new ID. */
  avatarId: string | null;
  /** Behind the initial while there is no picture, 1 to `AVATAR_COLORS`. */
  avatarColor: number;
  availability: Availability;
  /** Null when there is none or it expired. */
  customStatus: CustomStatus | null;
}

export interface CurrentUser extends User {
  isAdmin: boolean;
}

export interface Attachment {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  /** In pixels, and only set for images that have a thumbnail. */
  width: number | null;
  height: number | null;
}

/** An attachment that can be shown in place. */
export interface ImageAttachment extends Attachment {
  width: number;
  height: number;
}

export function isImage(attachment: Attachment): attachment is ImageAttachment {
  return attachment.width !== null && attachment.height !== null;
}

export interface DownloadLink {
  /** Relative to the server's address. */
  url: string;
  expiresAt: string;
}

export interface Message {
  id: string;
  conversationId: string;
  authorId: string;
  /** May be empty if there are attachments. */
  content: string;
  attachments: Attachment[];
  /** The message this one answers, or null if it answers none or that message was deleted. */
  replyTo: Reply | null;
  /** In the order they were added. */
  reactions: Reaction[];
  /** Set while the message is pinned to its conversation. */
  pin: Pin | null;
  createdAt: string;
  /** Time of the latest edit, or null if it was never edited. */
  editedAt: string | null;
  /** Set by the sender's client; echoed back so it can match its optimistic copy. */
  nonce?: string | null;
}

/** The message a reply answers, as the reply quotes it. */
export interface Reply {
  id: string;
  authorId: string;
  /** Only the start of longer text. */
  content: string;
  attachmentCount: number;
}

/** One user's emoji on a message. */
export interface Reaction {
  userId: string;
  emoji: string;
}

/** Who pinned a message to its conversation, and when. */
export interface Pin {
  userId: string;
  pinnedAt: string;
}

export interface Conversation {
  id: string;
  kind: "direct" | "group";
  name: string | null;
  /** The member who manages the group; null for direct conversations. */
  ownerId: string | null;
  /** The group's picture, from `/avatars/{id}`; null for direct conversations, which show the other member's. */
  avatarId: string | null;
  members: User[];
  lastMessage: Message | null;
  lastActivityAt: string;
  /** Messages from others that the signed-in user hasn't read. */
  unreadCount: number;
  /** The signed-in user gets no notifications for it, and its calls don't ring. */
  isMuted: boolean;
  /** The signed-in user removed it from their list. The next message shows it again. */
  isHidden: boolean;
}

export interface MessagePage {
  /** Oldest first. */
  messages: Message[];
  /** Who wrote them, wrote the messages they answer or pinned them, including users who are no longer members. */
  authors: User[];
  /** There are older messages. */
  hasMore: boolean;
  /** There are newer messages. */
  hasNewer: boolean;
}

/** An image sent in a conversation, with the message it came with. */
export interface GalleryImage {
  image: ImageAttachment;
  messageId: string;
  authorId: string;
  sentAt: string;
}

/** A page of a conversation's images, newest message first. It holds all images of its messages. */
export interface GalleryPage {
  images: GalleryImage[];
  /** Who sent them. */
  users: User[];
  /** There are older images: ask for those before the last one's message. */
  hasMore: boolean;
}

/** A conversation's pinned messages, most recently pinned first. */
export interface PinnedMessages {
  messages: Message[];
  /** Who wrote them, wrote the messages they answer or pinned them. */
  users: User[];
}

/** Messages that match a search, newest first. */
export interface SearchResults {
  messages: Message[];
  /** Who wrote them or the messages they answer. */
  users: User[];
  /** There are older matches: search again before the last one. */
  hasMore: boolean;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: CurrentUser;
}

export interface Invite {
  id: string;
  code: string;
  createdAt: string;
  expiresAt: string | null;
}

export interface ReadyData {
  user: CurrentUser;
  conversations: Conversation[];
  /** The running calls in these conversations. */
  calls: Call[];
  /** Includes the signed-in user. */
  onlineUserIds: string[];
  /** Everyone on the server, the signed-in user too, by display name. */
  users: User[];
  /** The users the signed-in user pinned. */
  pinnedUserIds: string[];
  /** The server's own emoji, by name. */
  emoji: CustomEmoji[];
  /** The soundboard, oldest first. */
  sounds: Sound[];
  /** Largest file the server accepts. */
  maxAttachmentBytes: number;
}

/** A running call. A conversation has at most one. */
export interface Call {
  id: string;
  conversationId: string;
  startedBy: string;
  startedAt: string;
  /** In the order they joined. */
  participantIds: string[];
  /** Participants who share a screen, in the order they started. */
  screenSharerIds: string[];
}

/** What it takes to join a call: LiveKit's address and a token for the conversation's room. */
export interface CallToken {
  url: string;
  token: string;
}

export interface CallParticipantData {
  /** Who joined or left. */
  userId: string;
  /** The call after that. */
  call: Call;
}

export interface CallEndedData {
  id: string;
  conversationId: string;
}

export interface PresenceData {
  userId: string;
  isOnline: boolean;
}

export interface PinData {
  userId: string;
  isPinned: boolean;
}

export interface MemberAddedData {
  conversationId: string;
  member: User;
}

export interface MemberRemovedData {
  conversationId: string;
  userId: string;
}

export interface MessageDeletedData {
  conversationId: string;
  id: string;
}

export interface ReactionData {
  conversationId: string;
  messageId: string;
  userId: string;
  emoji: string;
}

/** A message was pinned (with `pin`) or unpinned (without). */
export interface MessagePinData {
  conversationId: string;
  messageId: string;
  pin: Pin | null;
}

export interface TypingData {
  conversationId: string;
  userId: string;
}

/** An emoji of the server's own, written as `:name:`. Its picture is a GIF if animated, a WebP otherwise. */
export interface CustomEmoji {
  id: string;
  /** Lower-case letters, digits and underscores. */
  name: string;
  isAnimated: boolean;
  /** Null once that user is gone. */
  createdById: string | null;
  createdAt: string;
}

/** A sound of the soundboard, as 16-bit PCM WAV. */
export interface Sound {
  id: string;
  name: string;
  emoji: string | null;
  durationMs: number;
  createdById: string | null;
  createdAt: string;
}

export interface DeletedData {
  id: string;
}

export interface SoundPlayedData {
  conversationId: string;
  soundId: string;
  userId: string;
}
