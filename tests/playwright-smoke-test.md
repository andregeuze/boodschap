# Playwright MCP Smoke Test

Run the app first against a disposable smoke-test database so persisted local changes do not affect the seeded baseline.

PowerShell:

```powershell
$env:ConnectionStrings__Boodschap='Data Source=App_Data/smoke-test.db'
$env:Features__Nutrition__Enabled='true'
$env:Features__Recipes__Enabled='true'
Remove-Item .\sources\Boodschap\App_Data\smoke-test.db, .\sources\Boodschap\App_Data\smoke-test.db-shm, .\sources\Boodschap\App_Data\smoke-test.db-wal -ErrorAction SilentlyContinue
dotnet run --project sources/Boodschap/Boodschap.csproj --launch-profile http
```

For Docker/startup configuration regressions, rerun the same smoke flow once with a raw database path instead of a full SQLite connection string:

```powershell
$env:ConnectionStrings__Boodschap='App_Data/docker-path-smoke.db'
$env:Features__Nutrition__Enabled='true'
$env:Features__Recipes__Enabled='true'
Remove-Item .\sources\Boodschap\App_Data\docker-path-smoke.db, .\sources\Boodschap\App_Data\docker-path-smoke.db-shm, .\sources\Boodschap\App_Data\docker-path-smoke.db-wal -ErrorAction SilentlyContinue
dotnet run --project sources/Boodschap/Boodschap.csproj --launch-profile http
```

The app listens on `http://localhost:5091`.

## 1. Navigate to the app

```
mcp_playwright_browser_navigate → http://localhost:5091
```

## 2. Verify initial page structure

```
mcp_playwright_browser_snapshot
```

