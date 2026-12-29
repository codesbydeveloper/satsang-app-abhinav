# Gujarati text review

`gujarati-review.csv` lists the Gujarati texts of the Satsang Spark app that still need Loyadham's review (made on 29 Dec 2026).

## For the reviewer

**Open the file**

- Google Sheets: File → Import → Upload, and **untick "Convert text to numbers, dates and formulas"**.
- Excel: open the file. When you are done, save it as an Excel workbook (`.xlsx`) or as "CSV UTF-8".

**Fill in one column only: "Client's correction"**

| What you think of the text | What to write in "Client's correction" |
|---|---|
| It is correct | Leave it empty |
| It should change | The complete new Gujarati text, not only the changed word |
| You have a question | `?` and then your question |

Please do not change the other columns, above all **Key**: it tells us which text in the app the row belongs to. You may sort or filter the rows.

**Good to know**

- Keep `{0}`, `{1}` and `{2}` in your text. The app puts a number or a name there. You may move them: `+{0} Sparks` is shown as "+25 Sparks".
- Keep signs such as `+`, `•` and `%`, and line breaks.
- A `'` at the very start of a text only stops the spreadsheet from reading `+` as a formula. It is not shown in the app. If your own text starts with `+`, type `'` first.
- Buttons and labels have little room, so please keep them about as short as our text.
- If a word should change everywhere (for example Sparks / સ્પાર્ક્સ), write it once with "everywhere": `? Use સ્પાર્ક્સ everywhere`.

**Where to start:** the Notes column says where each text comes from.

1. "Written by us": new texts that you have not reviewed yet. Please check these first.
2. "Wording given to us" and "Changed in your review": please confirm.
3. "Month 1 text": sign-up, login, settings, parent area and country names.
4. "Low priority" and "Optional": not shown to players at the moment.

Texts you already confirmed or gave us word for word are not in the file. The names of the single Thakorji Shangar items, quizzes, puzzles, PDFs and news are not in it either.

When you are finished, send the file back to the developer. A partly filled file is fine too.

## For the developer: importing the corrections

1. Save the returned file as CSV UTF-8. Work from **Key** and **Client's correction** only, and ignore the other columns.
2. Skip empty corrections. Collect the ones that start with `?` as questions for Loyadham.
3. Remove a leading `'` when `+`, `-`, `=` or `@` follows it.
4. Check every correction before using it:
   - the key exists in `Assets/_Project/Localization/gu.json`;
   - it has the same `{0}`, `{1}`, `{2}` as the current Gujarati text;
   - the current text in `gu.json` is still the one in "Gujarati (ours)". If not, the text changed after the export: ask first.
5. Replace only that key's value in `gu.json` (UTF-8, same key order). `en.json` does not change.
6. `sample_sabha.*` keys are not in `gu.json`. Their texts are in `SampleSabhaSource` in `Assets/_Project/Scripts/Core/Sabhas.cs`; find them by the English text.
7. Update tests that check the old Gujarati wording. Take the reviewed keys off the `GujaratiNeedsClientReview` lists where a test does not require the full list, and tick the review items in `MILESTONES.md`.
8. Run the Unity Test Runner, check long texts on a phone in Gujarati, then commit.
