# Music Catalog Studio
Initial Windows catalog application. Multiple folders, read-only incremental scan, SQLite, exact SHA-256 duplicates, groups, custom collections, tags/favorites, text/CSV/JSON export, backup/restore and GitHub update checker with checksum. Embedded metadata and MusicBrainz candidate lookup; no automatic discography matching yet. Runtime validation required. Advanced metadata correction, XLSX/PDF, visual similarity or fingerprinting are future work.

### v1.0.1
Explicit media-specific table columns, collection preview, theme styling, live scan counters; music has formatted duration, embedded artwork and native Windows playback with seek/volume. Codec availability depends on Windows. Runtime testing required.

### v1.0.2
Explicit selected, hover and normal tab/list backgrounds and text, matched selected table-cell foregrounds, darker accent buttons for contrast. Retains all data and scan/playback behavior. Requires Windows visual acceptance testing.

### v1.1.0
MusicBrainz artist identity and standard album group comparison, exact official edition track checks, missing titles, progress bars, confirmed catalog-only metadata updates. Manual artist/release selection is required; unknown or unmatched entries are not proof of missing files. Rate limited. No audio tag writes.

### v1.2.0
MusicBrainz retry/backoff, seven-day cache with stale fallback notice, bulk artist and album checks, persisted results, explicit unknowns for ambiguous editions. No changes to audio tags.

### v1.3.0
Automatic provider routing: Discogs (optional session token), iTunes (US storefront), MusicBrainz. Provider-specific IDs, bounded retries/cooldowns, connection tests. Discogs release groups may include non-album types; iTunes is a bounded storefront listing, not an exhaustive artist discography. No Discogs credentials are saved. Discogs data attribution: https://www.discogs.com/ . This application is not affiliated with Discogs. TheAudioDB is not included in this release.

### v1.3.1
Embedded approved Windows application, window and installer artwork.

### v1.4.0
Offline searchable Help Center with contextual F1, direct tab navigation, related topics and persistent setup checklist. Existing provider settings unchanged.

### v1.4.1
Readable Windows-style File, View and Help menus with export, backup, restore, exit, tab shortcuts, theme toggle and Help Center access.