Expected:
- Header feature navigation shows icon-only links for "Boodschappenlijsten", "Recepten", "Voeding", and "AI". Open "AI" and verify the assistant page loads, then open "Recepten" and "Voeding" and return to the overview.
- On a signed-in Android Debug app connected to the same smoke host, switch from Boodschappen to Recepten, Voeding, and AI. Verify each native screen replaces the previous screen without a pop-up or a second login. The bottom navigation remains visible with only the current feature highlighted. Verify tapping each tab's label, icon, and surrounding area selects it. Use Boodschappen and then Android Back (after reopening a feature) to verify both return to the shopping overview.
- On web and Android, open Recepten and verify there is no temporary-draft help text. Enter a title, choose a photo, add ingredients, check one, set the number of people, enter multiline cooking instructions, and save. Verify "Recept opgeslagen." and the recipe under "Opgeslagen recepten". Leave/reopen the screen, open the saved recipe, edit its title/ingredients/servings/instructions, and save again. Reload and verify the latest values, ordered ingredients/check states, and photo are retained without creating a duplicate. Verify an empty or out-of-range serving count shows a Dutch error and preserves the draft. Remove the photo, save, and reopen to verify removal persists. "Nieuw recept" clears the editor and resets the number of people to one without removing saved recipes; a blank/whitespace title disables saving. An unsupported or oversized photo must show a Dutch error without removing the current photo. Verify the Nutrition screen shows the seeded values and allows CSV imports only for administrators.
- On web and Android, type enough wrapped and newline-separated instructions to exceed the initial height; verify the field grows without an inner scrollbar, then shrinks after deleting text. Change the recipe, leave one ingredient checked, and choose "Maak boodschappenlijst". Verify the new list opens with the recipe title and only unchecked ingredients, and reopen the recipe to confirm the edits were saved. Repeat with all ingredients checked and verify an empty list is created.
- On Android Dev, open the header menu (⋮) and choose "Updates" (between "Account" and "Uitloggen"); the bottom navigation shows Boodschappen, Recepten, Voeding, and AI. Expect "Dev-versie: Release-APK-updates zijn uitgeschakeld", never a production APK offer. On Release, use the signed lower/higher version installation flow in the [Updates feature documentation](../sources/Features/Updates/FEATURE.md#verification); equal/older APK version codes must not be offered.
- Eyebrow "Boodschappenlijsten" and the active/archive description are shown without an additional overview heading
- Icon-only "Nieuwe lijst toevoegen" button appears directly below the page introduction
- Clicking "Nieuwe lijst toevoegen" opens inputs with placeholders "Titel" and "Beschrijving"
- No Nieuw or Archief status tabs are shown
- Active list cards Etentje and Weekboodschappen are shown first, with the most recently updated list first
- Active list cards show an edit icon button with tooltip "Bewerken" and an archive icon button with tooltip "Archiveren"
- The collapsed "ARCHIEF (1)" toggle is shown below the active cards; archived cards are hidden until it is clicked
- After expanding, archived list card Kampeerweekend is shown and the chevron points up
- Archived list cards show circular icon-only buttons with tooltips "Bewerken", "Uit archief halen" (archive box with an upward arrow), and "Definitief verwijderen" (red trash icon)

## 3. Test archived section

Expected:
- Archived list card "Kampeerweekend" remains visible below all active cards while the archive is expanded
- Clicking the "ARCHIEF (1)" toggle again collapses the archived cards
- Archived list cards show circular icon-only buttons with tooltips "Bewerken", "Uit archief halen", and "Definitief verwijderen"; verify the same icons on Android
- Unarchiving moves the list to the active section. Permanent removal removes the list and its items; Android retains its confirmation dialog, where cancelling must leave the list unchanged.

## 3a. Test list details editing

```
mcp_playwright_browser_click → button "Weekboodschappen bewerken"
mcp_playwright_browser_snapshot
```

Expected:
- Inputs with placeholders "Lijstnaam" and "Beschrijving" appear on the card
- Both inputs contain the current list values
- "Opslaan" and "Annuleren" buttons are visible

Click "Annuleren" before continuing with the list flow.

On Android, the same active and archived cards expose both prefilled fields together with "Opslaan" and "Annuleren". Verify saving changes both values, cancelling leaves them unchanged, and an empty or whitespace-only name disables saving.

## 4. Open a shopping list

```
mcp_playwright_browser_click → button "Weekboodschappen"
mcp_playwright_browser_snapshot
```

Expected:
- URL ends with `/lists/1`
- A prominent emerald "Terug" button with a left arrow is visible
- Heading "Weekboodschappen" and its description identify the current list in the compact header
- No list-management buttons are shown in the list view
- No redundant "Boodschappen" section heading is shown
- The icon-only "Nieuwe boodschap" button appears in the compact controls row
- Paragraph: "Gebruik het bewerkicoon om te hernoemen. Sleep om de volgorde te wijzigen."
- No item filter buttons are shown
- Each item row shows the edit icon button before the remove icon button
- 6 list items: Melk, Eieren, Brood, Tomaten, Kaas, Koffie (all unchecked)
- On Android, the checkbox stays in place and the item text has the available row width. Swiping an item left reveals reorder, edit, and remove actions; swiping right hides them, and opening another row closes the previous one.

## 4a. Test inline item rename

```
mcp_playwright_browser_click → button "Brood bewerken"
mcp_playwright_browser_snapshot
```

Expected:
- Input with placeholder "Boodschap hernoemen" appears inline in the row
- Save and cancel icon buttons are visible on the same line as the input

Rename and save:

```
mcp_playwright_browser_fill_form → input "Boodschap hernoemen" with "Flatbread"
mcp_playwright_browser_click → button "Naam opslaan"
mcp_playwright_browser_snapshot
```

Expected:
- The item row now shows "Flatbread"
- Paragraph returns to "Gebruik het bewerkicoon om te hernoemen. Sleep om de volgorde te wijzigen."

## 5. Test drag and drop reorder

Drag from the `Koffie verplaatsen` grip onto the `Flatbread` row. While holding the grip, pause over the first row and then over `Flatbread`.

```
mcp_playwright_browser_snapshot
mcp_playwright_browser_drag → drag "Koffie verplaatsen" onto the "Flatbread" row
mcp_playwright_browser_snapshot
```

Expected:
- While dragging, the lifted item stays legible above the cursor or finger, its source is dashed, and the whole destination row is highlighted, including either half of the first row.
- Item order becomes: Melk, Eieren, Koffie, Flatbread, Tomaten, Kaas
- Releasing outside a valid row or pressing Escape leaves the order unchanged. Picking a grip with Space or Enter, choosing a row with Up or Down, and confirming moves to that row's position; choosing two grips with clicks or taps works as well. If you exercise these alternatives, restore the expected order before continuing.

On Android, repeat at least 10 valid drops across different rows in the same section, allowing the list to settle between drops. Verify that the app stays open, each item moves to the intended position, and the final order survives leaving and reopening the list. With a keyboard, verify focus returns to the moved item's grip after a successful reorder.

## 6. Mark items as purchased

Click the Melk row once, then the Eieren checkbox.

```
mcp_playwright_browser_click → text "Melk"
mcp_playwright_browser_click → checkbox "Eieren"
```

Expected:
- Melk and Eieren are both marked as purchased
- The row click toggles the same done state change as clicking the checkbox
- Melk and Eieren move out of the open items into the collapsed "Afgevinkt (n)" section; expanding it shows them struck through

## 7. Test "New item" quick-add

```
mcp_playwright_browser_click → button "Nieuwe boodschap"
mcp_playwright_browser_snapshot
```

Expected:
- Input with placeholder "Boodschap toevoegen" appears
- "Toevoegen" submit button appears

Type a new item and submit:

```
mcp_playwright_browser_fill_form → input "Boodschap toevoegen" with "Bananas"
mcp_playwright_browser_click → button "Toevoegen"
mcp_playwright_browser_snapshot
```

Expected:
- "Bananas" appears in the list below the existing unchecked items and above the checked items
- In the seeded smoke run after reordering Koffie before Flatbread and then checking off Melk and Eieren, "Bananas" should appear after Kaas and before Melk/Eieren
- Input is cleared

## 8. Test remove

```
mcp_playwright_browser_click → button "Bananas verwijderen"
mcp_playwright_browser_snapshot
```

Expected:
- "Bananas" is no longer in the list

## 9. Return to overview

```
mcp_playwright_browser_click → button "Terug"
mcp_playwright_browser_snapshot
```

Expected:
- URL returns to `/`
- Overview cards are visible again

## 10. Verify cross-session synchronization

Open a second browser page to the same list while the first page remains open.

```
mcp_playwright_browser_navigate → http://localhost:5091/lists/1 (page A)
mcp_playwright_browser_open → http://localhost:5091/lists/1 (page B)
```

Expected:
- Both pages show the same current list state

On page A, add a new item:

```
mcp_playwright_browser_click → button "Nieuwe boodschap" (page A)
mcp_playwright_browser_fill_form → input "Boodschap toevoegen" with "Oranges" (page A)
mcp_playwright_browser_click → button "Toevoegen" (page A)
```

Expected:
- Page A updates immediately
- Page B updates automatically without manual refresh
- "Oranges" appears below unchecked items and above checked items on both pages

On page A, remove the new item:

```
mcp_playwright_browser_click → button "Oranges verwijderen" (page A)
```

Expected:
- "Oranges" disappears on both pages without manual refresh

On page A, reorder an item:

```
mcp_playwright_browser_drag → drag "Koffie" onto "Flatbread" (page A)
```

Expected:
- The reordered item position updates on both pages without manual refresh

## 11. Close browser

```
mcp_playwright_browser_close
```

## 12. Kill the host process

Stop the `dotnet run` process that was started at the beginning.

```
kill_terminal → <terminal-id from step 0>
```

Optional cleanup:

```powershell
Remove-Item .\sources\App_Data\smoke-test.db, .\sources\App_Data\smoke-test.db-shm, .\sources\App_Data\smoke-test.db-wal -ErrorAction SilentlyContinue
```

If cleanup runs immediately after stopping the host and SQLite still has the files open, retry the `Remove-Item` command once after the process has fully exited.
