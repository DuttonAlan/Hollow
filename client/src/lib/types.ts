// Shapes of the server's JSON. See docs/reference/protocol.md.

export interface User {
  id: string;
  username: string;
  displayName: string;
}

export interface CurrentUser extends User {
  isAdmin: boolean;
}

export interface Message {
  id: string;
  conversationId: string;
  authorId: string;
  content: string;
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
