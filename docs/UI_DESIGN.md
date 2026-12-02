# UzImlo UI design (v1.1.0)

Scope: look, feel and ease of use of the desktop application. No change to the checker, the lexicon
or the orthography data. Brief: `.agent/UI_BRIEF.md` (2026-12-02).

## 1. Audit of v1.0.0

Every screen was rendered by `UiGalleryTests` (49 pictures: 7 language × theme variants); a selection
is kept in [screenshots/before/](screenshots/before/).

| # | Finding | Severity |
|---|---|---|
| A1 | **Dark theme is unusable.** Colours are hard-coded (`#F3F4F6`, `White`, `#4B5563` …): with a dark OS theme the menu turns black while the editor stays white and the editor text, panel titles and status bar become unreadable. The theme is pinned to Light to hide this. | high |
| A2 | **No command bar.** Every action is two clicks deep in the menu; transliteration, the product's most used command after checking, has no visible control. | high |
| A3 | **Dialog buttons are clipped** (dictionary, exceptions: the last button runs out of the window) and dialogs have no hierarchy: no primary button, grey-on-grey lists, inconsistent padding. | high |
| A4 | **The editor is a bare text box**: 12 px padding, lines as long as the window, no placeholder in an empty document, zoom changes the saved font size and is not shown anywhere. | medium |
| A5 | **Status bar is flat text.** The error count is not clickable, messages ("Saved…") are overwritten by the next check after 250 ms, the script indicator looks like a label. | medium |
| A6 | **Panels**: cannot be collapsed, widths are not remembered, the error list cannot be used from the keyboard (selection jumps away and resets), a "×" letter is the close button. | medium |
| A7 | **Context menu**: plain list; opened from the keyboard it appears at the mouse position, not at the word. | medium |
| A8 | **Accessibility**: icon-less UI helps, but there are no automation names on the editor and lists, and secondary text `#6B7280` on `#F3F4F6` is 4.4:1 (below AA). | medium |
| A9 | **Identity**: the 16 px icon is a blur (one drawing scaled down); the window uses a PNG, not the multi-size icon. | low |
| A10 | Find/replace panel tooltips are English in every interface language. | low |

## 2. Principles

1. **The text comes first.** Chrome is quiet and neutral; colour is reserved for the accent and for
   the three kinds of marks in the text.
2. **Native to Windows 10/11.** Fluent theme, Segoe UI, system title bar, OS light/dark by default,
   Mica where the OS offers it. Nothing custom where a system control does the job.
3. **One click for frequent actions, the menu for everything.** The menu stays complete; the command
   bar repeats the frequent commands with icons and tooltips that show the shortcut.
4. **Everything by keyboard.** Each control is reachable, focus is always visible, F6 moves between
   editor and panels.
5. **Tokens, not literals.** Every colour, size and radius is a named resource with a light and a
   dark value; a test checks contrast for each text/background pair.

## 3. Design system

Resources live in `src/UzImlo.App/Styles/` (`Theme.axaml` tokens, `Icons.axaml` geometry,
`Controls.axaml` styles).

### Colour tokens

Each token is a brush resource named `Uz.<Token>Brush`.

| Token | Light | Dark | Use |
|---|---|---|---|
| `Uz.Chrome` | `#F3F4F6` | `#202124` | window, command bar, status bar (transparent over Mica) |
| `Uz.Surface` | `#FFFFFF` | `#17181A` | editor page, dialog body, inputs |
| `Uz.Panel` | `#FAFAFB` | `#1C1D20` | side panels, dialog footer |
| `Uz.Card` | `#FFFFFF` | `#26282C` | cards in panels, list rows on hover |
| `Uz.Border` | `#E1E4E8` | `#34373C` | hairlines, dividers |
| `Uz.Text` | `#1B1F24` | `#ECEDEF` | primary text |
| `Uz.TextSecondary` | `#57606A` | `#A9AFB8` | captions, counters, hints |
| `Uz.Accent` | `#1D4ED8` | `#8AB4FF` | primary buttons, links, stem of a word, active script |
| `Uz.AccentSubtle` | `#E8EEFC` | `#1E2A44` | selected segment, stem chip |
| `Uz.Error` | `#C42B1C` | `#FF8A80` | error text, error badge |
| `Uz.ErrorSubtle` | `#FDECEA` | `#3A1F1D` | error badge background |
| `Uz.AccentFill` | `#1D4ED8` | `#2F6BEA` | primary button background (white text) |
| `Uz.Success` | `#0F7B3F` | `#6CCB8B` | "no errors" state |
| `Uz.MarkSpelling` | `#D92D20` | `#FF6B5E` | wavy underline: spelling |
| `Uz.MarkHomoglyph` | `#8E44AD` | `#C792EA` | wavy underline: mixed-script letters |
| `Uz.MarkNotice` | `#1C71D8` | `#62A8FF` | wavy underline: apostrophes, old alphabet |

Text pairs meet WCAG AA (≥ 4.5:1), marks and icons ≥ 3:1 (`DesignSystemTests`).

### Type, spacing, shape

