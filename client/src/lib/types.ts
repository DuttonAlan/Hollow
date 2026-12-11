// Shapes of the server's JSON. See docs/reference/protocol.md.

export interface User {
  id: string;
  username: string;
  displayName: string;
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
  createdAt: string;
  /** Time of the latest edit, or null if it was never edited. */
  editedAt: string | null;
  /** Set by the sender's client; echoed back so it can match its optimistic copy. */
  nonce?: string | null;
}

export interface Conversation {
  id: string;
  kind: "direct" | "group";
  name: string | null;
  /** The member who manages the group; null for direct conversations. */
  ownerId: string | null;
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
  /** Who wrote them, including users who are no longer members. */
  authors: User[];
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
