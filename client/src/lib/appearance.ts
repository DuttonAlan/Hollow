// Applies the chosen appearance as data-appearance on <html>, which picks the colors in styles/appearances.css.
import type { Appearance } from "#lib/settings.svelte.ts";

const prefersLight = window.matchMedia("(prefers-color-scheme: light)");

/** Applies it now and, for "system", whenever the system switches. Returns a function that stops following. */
export function applyAppearance(appearance: Appearance): () => void {
  const apply = () => {
    const light = appearance === "light" || (appearance === "system" && prefersLight.matches);
    document.documentElement.dataset.appearance = light ? "light" : "dark";
  };
  apply();
  if (appearance !== "system") return () => {};
  prefersLight.addEventListener("change", apply);
  return () => prefersLight.removeEventListener("change", apply);
}
