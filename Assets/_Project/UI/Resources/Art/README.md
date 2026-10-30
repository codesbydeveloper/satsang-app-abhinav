# Artwork slots (Om)

Drop a transparent PNG here named after the slot (for example `logo.png`). The app shows it instead of the vector
placeholder; no code change is needed. Sizes, formats and the full list: CLAUDE.md, section "Design & Motion",
"Artwork from Om". Import settings are applied automatically (Editor/ArtImportSettings.cs).

Small slots: add `<key>-small.png` (128 px, used up to 40 dp) and `<key>-tiny.png` (64 px, up to 20 dp) for an icon
that also appears at 16–28 dp; ArtLibrary picks the copy by the slot size (the textures have no mipmaps).
The final logo (client, 30 Oct 2026): `logo.png` 1024, the layered Spark, transparent and trimmed. Large slots
only (Splash, Language, Welcome, Congratulations, Sparks reward, empty states). It does not fall back to the
simple Spark. Small icons keep `spark.png` 512, `spark-small.png` 128 (≤ 40 dp) and `spark-tiny.png` 64 (≤ 20 dp).
