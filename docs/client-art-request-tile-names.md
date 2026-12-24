# Art request: tile pictures without the drawn name

For: Om Chevli (design) and Loyadham. Date: 24 Dec 2026.

## Why

On the Dress Up pages, the name on each tile is drawn inside the picture:

- the four "coming soon" tiles on the first Dress Up page: 10-Second Shorts, Abhishek, Dhyan, Aarti
- the nine category tiles on the Thakorji Shangar screen: Upper Wear, Lower Wear, Headwear, Shoes, Earrings, Bracelets, Accessories, Backgrounds, Special Effects

On a phone these tiles are small: about 90 dp for the coming-soon tiles and about 74 dp (66 dp on small phones) for the category tiles. So the drawn name ends up only about 11 dp and 7 dp tall, which is too small to read. It is also always in English, even when the app is in Gujarati.

The app can draw the name itself: bigger, in English or Gujarati, and taken from the Admin Panel's category names. It only needs the same pictures **without the name**.

## What we need

One copy of each picture, with these rules:

1. **Same size, frame, colours and lock** as the current picture. The only change: no name, and the icon fits in the top part.
2. **Keep the bottom strip empty**, inside the frame, plain background colour, nothing drawn there. The app writes the name in this strip.
   - Coming-soon tiles: the **bottom 45 %** of the picture height. The lowest 10 % is the frame/margin, so the empty strip runs from 45 % to 90 % of the height.
   - Category tiles: the **bottom 38 %** of the picture height. The lowest 4 % is the frame, so the empty strip runs from 58 % to 96 %.
   - The icon (and the lock) must stay above that strip.
3. **File name** = the current name + `_plain`, as PNG with transparency:

| Current picture | New picture |
|---|---|
| `shringar_soon_shorts.png` | `shringar_soon_shorts_plain.png` |
| `shringar_soon_abhishek.png` | `shringar_soon_abhishek_plain.png` |
| `shringar_soon_dhyan.png` | `shringar_soon_dhyan_plain.png` |
| `shringar_soon_aarti.png` | `shringar_soon_aarti_plain.png` |
| `thakorji_cat_upper_wear.png` | `thakorji_cat_upper_wear_plain.png` |
| `thakorji_cat_lower_wear.png` | `thakorji_cat_lower_wear_plain.png` |
| `thakorji_cat_headwear.png` | `thakorji_cat_headwear_plain.png` |
| `thakorji_cat_shoes.png` | `thakorji_cat_shoes_plain.png` |
| `thakorji_cat_earrings.png` | `thakorji_cat_earrings_plain.png` |
| `thakorji_cat_bracelets.png` | `thakorji_cat_bracelets_plain.png` |
| `thakorji_cat_accessories.png` | `thakorji_cat_accessories_plain.png` |
| `thakorji_cat_backgrounds.png` | `thakorji_cat_backgrounds_plain.png` |
| `thakorji_cat_special_effects.png` | `thakorji_cat_special_effects_plain.png` |

## What the app does with them

The developer copies the files into `Assets/_Project/UI/Resources/Art/dressup/`, and no other change is needed:

- **Coming-soon tiles:** the name is shown at 14 dp (the app's normal small text) on one or two lines, in cream, in the app language.
- **Category tiles:** the name is shown at 11 dp, going down to 8.5 dp only for a long name. It is on one or two lines, in deep maroon, in the app language. The tiles keep their size.

A tile whose `_plain` copy is missing keeps its current picture, so the pictures can arrive one by one.
