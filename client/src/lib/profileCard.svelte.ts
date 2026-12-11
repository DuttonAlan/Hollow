// Whose profile card is open, and next to what. The card itself is ProfileCard.svelte in the app's layout.

class ProfileCard {
  userId: string | null = $state(null);
  /** Where the click came from, in window coordinates. */
  anchor: DOMRect | null = $state(null);

  /** Opens the card next to the element that was clicked, or the given one inside it. */
  open(userId: string, e: Event, element = e.currentTarget as Element) {
    this.anchor = element.getBoundingClientRect();
    this.userId = userId;
  }

  close() {
    this.userId = null;
  }
}

export const profileCard = new ProfileCard();
