<script lang="ts" module>
  // 24×24 stroke icons.
  export const icons = {
    chat: ["M4 5h16v11H9l-5 4z"],
    plus: ["M12 5v14M5 12h14"],
    call: ["M5 4h4l2 5-3 2a11 11 0 0 0 5 5l2-3 5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2"],
    settings: ["M4 7h10M18 7h2M4 17h4M12 17h8", "M18 7a2 2 0 1 0-4 0 2 2 0 0 0 4 0M12 17a2 2 0 1 0-4 0 2 2 0 0 0 4 0"],
    search: ["M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14", "M20 20l-4-4"],
    close: ["M6 6l12 12M18 6L6 18"],
    send: ["M5 12h14M13 6l6 6-6 6"],
    copy: ["M9 9h11v11H9z", "M5 15H4V4h11v1"],
    edit: ["M4 20l1-5L16 4l4 4L9 19z", "M13 7l4 4"],
    leave: ["M10 4H5v16h5", "M10 12h10M16 8l4 4-4 4"],
    check: ["M5 12l5 5 9-10"],
    more: ["M5 12h.01M12 12h.01M19 12h.01"],
    members: ["M9 4.5a3.5 3.5 0 1 0 0 7 3.5 3.5 0 0 0 0-7", "M2.5 20a6.5 6.5 0 0 1 13 0M16 4.5a3.5 3.5 0 0 1 0 7M18 14a6 6 0 0 1 3.5 6"],
    attach: ["M20 11l-8 8a5 5 0 0 1-7-7l8-8a3.5 3.5 0 0 1 5 5l-8 8a2 2 0 0 1-3-3l7-7"],
    file: ["M6 3h8l5 5v13H6z", "M14 3v5h5"],
    download: ["M12 4v11M7 10l5 5 5-5", "M5 20h14"],
    mic: ["M12 3a3 3 0 0 0-3 3v5a3 3 0 0 0 6 0V6a3 3 0 0 0-3-3", "M5 11a7 7 0 0 0 14 0M12 18v3"],
    micOff: ["M9 9v2a3 3 0 0 0 4.5 2.6M15 11V6a3 3 0 0 0-5.7-1.3", "M5 11a7 7 0 0 0 10.6 6M19 11a7 7 0 0 1-.8 3.2M12 18v3M4 4l16 16"],
    hangUp: ["M3 15c5-5 13-5 18 0l-2 3-4-2v-3a10 10 0 0 0-6 0v3l-4 2z"],
    speaker: ["M11 5L6 9H3v6h3l5 4z", "M15.5 8.5a5 5 0 0 1 0 7M18.5 5.5a9 9 0 0 1 0 13"],
    collapse: ["M6 15l6-6 6 6"],
    screen: ["M5 4h14a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2", "M8 21h8M12 17v4"],
    screenOff: ["M8 4h11a2 2 0 0 1 2 2v9a2 2 0 0 1-.6 1.4M17 17H5a2 2 0 0 1-2-2V6a2 2 0 0 1 1-1.7", "M8 21h8M12 17v4M4 4l16 16"],
    fullscreen: ["M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5"],
    exitFullscreen: ["M9 4v5H4M20 9h-5V4M15 20v-5h5M4 15h5v5"],
    popOut: ["M11 19H5a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v4", "M14 14h7v5h-7z"],
    bell: ["M6 10a6 6 0 0 1 12 0c0 5 2 6 2 7H4c0-1 2-2 2-7", "M10 20.5a2 2 0 0 0 4 0"],
    bellOff: ["M8.5 5.1A6 6 0 0 1 18 10c0 1.4.2 2.5.4 3.4M6.2 8.5A6 6 0 0 0 6 10c0 5-2 6-2 7h13", "M10 20.5a2 2 0 0 0 4 0M4 4l16 16"],
    power: ["M12 3v8", "M7 6.3a7.5 7.5 0 1 0 10 0"],
    home: ["M4 11l8-7 8 7v9h-5v-6H9v6H4z"],
    person: ["M12 4a4 4 0 1 0 0 8 4 4 0 0 0 0-8", "M4 20a8 8 0 0 1 16 0"],
    appearance: ["M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16", "M12 4a8 8 0 0 1 0 16z"],
    invite: ["M4 8h16v12H4z", "M4 8l8 6 8-6M8 4h8"],
    server: ["M6 4h12a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2", "M6 13h12a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2", "M8 7.5h.01M8 16.5h.01"],
    star: ["M12 3.5l2.6 5.3 5.9.9-4.3 4.1 1 5.8L12 16.8l-5.2 2.8 1-5.8-4.3-4.1 5.9-.9z"],
    trash: ["M4 7h16M10 11v6M14 11v6", "M6 7l1 13h10l1-13M9 7V4h6v3"],
    reply: ["M9 5L4 10l5 5", "M4 10h10a6 6 0 0 1 6 6v3"],
    pin: ["M9 3h6M10 3v6l-3 4v2h10v-2l-3-4V3", "M12 15v6"],
    image: ["M4 5h16v14H4z", "M4 16l5-5 4 4 2-2 5 5", "M15 9h.01"],
    back: ["M15 5l-7 7 7 7"],
    forward: ["M9 5l7 7-7 7"],
    music: ["M9 18V5l11-2v13", "M6 15a3 3 0 1 0 0 6 3 3 0 0 0 0-6M17 13a3 3 0 1 0 0 6 3 3 0 0 0 0-6"],
    emoji: ["M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18", "M8.5 14a4 4 0 0 0 7 0", "M9 9.5h.01M15 9.5h.01"],
  } as const;

  export type IconName = keyof typeof icons;
</script>

<script lang="ts">
  let { name, size = 20 }: { name: IconName; size?: number } = $props();
</script>

<svg viewBox="0 0 24 24" width={size} height={size} aria-hidden="true">
  {#each icons[name] as d (d)}<path {d} />{/each}
</svg>

<style>
  svg {
    flex-shrink: 0;
    fill: none;
    stroke: currentColor;
    stroke-width: 2;
    stroke-linecap: round;
    stroke-linejoin: round;
  }
</style>
