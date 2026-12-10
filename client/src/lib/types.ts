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
  /** Set by the sender's client; echoed back so it can match its optimistic copy. */
  nonce?: string | null;
}

export interface Conversation {
  id: string;
  kind: "direct" | "group";
  name: string | null;
  members: User[];
  lastMessage: Message | null;
  lastActivityAt: string;
}

export interface MessagePage {
  /** Oldest first. */
  messages: Message[];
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
