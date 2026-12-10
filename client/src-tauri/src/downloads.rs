//! Files saved from a chat. The webview downloads them to the user's Downloads folder, adding a number to names that
//! are taken. The page can't follow that by itself, so it gets a `download` event for each step.

use serde::Serialize;
use tauri::{Emitter, Webview, webview::DownloadEvent};

#[derive(Clone, Serialize)]
struct DownloadUpdate<'a> {
    url: &'a str,
    state: &'static str,
}

/// Returns whether the download may start.
pub fn handle(webview: &Webview, event: &DownloadEvent<'_>) -> bool {
    let (url, state) = match event {
        DownloadEvent::Requested { url, .. } => (url, "started"),
        DownloadEvent::Finished {
            url, success: true, ..
        } => (url, "saved"),
        DownloadEvent::Finished { url, .. } => (url, "failed"),
        _ => return true,
    };
    let update = DownloadUpdate {
        url: url.as_str(),
        state,
    };
    if let Err(e) = webview.emit("download", update) {
        eprintln!("could not report a download to the page: {e}");
    }
    true
}