- UI font: the system interface font (Segoe UI on Windows). No font is bundled.
- Type scale: caption 12 · body 14 · subtitle 16 semibold · title 20 semibold. Editor default
  Segoe UI 16 px, zoom 50–300 % in 10 % steps (zoom no longer changes the saved font size).
- Spacing on a 4 px grid: 4 · 8 · 12 · 16 · 24. Dialog padding 24, panel padding 12.
- Corner radius 4 (controls), 8 (cards, popups, dialogs' inner blocks).
- States: hover and pressed use the Fluent subtle fills; focus is the Fluent two-ring adorner;
  disabled is 40 % opacity of the icon/text.

### Icons

[Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) (Microsoft, MIT),
20 px "regular", embedded as vector geometry (`Icons.axaml`, generated by
`tools/icon/make_icons_axaml.py`): crisp at every DPI, no icon font needed on Windows 10.

## 4. Layout

```
┌ title bar (system) ──────────────────────────────────────────────────────┐
│ Fayl  Tahrir  Imlo  Alifbo  Xizmat  Koʻrinish  Yordam                    │
│ ⊕ 📂 💾 🖶 │ ↶ ↷ │ ✓ Tekshirish ↓ │ [Kirill|Lotin|Yangi lotin] │ 🔍   Izoh ☰ ⚙ │
├───────────────────────────────────────────────────┬──────────────────────┤
│                                                   │ Xatolar  4        ⌃ ✕ │
│        text column (max ≈ 44 em, centred)         │  kitb            ×2  │
│                                                   ├──────────────────────┤
│                                                   │ Izoh              ⌃ ✕ │
│                                                   │  [kitob][lar][imiz]  │
├───────────────────────────────────────────────────┴──────────────────────┤
│ ● Xatolar: 4   Saqlandi: a.txt      Lotin + Kirill │ Soʻzlar: 20 │ 4:3 │ − 100 % + │
└──────────────────────────────────────────────────────────────────────────┘
```

- **Command bar**: file (new, open, save, print) · undo/redo · check, next error · script switch
  (segmented: the document's script is highlighted, a click converts the text or the selection) ·
  find · right side: Izoh, error list, settings. Below 800 px the script switch becomes a
  drop-down and Print hides; labels on "Check" and "Izoh" appear from 1040 px.
- **Editor**: text column capped at about 44 em and centred, 28 px minimum margin, placeholder in an
  empty document, Ctrl+wheel / Ctrl+plus / Ctrl+minus / Ctrl+0 zoom.
- **Status bar**: error badge (click opens and focuses the error list), transient message (5 s),
  script (click: convert menu), words, position, zoom control.
- **Panels**: one resizable right column; error list above Izoh with a draggable divider; each has
  a header with collapse and close; width, collapsed state and visibility are remembered.
  Error list: Up/Down shows the occurrence, Enter moves to the editor, the context-menu key offers
  the same suggestions as in the text. Izoh: the word split into chips (stem + suffixes), dictionary
  form, gloss, one row per suffix.
- **Find and replace**: the editor's own panel, restyled with the tokens and translated
  (`SearchPanelLocalizer`).
- **Suggestions menu**: suggestions first (semibold), then replace all, ignore, add to dictionary,
  Izoh, clipboard; icons; opened by keyboard (Shift+F10, Menu key or Ctrl+.) it appears under the
  word with the first suggestion selected.
- **Dialogs**: one frame for all (`Dialogs.Frame`): title 20 px inside the window, body on
  `Uz.Surface`, footer on `Uz.Panel` with the primary button (accent) on the right; Enter = primary,
  Esc = cancel; list actions sit under the list they act on, so no button is ever clipped.

## 5. Decisions

| Decision | Why |
|---|---|
| Keep the menu bar and add a command bar (no ribbon, no hamburger) | Classic layout is what Windows users of a text tool expect; the menu keeps every feature discoverable and all shortcuts visible. |
| System title bar, not a custom one | Snap layouts, RTL-safe buttons, high contrast and accessibility come free; a custom title bar is where Avalonia apps most often feel non-native. |
| Mica only behind the chrome, opt-in by capability | The editor must stay an opaque, calm surface. If the OS reports no Mica (Windows 10, remote sessions), the chrome uses the solid `Uz.Chrome`. |
| Theme: follow the OS, override in Settings | Brief; stored as `theme: system / light / dark`. |
| Zoom separated from font size | A zoom percentage is what the status bar shows; the chosen font size stays what the user set. |
| Vector icons from one family instead of Segoe Fluent Icons font | The font does not exist on Windows 10 and on the Linux CI. |
| Error-list selection is kept while the list has keyboard focus | Needed for arrow-key navigation; with the mouse the old behaviour (every click = next occurrence) is unchanged. |

## 6. Verification

- Headless UI tests for each new behaviour (theme, zoom, command bar, status bar, panels, keyboard
  navigation, suggestions menu, dialogs, automation names, contrast, minimum window size).
- Gallery screenshots before/after in `docs/screenshots/`.
- Windows: CI smoke test (install, self-test, cold start) plus a real screenshot of the running
  program from the Windows runner (`screenshots/v1.1-windows-light.png`, `-dark.png`); start-up,
  memory and typing figures compared with v1.0.0 in `docs/PROGRESS.md` (M8 entry).
