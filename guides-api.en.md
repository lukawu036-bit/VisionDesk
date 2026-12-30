# VisionDesk 0.5.0 game guide integration

Create one UTF-8 JSON file per game. You can write a guide by hand or export one from a local tool. VisionDesk reads text and reference links. It never executes code from the guide or downloads a web page on its own.

## Add a guide

1. Select **Guide folder** in **Game guides**, or open `%LOCALAPPDATA%\VisionDesk\Guides` in File Explorer. Both language editions use this folder. Custom text keeps its original language.
2. Save the example below as `my-game.json`. Replace `MyGame` with the executable name shown in the **Details** tab of Task Manager.
3. Select **Reload**, then **Match active game** or **My Game**. With two side-by-side displays in Extend mode, turn on **Master** and **Game guides**, then switch to Gaming to see the card on the other screen.

```json
{
  "Id": "my-game",
  "Name": "My Game",
  "Processes": ["MyGame.exe", "MyGame-Win64-Shipping"],
  "Pages": [
    {
      "Title": "Before the mission",
      "Text": "Check your inventory space.\nRestock supplies.\nAgree on a meeting point."
    },
    {
      "Title": "If you get stuck",
      "Text": "Read the objective again.\nGo back to the last junction.\nCheck for a prompt you missed.",
      "Url": "https://steamcommunity.com/"
    }
  ]
}
```

## File format

Field names are case-sensitive. Include every listed field except the optional `Url`. Use double quotes and omit comments and extra fields. VisionDesk trims the ID, name, title and body and normalizes line endings to LF. These strings must contain text after trimming. Length limits count UTF-16 code units, so an emoji can count as more than one.

| Field | Type | Rules |
| --- | --- | --- |
| `Id` | String | 1–64 ASCII letters, digits, underscores or hyphens. Start with a letter or digit. IDs are normalized to lowercase. |
| `Name` | String | Game name, up to 48 characters on one line. |
| `Processes` | String array | Up to 32 filenames without paths. Each name can have up to 128 characters after removing the optional `.exe` suffix. Matching ignores case. Use an empty array for manual selection only. |
| `Pages` | Object array | 1–24 pages, displayed in array order. |
| `Title` | String | One line of up to 32 characters. |
| `Text` | String | Up to 160 characters and six lines. Use `\n` for a line break. Three or four short lines usually fit comfortably. |
| `Url` | Optional string | Omit it or use `""` for a page without a link. Otherwise, use an absolute HTTPS URL with a dotted DNS hostname and the default port 443. Credentials, IP addresses and loopback hosts are rejected. The URL must fit within 2,048 characters both before and after encoding. Opening a link requires a click on the card. |

Each file must be at most 64 KiB. VisionDesk reads at most 128 top-level JSON files per folder. It skips nested folders, network drives, shared paths and reparse points. Missing folders count as empty. A malformed file is skipped without blocking the other guides.

## Updates and overrides

While a guide card is open in Gaming mode, VisionDesk watches the local custom folder for added, changed, renamed or removed JSON files. It groups events and waits at least 2.5 seconds between automatic reloads. Closing the guide, leaving Gaming mode or switching Master off stops the watcher. Choose **Reload** if changes do not appear.

For a live guide, publish a complete file when the objective or scene changes. Keep a fixed `Id` with a single page to display the latest tip. If a saved page position no longer exists, the card falls back to the first page. Updates only change card content and links. They never open a link.

The built-in `guides` folder sits beside the executable. To replace a guide, copy a built-in file such as `stardew.json` to the custom folder and keep its `Id`. The replacement takes over the entire guide, including its process names, for both language editions. Delete the custom copy and reload to restore the installed edition's original.

VisionDesk reads the built-in folder first and the custom folder second, sorting filenames within each folder. If different IDs claim the same process name, the last matching guide wins. The other remains available for manual selection. Avoid sharing process names across guides. The fallback ID is `general`.

Keep IDs and page order stable so saved positions remain meaningful. Write to a temporary file with a `.tmp` extension in the same folder, close it, then atomically replace the destination `.json`. Use the game executable itself to avoid matching a browser or shared launcher.

## C# providers

The source tree exposes `IGameGuideProvider`, `GameGuide` and `GuidePage` in `src/GuideCatalog.cs`. The built-in `GuideCatalog(builtinDir, userDir)` reads both directories at construction. You can implement the same interface for a new provider compiled into VisionDesk.

| Member | Behavior |
| --- | --- |
| `GameGuide[] All` | Lists the general guide first, followed by the others in display-name order. |
| `int Errors` | Counts parsing, access and directory-limit errors during the last load. |
| `void Reload()` | Rereads the directories and rebuilds the process and ID indexes. |
| `GameGuide Find(string exeName)` | Matches an executable such as `StardewModdingAPI.exe`. Returns `null` if unmatched. |
| `GameGuide ById(string id)` | Looks up an ID without regard to case. Returns `null` if unmatched. |

Read and reload the catalog on the same thread. After a refresh, fetch current objects by ID. VisionDesk does not load DLLs or scripts from guide folders. JSON alone is sufficient for adding or updating written guides.
