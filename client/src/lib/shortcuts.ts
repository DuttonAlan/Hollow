export const isMac = /mac/i.test(navigator.userAgent);

/** Mutes and unmutes the microphone while Hollow has the focus. */
export const MUTE_SHORTCUT = isMac ? "⌘⇧M" : "Ctrl+Shift+M";

export function isMuteShortcut(e: KeyboardEvent): boolean {
  const modifier = isMac ? e.metaKey && !e.ctrlKey : e.ctrlKey && !e.metaKey;
  return e.code === "KeyM" && modifier && e.shiftKey && !e.altKey;
}

/** Opens the search beside the conversation. */
export const SEARCH_SHORTCUT = isMac ? "⌘F" : "Ctrl+F";

export function isSearchShortcut(e: KeyboardEvent): boolean {
  const modifier = isMac ? e.metaKey && !e.ctrlKey : e.ctrlKey && !e.metaKey;
  return e.code === "KeyF" && modifier && !e.shiftKey && !e.altKey;
}
