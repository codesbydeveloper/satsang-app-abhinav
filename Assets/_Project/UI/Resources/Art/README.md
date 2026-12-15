# Artwork slots (Om)

Drop a transparent PNG here named after the slot (for example `logo.png`). The app shows it instead of the vector
placeholder; no code change is needed. Sizes, formats and the full list: CLAUDE.md, section "Design & Motion",
"Artwork from Om". Import settings are applied automatically (Editor/ArtImportSettings.cs).

Small slots: add `<key>-small.png` (128 px, used up to 40 dp) and `<key>-tiny.png` (64 px, up to 20 dp) for an icon
that also appears at 16–28 dp; ArtLibrary picks the copy by the slot size (the textures have no mipmaps).
The final logo (client, 30 Oct 2026): `logo.png` 1024, the layered Spark, transparent and trimmed. Large slots
only (Splash, Language, Welcome, Congratulations, Sparks reward, empty states). It does not fall back to the
simple Spark. Small icons keep `spark.png` 512, `spark-small.png` 128 (≤ 40 dp) and `spark-tiny.png` 64 (≤ 20 dp).

Dress Up (redesign 5 Dec 2026, contract mockups `docs/dressup-mockup-*.png`): optional client pictures in `dressup/`,
each replacing the drawn placeholder when present (`Core/DressUpDesign.cs`, `UI/DressUp/DressUpArt.cs`):
`dressup/stage_bg.png` (the temple arch behind the idol, portrait, about 1080 × 1600, opaque, shown with "cover"),
`dressup/card_thakorji.png` / `dressup/card_krishna.png` (the picture on the Shringar cards, about 3 : 4, rounded
corners are added by the app), `dressup/icons/<category>.png` (category buttons, 256 × 256 transparent: upper_wear,
lower_wear, shoes, earrings, bracelets, headwear, accessories, flute, backgrounds, special_effects).

The dressing screen with the client's pictures (15 Dec 2026, `DressingPage`; Thakorji is there, Krishna later needs only the
same names): `dressup/<idol>_page_bg.png` (full-page background, portrait, opaque, shown with "cover") and
`dressup/<idol>_cat_<category>.png` (square, name + frame drawn in it, transparent corners; Backgrounds and Special Effects
with a lock). The background switches the look on; a missing category picture keeps the drawn button.
