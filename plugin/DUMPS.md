# Layout dumps (plugin 0.7.29+)

Any role can get a full layout dump of an element on screen. Ask Data, or (Gate) write the request file directly.

1. With FM running, write `<FM>\backup\BepInEx\outlier-probe\dump-requests.txt`, one request per line:

   ```
   <id> <selector> [up=N] [all]
   ```

   | selector | finds |
   |---|---|
   | `#Name` | first shown element with that name |
   | `.class` | first shown element with that class |
   | `Type` | first shown element of that type, e.g. `FMSpiderChart`, `StreamedTable` |
   | `text:Words_With_Underscores` | first shown text element whose text (link/rich-text tags stripped, any case) is that text, else contains it (4+ characters) |
   | `pointer` | the element under the mouse when the file is read (keep the mouse still ~2 s) |

   `up=N` dumps from the match's Nth ancestor; `all` dumps every shown match (up to 6). Front-most panel first, so a
   pop-up wins over the screen under it. Lines starting `#` are ignored. A request waits until its element is on
   screen; each id runs once per FM session (use a new id to repeat).
2. Within ~2 s the plugin writes `outlier-probe\dumps\<id>.txt` and logs `dump: <id> written ...`.
3. Gate copies the file to `Fm Skin/workflow/dumps/` and links it in the ask.

Each element line: type, `#name`, `.classes`, world rect and layout rect, display/position, resolved width/height,
min/max, flex settings, margins, padding, borders (widths and colours), radius, background, text (size, weight, colour,
alignment, wrap), `pick ignore`, child count, and `inline{...}`: the style properties set inline, which beat any USS.
The ancestor chain from the panel root comes first, then the whole subtree (no depth limit; 6000 elements / 2 MB cap).

Example:

```
hovercard-strip #olr-hover-data up=1
kf-icon #olr-player-icon up=2 all
under-mouse pointer up=2
```
- Requests are read once the file content has been stable for 1.5 s (content compared, not the timestamp).
