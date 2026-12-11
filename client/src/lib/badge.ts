// The number of unread messages on the app's icon: a badge on the macOS Dock icon, and on Windows a small icon drawn
// here over the one in the taskbar, which can't show a number by itself.
import { isTauri } from "@tauri-apps/api/core";
import { Image } from "@tauri-apps/api/image";
import { getCurrentWindow } from "@tauri-apps/api/window";

const isWindows = /windows/i.test(navigator.userAgent);
/** Windows shows overlay icons at 16 px, or larger on screens that are scaled up. */
const OVERLAY_SIZE = 32;

let shown = 0;
/** Changes are applied one after another, so a slow one can't overwrite a newer count. */
let queue = Promise.resolve();

export function showUnreadCount(count: number) {
  if (!isTauri() || count === shown) return;
  shown = count;
  queue = queue.then(() => apply(count)).catch((e: unknown) => console.warn("[badge] could not show the unread count", e));
}

async function apply(count: number) {
  const appWindow = getCurrentWindow();
  if (!isWindows) return appWindow.setBadgeCount(count > 0 ? count : undefined);
  if (count === 0) return appWindow.setOverlayIcon(undefined);
  const image = await Image.new(drawOverlay(count > 9 ? "9+" : String(count)), OVERLAY_SIZE, OVERLAY_SIZE);
  try {
    await appWindow.setOverlayIcon(image);
  } finally {
    await image.close();
  }
}

/** RGBA pixels: the count on a circle, in the colours of the badges in the sidebar. */
function drawOverlay(text: string): Uint8Array {
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = OVERLAY_SIZE;
  const context = canvas.getContext("2d");
  if (!context) throw new Error("no 2D canvas");
  const style = getComputedStyle(document.documentElement);
  const half = OVERLAY_SIZE / 2;

  context.fillStyle = style.getPropertyValue("--accent");
  context.beginPath();
  context.arc(half, half, half, 0, 2 * Math.PI);
  context.fill();

  context.fillStyle = style.getPropertyValue("--on-accent");
  context.font = `600 ${text.length > 1 ? 16 : 20}px ${style.getPropertyValue("--font-sans")}`;
  context.textAlign = "center";
  context.textBaseline = "middle";
  context.fillText(text, half, half + 1);

  return new Uint8Array(context.getImageData(0, 0, OVERLAY_SIZE, OVERLAY_SIZE).data.buffer);
}
