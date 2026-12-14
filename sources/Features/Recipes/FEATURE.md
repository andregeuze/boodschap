# Recipes

## Scope

Recipes owns creating, saving, reopening, and editing recipes on web (`/recipes`) and Android. Each recipe contains a required title (up to 120 characters), an optional JPG/PNG/WebP photo (up to 5 MB), ordered ingredients (up to 160 characters each) that can be added, checked, and removed, a serving count from 1 to 100, and optional free-form cooking instructions (up to 10,000 characters). New and migrated recipes default to one person and empty instructions. Ingredients are free text and are not automatically rescaled when the serving count changes.

The editor starts a new recipe, while saved recipes are listed below it and can be reopened for editing. Save persists the whole recipe atomically; saving an existing recipe updates its identity rather than creating a duplicate. New recipe explicitly resets the editor. Unsaved edits are local to the screen; failed saves keep them available for retry. There is no temporary-draft help text.

The cooking-instructions field grows and shrinks with its text on web and Android. The shopping-list action first adds any valid ingredient still in the input and saves the recipe, then creates and opens a new shopping list named after the recipe with its unchecked ingredients in recipe order. If all ingredients are checked, the new list is empty. A failed recipe save prevents list creation; a failed list request preserves the saved recipe and warns users to check for a possibly created list before retrying.

Recipes are shared between authenticated users, matching the shopping-list model. Web and Android read the same authoritative SQLite store; Android has no separate local recipe database. Reopening the screen reloads the saved list. Concurrent edits use last-save-wins semantics.

The existing authenticated `POST /api/recipes/search` endpoint and n8n integration remain available for API clients, but the draft screens no longer call them.

## Architectural Boundary

The feature is one Razor project containing its Domain, Application, Infrastructure, and Presentation layers. `IRecipeService` owns save validation and entity mapping; `IRecipeRepository` hides persistence. `IRecipeShoppingListService` maps unchecked recipe ingredients to the Shopping Lists application contract, which creates the list and its items atomically. `RecipesDbContext` owns the `Recipes` and `RecipeIngredients` tables and the `__RecipesMigrationsHistory` table in the shared SQLite database. Enabled host startup applies its migrations. Recipes references Shared and the Shopping Lists application contract; it does not depend on another feature's infrastructure or presentation.

Bearer-authenticated endpoints: `GET /api/recipes`, `GET /api/recipes/{id}`, `POST /api/recipes` (201 with Location), and `PUT /api/recipes/{id}`. Inputs are validated before storage; missing recipes return 404. List responses omit photo bytes. For compatibility with older clients, omitted servings and instructions use defaults on creation and preserve existing values on update; an empty instructions string explicitly clears them. The native `RecipeApiClient` implements the same `IRecipeService` contract used directly by Blazor Server.

The Web host composes the feature through `RecipesModule`, registers its assembly for Razor route discovery, and controls navigation and route availability through `RecipeFeatureOptions`.

## Test Strategy

Feature behavior lives in `tests/Boodschap.Features.Recipes.Tests/`: SQLite migration/create/update/reload and validation tests, backward-compatible updates, editor save/reopen/failure tests, shopping-list transfer and retry tests, photo validation, and the existing search integration tests. App-shell navigation behavior belongs in `tests/Boodschap.Tests/`.

Smoke test both platforms against a disposable database: create a recipe with title/photo/ingredients, servings and multiline instructions, save, leave/reopen, edit and save it again, and reload. Verify the instructions field grows and shrinks with multiline and wrapped text. Check one ingredient, edit the recipe, create a shopping list, and verify that the recipe retains its edits and the new list contains only unchecked ingredients in order. Verify an all-checked recipe creates an empty list, and errors do not silently discard the recipe.